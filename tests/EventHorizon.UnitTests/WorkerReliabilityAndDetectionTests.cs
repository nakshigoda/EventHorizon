using EventHorizon.Application.Detection;
using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using EventHorizon.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventHorizon.UnitTests;

public sealed class WorkerReliabilityAndDetectionTests
{
    private sealed class TempSqliteFixture : IAsyncDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"eventhorizon-qa-worker-{Guid.NewGuid():N}.db");

        public DbContextOptions<EventHorizonDbContext> DbOptions { get; }

        public TempSqliteFixture()
        {
            var builder = new DbContextOptionsBuilder<EventHorizonDbContext>();
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={DbPath}"
                })
                .Build();
            DatabaseConfigurationHelper.ConfigureDbContext(builder, config);
            DbOptions = builder.Options;
        }

        public EventHorizonDbContext CreateDbContext() => new(DbOptions);

        public async Task InitializeAsync()
        {
            await using var db = CreateDbContext();
            await db.Database.MigrateAsync();
            var seeder = new DetectionRuleSeeder(db);
            await seeder.EnsureDefaultRulesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            // Clear connection pools before deleting temp SQLite files on Windows
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            TryDelete(DbPath);
            TryDelete($"{DbPath}-wal");
            TryDelete($"{DbPath}-shm");
            await Task.CompletedTask;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }

    private sealed class AlwaysFailingDetectionEngine : IDetectionEngine
    {
        public Task<IReadOnlyList<RuleMatchResult>> EvaluateAsync(
            EventRecord currentEvent,
            IReadOnlyList<DetectionRule> rules,
            IDetectionContextProvider contextProvider,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Simulated rule evaluation failure");
        }
    }

    [Fact]
    public async Task DetectionRules_MultipleUsernamesSpreadWindowDisabledAndCooldown_BehaveAccurately()
    {
        await using var fixture = new TempSqliteFixture();
        await fixture.InitializeAsync();

        var opts = Options.Create(new EventProcessingOptions { BatchSize = 50 });
        var now = DateTimeOffset.UtcNow;

        await using (var db = fixture.CreateDbContext())
        {
            var eventSvc = new EventService(db, opts);

            // 5 failed logins for alice within 5m, 5 for bob within 5m, 5 for eve spread outside 5m (2 at -8m, 3 at now)
            for (var i = 0; i < 5; i++)
            {
                await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "alice", OccurredAt: now.AddSeconds(-200 + i * 10)));
                await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "bob", OccurredAt: now.AddSeconds(-150 + i * 10)));
            }

            await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "eve", OccurredAt: now.AddMinutes(-8)));
            await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "eve", OccurredAt: now.AddMinutes(-7)));
            for (var i = 0; i < 3; i++)
            {
                await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "eve", OccurredAt: now.AddSeconds(-30 + i * 5)));
            }

            // Disable Account Lockout rule, then ingest account lockout + privileged access + service stopped
            var lockoutRule = await db.DetectionRules.SingleAsync(r => r.Name == "Account Lockout Detected");
            lockoutRule.IsEnabled = false;
            await db.SaveChangesAsync();

            await eventSvc.IngestAsync(new("auth.account.locked", "ad", EventSeverity.High, Actor: "charlie", OccurredAt: now));
            await eventSvc.IngestAsync(new("iam.privileged_access.changed", "iam", EventSeverity.High, Actor: "ops", Target: "Domain Admins", OccurredAt: now));
            await eventSvc.IngestAsync(new("windows.service.stopped", "win-01", EventSeverity.Medium, Target: "Spooler", OccurredAt: now));

            var processor = new EventProcessingService(
                db, new DetectionEngine(), new EfDetectionContextProvider(db), opts, NullLogger<EventProcessingService>.Instance);

            var processed = await processor.ProcessPendingBatchAsync("qa-worker-1");
            Assert.Equal(18, processed);

            var alerts = await db.SecurityAlerts.Include(a => a.Rule).OrderBy(a => a.Title).ToListAsync();
            // Expect: alice (High), bob (High), Privileged Access Change (High), Windows Service Stopped (Medium). NO eve, NO disabled Account Lockout!
            Assert.Equal(4, alerts.Count);
            Assert.Contains(alerts, a => a.Title.Contains("alice") && a.Severity == AlertSeverity.High);
            Assert.Contains(alerts, a => a.Title.Contains("bob") && a.Severity == AlertSeverity.High);
            Assert.DoesNotContain(alerts, a => a.Title.Contains("eve"));
            Assert.DoesNotContain(alerts, a => a.Rule.Name == "Account Lockout Detected");

            // Resolve alice alert and send another failed login within 300s cooldown -> must be suppressed
            var aliceAlert = alerts.Single(a => a.Title.Contains("alice"));
            var alertSvc = new AlertService(db);
            await alertSvc.UpdateStatusAsync(aliceAlert.Id, new(AlertStatus.Resolved, "Handled"));

            await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "alice", OccurredAt: now.AddSeconds(5)));
            await processor.ProcessPendingBatchAsync("qa-worker-1");

            var aliceAlertsWithinCooldown = await db.SecurityAlerts
                .Where(a => a.RuleId == aliceAlert.RuleId && a.Fingerprint == aliceAlert.Fingerprint)
                .ToListAsync();
            Assert.Single(aliceAlertsWithinCooldown);

            // Backdate CreatedAt past cooldown (300s) and send another failed login -> should raise a new alert
            aliceAlert.CreatedAt = DateTimeOffset.UtcNow.AddSeconds(-400);
            await db.SaveChangesAsync();

            await eventSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "alice", OccurredAt: now.AddSeconds(10)));
            await processor.ProcessPendingBatchAsync("qa-worker-1");

            var aliceAlertsAfterCooldown = await db.SecurityAlerts
                .Where(a => a.RuleId == aliceAlert.RuleId && a.Fingerprint == aliceAlert.Fingerprint)
                .ToListAsync();
            Assert.Equal(2, aliceAlertsAfterCooldown.Count);
        }
    }

    [Fact]
    public async Task ConcurrentWorkersAndIngestion_SharedSqliteWal_NoDuplicateClaimsAlertsOrBusyErrors()
    {
        await using var fixture = new TempSqliteFixture();
        await fixture.InitializeAsync();

        var opts = Options.Create(new EventProcessingOptions
        {
            BatchSize = 10,
            DefaultMaxRetries = 3,
            LeaseDurationSeconds = 60,
            RetryBackoffBaseSeconds = 10
        });

        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-1);

        // Pre-seed 25 events including 5 failed logins for charlie + 2 service stops + 18 info events
        await using (var seedDb = fixture.CreateDbContext())
        {
            var ingestSvc = new EventService(seedDb, opts);
            for (var i = 0; i < 5; i++)
            {
                await ingestSvc.IngestAsync(new("auth.login.failed", "idp", EventSeverity.Low, Actor: "charlie", OccurredAt: baseTime.AddSeconds(i * 5)));
            }
            await ingestSvc.IngestAsync(new("windows.service.stopped", "srv-1", EventSeverity.Medium, Target: "W32Time", OccurredAt: baseTime));
            await ingestSvc.IngestAsync(new("windows.service.stopped", "srv-2", EventSeverity.Medium, Target: "Spooler", OccurredAt: baseTime));
            for (var i = 0; i < 18; i++)
            {
                await ingestSvc.IngestAsync(new("system.heartbeat", "node-1", EventSeverity.Info, OccurredAt: baseTime.AddSeconds(i)));
            }
        }

        // Launch 4 concurrent workers + 1 concurrent API ingestion task hitting the same SQLite DB simultaneously
        var workerTasks = Enumerable.Range(1, 4).Select(workerIdx => Task.Run(async () =>
        {
            var totalForWorker = 0;
            for (var round = 0; round < 5; round++)
            {
                await using var workerDb = fixture.CreateDbContext();
                var processor = new EventProcessingService(
                    workerDb,
                    new DetectionEngine(),
                    new EfDetectionContextProvider(workerDb),
                    opts,
                    NullLogger<EventProcessingService>.Instance);

                var count = await processor.ProcessPendingBatchAsync($"concurrent-worker-{workerIdx}");
                totalForWorker += count;
                if (count == 0)
                    await Task.Delay(15);
            }
            return totalForWorker;
        })).ToList();

        var concurrentIngestTask = Task.Run(async () =>
        {
            for (var i = 0; i < 5; i++)
            {
                await using var apiDb = fixture.CreateDbContext();
                var ingestSvc = new EventService(apiDb, opts);
                await ingestSvc.IngestAsync(new("auth.account.locked", "ad", EventSeverity.High, Actor: $"user-{i}", OccurredAt: baseTime.AddSeconds(i)));
            }
        });

        await Task.WhenAll(workerTasks.Cast<Task>().Append(concurrentIngestTask));

        // Drain any remaining events created by the concurrent ingest task
        for (var i = 0; i < 3; i++)
        {
            await using var drainDb = fixture.CreateDbContext();
            var processor = new EventProcessingService(
                drainDb,
                new DetectionEngine(),
                new EfDetectionContextProvider(drainDb),
                opts,
                NullLogger<EventProcessingService>.Instance);
            await processor.ProcessPendingBatchAsync("drain-worker");
        }

        await using var verifyDb = fixture.CreateDbContext();
        var allEvents = await verifyDb.Events.AsNoTracking().ToListAsync();
        var allAttempts = await verifyDb.ProcessingAttempts.AsNoTracking().ToListAsync();
        var allAlerts = await verifyDb.SecurityAlerts.AsNoTracking().ToListAsync();

        Assert.Equal(30, allEvents.Count);
        Assert.All(allEvents, e => Assert.Equal(ProcessingStatus.Processed, e.ProcessingStatus));

        // Every event was processed exactly once
        Assert.Equal(30, allAttempts.Count);
        Assert.Equal(30, allAttempts.Select(a => a.EventId).Distinct().Count());

        // Expect: 1 alert for charlie failed logins + 2 alerts for stopped services + 5 alerts for account lockouts = 8 alerts (zero duplicates!)
        Assert.Equal(8, allAlerts.Count);
    }

    [Fact]
    public async Task RetryBackoff_MaxRetriesAndDeadLetteringAndManualRecovery_WorksEndToEnd()
    {
        await using var fixture = new TempSqliteFixture();
        await fixture.InitializeAsync();

        var opts = Options.Create(new EventProcessingOptions
        {
            BatchSize = 10,
            DefaultMaxRetries = 3,
            RetryBackoffBaseSeconds = 10,
            LeaseDurationSeconds = 60
        });

        Guid eventId;
        await using (var db = fixture.CreateDbContext())
        {
            var eventSvc = new EventService(db, opts);
            var ingested = await eventSvc.IngestAsync(new("windows.service.stopped", "srv-retry", EventSeverity.Medium, Target: "BITS"));
            eventId = ingested.Id;
        }

        // Run 3 failing attempts, simulating backoff passage between retries
        for (var expectedAttempt = 1; expectedAttempt <= 3; expectedAttempt++)
        {
            await using var db = fixture.CreateDbContext();
            var failingProcessor = new EventProcessingService(
                db,
                new AlwaysFailingDetectionEngine(),
                new EfDetectionContextProvider(db),
                opts,
                NullLogger<EventProcessingService>.Instance);

            var processed = await failingProcessor.ProcessPendingBatchAsync("failing-worker");
            Assert.Equal(1, processed);

            var ev = await db.Events.SingleAsync(e => e.Id == eventId);
            Assert.Equal(expectedAttempt, ev.RetryCount);

            if (expectedAttempt < 3)
            {
                Assert.Equal(ProcessingStatus.Failed, ev.ProcessingStatus);
                Assert.NotNull(ev.NextRetryAt);
                var expectedMinDelay = RetryBackoffCalculator.ComputeNextRetryAt(DateTimeOffset.UtcNow, expectedAttempt, 10).AddSeconds(-2);
                Assert.True(ev.NextRetryAt >= expectedMinDelay);

                // Verify immediate poll before NextRetryAt does NOT pick it up
                var earlyPoll = await failingProcessor.ProcessPendingBatchAsync("failing-worker");
                Assert.Equal(0, earlyPoll);

                // Advance NextRetryAt to now so next attempt can run
                ev.NextRetryAt = DateTimeOffset.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            }
            else
            {
                Assert.Equal(ProcessingStatus.DeadLettered, ev.ProcessingStatus);
                Assert.Null(ev.NextRetryAt);
            }
        }

        // Verify DeadLettered event is ignored by worker
        await using (var db = fixture.CreateDbContext())
        {
            var healthyProcessor = new EventProcessingService(
                db, new DetectionEngine(), new EfDetectionContextProvider(db), opts, NullLogger<EventProcessingService>.Instance);
            Assert.Equal(0, await healthyProcessor.ProcessPendingBatchAsync("healthy-worker"));

            // Requeue manually, then process cleanly on Attempt #4
            var eventSvc = new EventService(db, opts);
            Assert.True(await eventSvc.RequeueAsync(eventId));
            Assert.Equal(1, await healthyProcessor.ProcessPendingBatchAsync("healthy-worker"));

            var attempts = await db.ProcessingAttempts
                .Where(a => a.EventId == eventId)
                .OrderBy(a => a.AttemptNumber)
                .ToListAsync();

            Assert.Equal(4, attempts.Count);
            Assert.Equal(AttemptOutcome.RetryScheduled, attempts[0].Outcome);
            Assert.Equal(AttemptOutcome.RetryScheduled, attempts[1].Outcome);
            Assert.Equal(AttemptOutcome.Failed, attempts[2].Outcome);
            Assert.Equal(AttemptOutcome.Succeeded, attempts[3].Outcome);
        }
    }

    [Fact]
    public async Task WorkerRestartAndExpiredLeaseRecovery_FileSqlite_RecoversPendingAndDeadLettersExhausted()
    {
        await using var fixture = new TempSqliteFixture();
        await fixture.InitializeAsync();

        var opts = Options.Create(new EventProcessingOptions
        {
            BatchSize = 10,
            DefaultMaxRetries = 3,
            LeaseDurationSeconds = 30
        });

        Guid recoverableId;
        Guid exhaustedId;

        await using (var crashedWorkerDb = fixture.CreateDbContext())
        {
            var recoverable = new EventRecord
            {
                EventType = "auth.account.locked",
                Source = "dc-02",
                Severity = EventSeverity.High,
                Actor = "abandoned_user",
                OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-2),
                ReceivedAt = DateTimeOffset.UtcNow.AddMinutes(-2),
                ProcessingStatus = ProcessingStatus.Processing,
                RetryCount = 1,
                MaxRetries = 3,
                ClaimedBy = "crashed-worker-1",
                LockedUntil = DateTimeOffset.UtcNow.AddSeconds(-10)
            };

            var exhausted = new EventRecord
            {
                EventType = "windows.service.stopped",
                Source = "srv-02",
                Severity = EventSeverity.Medium,
                Target = "WinRM",
                OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-2),
                ReceivedAt = DateTimeOffset.UtcNow.AddMinutes(-2),
                ProcessingStatus = ProcessingStatus.Processing,
                RetryCount = 3,
                MaxRetries = 3,
                ClaimedBy = "crashed-worker-1",
                LockedUntil = DateTimeOffset.UtcNow.AddSeconds(-10)
            };

            crashedWorkerDb.Events.AddRange(recoverable, exhausted);
            await crashedWorkerDb.SaveChangesAsync();
            recoverableId = recoverable.Id;
            exhaustedId = exhausted.Id;
        }

        // Restarted worker boots fresh against the same SQLite DB
        await using (var restartedDb = fixture.CreateDbContext())
        {
            var processor = new EventProcessingService(
                restartedDb,
                new DetectionEngine(),
                new EfDetectionContextProvider(restartedDb),
                opts,
                NullLogger<EventProcessingService>.Instance);

            var processed = await processor.ProcessPendingBatchAsync("restarted-worker-2");
            Assert.Equal(1, processed);
        }

        await using (var verifyDb = fixture.CreateDbContext())
        {
            var r = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == recoverableId);
            var x = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == exhaustedId);

            Assert.Equal(ProcessingStatus.Processed, r.ProcessingStatus);
            Assert.Null(r.LockedUntil);
            Assert.Null(r.ClaimedBy);

            Assert.Equal(ProcessingStatus.DeadLettered, x.ProcessingStatus);
            Assert.Null(x.LockedUntil);
            Assert.Null(x.ClaimedBy);

            var alerts = await verifyDb.SecurityAlerts.AsNoTracking().ToListAsync();
            var alert = Assert.Single(alerts);
            Assert.Equal(recoverableId, alert.TriggeringEventId);
        }
    }

    [Fact]
    public async Task HighContentionConcurrentWorkersAndApiWrites_NoSqliteBusyOrLostEvents()
    {
        await using var fixture = new TempSqliteFixture();
        await fixture.InitializeAsync();

        var opts = Options.Create(new EventProcessingOptions
        {
            BatchSize = 5,
            DefaultMaxRetries = 3,
            LeaseDurationSeconds = 60,
            RetryBackoffBaseSeconds = 10
        });

        var now = DateTimeOffset.UtcNow;

        // 4 concurrent API writers + 4 concurrent workers running simultaneously
        var writerTasks = Enumerable.Range(1, 4).Select(writerId => Task.Run(async () =>
        {
            for (var i = 0; i < 10; i++)
            {
                await using var db = fixture.CreateDbContext();
                var svc = new EventService(db, opts);
                await svc.IngestAsync(new(
                    EventType: i % 2 == 0 ? "auth.login.failed" : "windows.service.stopped",
                    Source: $"api-writer-{writerId}",
                    Severity: EventSeverity.Medium,
                    Actor: $"burst_user_{writerId}",
                    Target: $"Svc{i}",
                    OccurredAt: now.AddSeconds(i)));
            }
        })).ToList();

        var workerTasks = Enumerable.Range(1, 4).Select(workerId => Task.Run(async () =>
        {
            for (var round = 0; round < 15; round++)
            {
                await using var db = fixture.CreateDbContext();
                var processor = new EventProcessingService(
                    db,
                    new DetectionEngine(),
                    new EfDetectionContextProvider(db),
                    opts,
                    NullLogger<EventProcessingService>.Instance);
                await processor.ProcessPendingBatchAsync($"stress-worker-{workerId}");
                await Task.Delay(10);
            }
        })).ToList();

        await Task.WhenAll(writerTasks.Concat(workerTasks));

        // Final drain after writers finish
        for (var i = 0; i < 10; i++)
        {
            await using var db = fixture.CreateDbContext();
            var processor = new EventProcessingService(
                db,
                new DetectionEngine(),
                new EfDetectionContextProvider(db),
                opts,
                NullLogger<EventProcessingService>.Instance);
            if (await processor.ProcessPendingBatchAsync("final-drain") == 0)
                break;
        }

        await using var verifyDb = fixture.CreateDbContext();
        var events = await verifyDb.Events.AsNoTracking().ToListAsync();
        var attempts = await verifyDb.ProcessingAttempts.AsNoTracking().ToListAsync();

        Assert.Equal(40, events.Count);
        Assert.All(events, e => Assert.Equal(ProcessingStatus.Processed, e.ProcessingStatus));
        Assert.Equal(40, attempts.Count);
        Assert.All(attempts, a => Assert.Equal(AttemptOutcome.Succeeded, a.Outcome));
    }
}
