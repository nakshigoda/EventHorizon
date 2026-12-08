using EventHorizon.Application.Detection;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using EventHorizon.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventHorizon.UnitTests;

public sealed class SqliteEventProcessingTests
{
    private static async Task<(SqliteConnection Connection, EventHorizonDbContext Context)> CreateSqliteContextAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<EventHorizonDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new SqliteWalConnectionInterceptor())
            .Options;

        var context = new EventHorizonDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return (connection, context);
    }

    [Fact]
    public async Task EndToEndSqliteProcessing_RepeatedFailedLogins_GeneratesSingleAlertWithCorrelatedEvents()
    {
        var (connection, db) = await CreateSqliteContextAsync();
        await using var _ = connection;
        await using var __ = db;

        var seeder = new DetectionRuleSeeder(db);
        await seeder.EnsureDefaultRulesAsync();

        var processingOptions = Options.Create(new EventProcessingOptions
        {
            BatchSize = 25,
            DefaultMaxRetries = 3,
            LeaseDurationSeconds = 60,
            PollIntervalSeconds = 3,
            RetryBackoffBaseSeconds = 10
        });

        var eventService = new EventService(db, processingOptions);
        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-2);

        // Ingest 6 failed login attempts for the same username within 5 minutes
        for (var i = 0; i < 6; i++)
        {
            await eventService.IngestAsync(new(
                EventType: "auth.login.failed",
                Source: "identity-api",
                Severity: EventSeverity.Low,
                Actor: "Alice",
                IpAddress: "10.0.0.15",
                OccurredAt: baseTime.AddSeconds(i * 15)));
        }

        var processor = new EventProcessingService(
            db,
            new DetectionEngine(),
            new EfDetectionContextProvider(db),
            processingOptions,
            NullLogger<EventProcessingService>.Instance);

        var processed = await processor.ProcessPendingBatchAsync("worker-test-1");
        Assert.Equal(6, processed);

        // 5th attempt raises High alert; 6th attempt correlates without creating a duplicate alert
        var alerts = await db.SecurityAlerts.Include(a => a.AlertLinks).ToListAsync();
        var alert = Assert.Single(alerts);
        Assert.Equal(AlertSeverity.High, alert.Severity);
        Assert.Equal(AlertStatus.Open, alert.Status);
        Assert.Equal(6, alert.AlertLinks.Count);

        var attempts = await db.ProcessingAttempts.ToListAsync();
        Assert.Equal(6, attempts.Count);
        Assert.All(attempts, a => Assert.Equal(AttemptOutcome.Succeeded, a.Outcome));
    }

    [Fact]
    public async Task ExpiredLeaseRecovery_RequeuesAbandonedEventAndRotatesConcurrencyToken()
    {
        var (connection, db) = await CreateSqliteContextAsync();
        await using var _ = connection;
        await using var __ = db;

        var originalToken = Guid.NewGuid();
        var abandonedEvent = new EventRecord
        {
            EventType = "windows.service.stopped",
            Source = "win-host-01",
            Severity = EventSeverity.Medium,
            Target = "Spooler",
            OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            ReceivedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            ProcessingStatus = ProcessingStatus.Processing,
            ClaimedBy = "dead-worker",
            LockedUntil = DateTimeOffset.UtcNow.AddMinutes(-1),
            ConcurrencyToken = originalToken
        };

        db.Events.Add(abandonedEvent);
        await db.SaveChangesAsync();
        var savedToken = abandonedEvent.ConcurrencyToken;

        var seeder = new DetectionRuleSeeder(db);
        await seeder.EnsureDefaultRulesAsync();

        var processingOptions = Options.Create(new EventProcessingOptions());
        var processor = new EventProcessingService(
            db,
            new DetectionEngine(),
            new EfDetectionContextProvider(db),
            processingOptions,
            NullLogger<EventProcessingService>.Instance);

        var processed = await processor.ProcessPendingBatchAsync("worker-test-2");
        Assert.Equal(1, processed);

        db.ChangeTracker.Clear();
        var reloaded = await db.Events.SingleAsync(e => e.Id == abandonedEvent.Id);
        Assert.Equal(ProcessingStatus.Processed, reloaded.ProcessingStatus);
        Assert.Null(reloaded.ClaimedBy);
        Assert.Null(reloaded.LockedUntil);
        Assert.NotEqual(savedToken, reloaded.ConcurrencyToken);

        var alert = await db.SecurityAlerts.SingleAsync();
        Assert.Equal(AlertSeverity.Medium, alert.Severity);
    }

    [Fact]
    public async Task OptimisticConcurrencyToken_PreventsDuplicateEventClaim()
    {
        var (connection, db1) = await CreateSqliteContextAsync();
        await using var _ = connection;
        await using var __ = db1;

        var ev = new EventRecord
        {
            EventType = "auth.account.locked",
            Source = "dc-01",
            Severity = EventSeverity.High,
            Actor = "jdoe",
            OccurredAt = DateTimeOffset.UtcNow,
            ReceivedAt = DateTimeOffset.UtcNow,
            ProcessingStatus = ProcessingStatus.Pending
        };
        db1.Events.Add(ev);
        await db1.SaveChangesAsync();

        // Open a second DbContext against the same SQLite connection to simulate concurrent workers
        var options2 = new DbContextOptionsBuilder<EventHorizonDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db2 = new EventHorizonDbContext(options2);

        var row1 = await db1.Events.SingleAsync(e => e.Id == ev.Id);
        var row2 = await db2.Events.SingleAsync(e => e.Id == ev.Id);

        row1.ProcessingStatus = ProcessingStatus.Processing;
        row1.ClaimedBy = "worker-a";
        await db1.SaveChangesAsync();

        row2.ProcessingStatus = ProcessingStatus.Processing;
        row2.ClaimedBy = "worker-b";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }
}
