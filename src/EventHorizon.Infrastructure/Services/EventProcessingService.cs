using System.Diagnostics;
using EventHorizon.Application.Detection;
using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventHorizon.Infrastructure.Services;

public sealed class EventProcessingService(
    EventHorizonDbContext dbContext,
    IDetectionEngine detectionEngine,
    IDetectionContextProvider detectionContextProvider,
    IOptions<EventProcessingOptions> options,
    ILogger<EventProcessingService> logger) : IEventProcessingService
{
    public async Task<int> ProcessPendingBatchAsync(
        string workerInstance,
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        await RecoverExpiredLeasesAsync(now, cancellationToken);

        var claimedEvents = await ClaimBatchAsync(workerInstance, now, cancellationToken);
        if (claimedEvents.Count == 0)
            return 0;

        var enabledRules = await dbContext.DetectionRules
            .AsNoTracking()
            .Where(r => r.IsEnabled)
            .ToListAsync(cancellationToken);

        var processedCount = 0;
        foreach (var claimed in claimedEvents)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var ev = dbContext.Entry(claimed).State == EntityState.Detached
                ? await dbContext.Events.FirstOrDefaultAsync(e => e.Id == claimed.Id, cancellationToken)
                : claimed;

            if (ev is null || ev.ProcessingStatus != ProcessingStatus.Processing || ev.ClaimedBy != workerInstance)
                continue;

            await ProcessSingleEventAsync(ev, enabledRules, workerInstance, cancellationToken);
            processedCount++;
        }

        return processedCount;
    }

    private async Task RecoverExpiredLeasesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var recoveryToken = Guid.NewGuid();

        var deadLettered = await dbContext.Events
            .Where(e =>
                e.ProcessingStatus == ProcessingStatus.Processing &&
                e.LockedUntil != null &&
                e.LockedUntil < now &&
                e.RetryCount >= e.MaxRetries)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.ProcessingStatus, ProcessingStatus.DeadLettered)
                .SetProperty(e => e.LockedUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.ClaimedBy, (string?)null)
                .SetProperty(e => e.NextRetryAt, (DateTimeOffset?)null)
                .SetProperty(e => e.LastError, "Worker lease expired after reaching maximum retry attempts.")
                .SetProperty(e => e.ConcurrencyToken, recoveryToken),
                cancellationToken);

        var recovered = await dbContext.Events
            .Where(e =>
                e.ProcessingStatus == ProcessingStatus.Processing &&
                e.LockedUntil != null &&
                e.LockedUntil < now &&
                e.RetryCount < e.MaxRetries)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.ProcessingStatus, ProcessingStatus.Pending)
                .SetProperty(e => e.LockedUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.ClaimedBy, (string?)null)
                .SetProperty(e => e.NextRetryAt, now)
                .SetProperty(e => e.LastError, "Recovered from expired worker lease.")
                .SetProperty(e => e.ConcurrencyToken, recoveryToken),
                cancellationToken);

        if (recovered > 0 || deadLettered > 0)
        {
            dbContext.ChangeTracker.Clear();

            logger.LogWarning(
                "Expired lease sweep completed: {RecoveredCount} events requeued, {DeadLetteredCount} events dead-lettered.",
                recovered,
                deadLettered);
        }
    }

    private async Task<List<EventRecord>> ClaimBatchAsync(
        string workerInstance,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var effectiveConfig = await dbContext.SystemConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == 1, cancellationToken);

        var batchSize = Math.Clamp(effectiveConfig?.BatchSize ?? options.Value.BatchSize, 1, 500);
        var leaseSeconds = Math.Clamp(effectiveConfig?.LeaseDurationSeconds ?? options.Value.LeaseDurationSeconds, 5, 3600);
        var leaseUntil = now.AddSeconds(leaseSeconds);

        var candidates = await dbContext.Events
            .Where(e =>
                (e.ProcessingStatus == ProcessingStatus.Pending &&
                 (e.NextRetryAt == null || e.NextRetryAt <= now)) ||
                (e.ProcessingStatus == ProcessingStatus.Failed &&
                 e.NextRetryAt != null &&
                 e.NextRetryAt <= now &&
                 e.RetryCount < e.MaxRetries))
            .Where(e => e.LockedUntil == null || e.LockedUntil <= now)
            .OrderBy(e => e.NextRetryAt ?? e.ReceivedAt)
            .ThenBy(e => e.ReceivedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var claimed = new List<EventRecord>(candidates.Count);

        foreach (var candidate in candidates)
        {
            candidate.ProcessingStatus = ProcessingStatus.Processing;
            candidate.ClaimedBy = workerInstance;
            candidate.LockedUntil = leaseUntil;

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                claimed.Add(candidate);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another worker or requeue claimed/modified this row first; detach and continue.
                dbContext.Entry(candidate).State = EntityState.Detached;
            }
        }

        return claimed;
    }

    private async Task ProcessSingleEventAsync(
        EventRecord ev,
        IReadOnlyList<DetectionRule> enabledRules,
        string workerInstance,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        var attemptNumber = (await dbContext.ProcessingAttempts
            .AsNoTracking()
            .Where(a => a.EventId == ev.Id)
            .MaxAsync(a => (int?)a.AttemptNumber, cancellationToken) ?? 0) + 1;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var matches = await detectionEngine.EvaluateAsync(
                ev,
                enabledRules,
                detectionContextProvider,
                cancellationToken);

            var completedAt = DateTimeOffset.UtcNow;

            if (matches.Count > 0)
            {
                await PersistAlertsAsync(ev, matches, completedAt, cancellationToken);
            }

            stopwatch.Stop();

            ev.ProcessingStatus = ProcessingStatus.Processed;
            ev.ProcessedAt = completedAt;
            ev.LockedUntil = null;
            ev.ClaimedBy = null;
            ev.NextRetryAt = null;
            ev.LastError = null;

            dbContext.ProcessingAttempts.Add(new ProcessingAttempt
            {
                EventId = ev.Id,
                AttemptNumber = attemptNumber,
                Outcome = AttemptOutcome.Succeeded,
                StartedAt = startedAt,
                CompletedAt = completedAt,
                DurationMs = stopwatch.ElapsedMilliseconds,
                WorkerInstance = workerInstance
            });

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            await transaction.RollbackAsync(CancellationToken.None);
            dbContext.ChangeTracker.Clear();

            logger.LogError(
                ex,
                "Failed processing event {EventId} on attempt {AttemptNumber} in worker {WorkerInstance}.",
                ev.Id,
                attemptNumber,
                workerInstance);

            await RecordFailureAsync(ev.Id, attemptNumber, startedAt, stopwatch.ElapsedMilliseconds, ex.Message, workerInstance);
        }
    }

    private async Task PersistAlertsAsync(
        EventRecord triggeringEvent,
        IReadOnlyList<RuleMatchResult> matches,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var match in matches)
        {
            var cooldownCutoff = match.CooldownSeconds > 0
                ? now.AddSeconds(-match.CooldownSeconds)
                : now;

            var existingAlert = await dbContext.SecurityAlerts
                .Include(a => a.AlertLinks)
                .Where(a => a.RuleId == match.RuleId && a.Fingerprint == match.Fingerprint)
                .Where(a =>
                    (a.Status != AlertStatus.Resolved && a.Status != AlertStatus.Dismissed) ||
                    (match.CooldownSeconds > 0 && a.CreatedAt >= cooldownCutoff))
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            var correlatedIds = match.CorrelatedEventIds
                .Append(triggeringEvent.Id)
                .Distinct()
                .ToList();

            if (existingAlert is not null)
            {
                if (match.OccurredAt > existingAlert.OccurredAt)
                    existingAlert.OccurredAt = match.OccurredAt;

                var linkedIds = existingAlert.AlertLinks.Select(l => l.EventId).ToHashSet();
                var newlyLinked = 0;
                foreach (var eventId in correlatedIds)
                {
                    if (!linkedIds.Contains(eventId))
                    {
                        existingAlert.AlertLinks.Add(new AlertEvent
                        {
                            AlertId = existingAlert.Id,
                            EventId = eventId,
                            LinkedAt = now
                        });
                        newlyLinked++;
                    }
                }

                if (newlyLinked > 0)
                {
                    dbContext.AlertHistoryEntries.Add(new AlertHistoryEntry
                    {
                        AlertId = existingAlert.Id,
                        Action = "EventsCorrelated",
                        FromStatus = existingAlert.Status,
                        ToStatus = existingAlert.Status,
                        ActorUsername = "detection-engine",
                        Details = $"Correlated {newlyLinked} additional event(s) during active/cooldown window.",
                        CreatedAt = now
                    });
                }

                continue;
            }

            var alert = new SecurityAlert
            {
                Title = Truncate(match.Title, 200),
                Description = Truncate(match.Description, 2000),
                Severity = match.Severity,
                Status = AlertStatus.Open,
                Fingerprint = Truncate(match.Fingerprint, 256),
                RuleId = match.RuleId,
                TriggeringEventId = triggeringEvent.Id,
                OccurredAt = match.OccurredAt,
                CreatedAt = now
            };

            foreach (var eventId in correlatedIds)
            {
                alert.AlertLinks.Add(new AlertEvent
                {
                    Alert = alert,
                    EventId = eventId,
                    LinkedAt = now
                });
            }

            alert.HistoryEntries.Add(new AlertHistoryEntry
            {
                Alert = alert,
                Action = "Created",
                ToStatus = AlertStatus.Open,
                ActorUsername = "detection-engine",
                Details = $"Generated with {correlatedIds.Count} correlated event(s) ({match.Severity} severity).",
                CreatedAt = now
            });

            dbContext.SecurityAlerts.Add(alert);
        }
    }

    private async Task RecordFailureAsync(
        Guid eventId,
        int attemptNumber,
        DateTimeOffset startedAt,
        long durationMs,
        string errorMessage,
        string workerInstance)
    {
        var ev = await dbContext.Events.FirstOrDefaultAsync(e => e.Id == eventId, CancellationToken.None);
        if (ev is null || ev.ProcessingStatus != ProcessingStatus.Processing || ev.ClaimedBy != workerInstance)
            return;

        var failedAt = DateTimeOffset.UtcNow;
        var truncatedError = Truncate(errorMessage, 2000);

        ev.RetryCount += 1;
        var exhausted = ev.RetryCount >= ev.MaxRetries;

        var rawBackoffBase = await dbContext.SystemConfigs
            .AsNoTracking()
            .Where(c => c.Id == 1)
            .Select(c => (int?)c.RetryBackoffBaseSeconds)
            .FirstOrDefaultAsync(CancellationToken.None) ?? options.Value.RetryBackoffBaseSeconds;
        var backoffBase = Math.Clamp(rawBackoffBase, 1, 3600);

        ev.ProcessingStatus = exhausted ? ProcessingStatus.DeadLettered : ProcessingStatus.Failed;
        ev.NextRetryAt = exhausted
            ? null
            : RetryBackoffCalculator.ComputeNextRetryAt(failedAt, ev.RetryCount, backoffBase);
        ev.LockedUntil = null;
        ev.ClaimedBy = null;
        ev.LastError = truncatedError;

        dbContext.ProcessingAttempts.Add(new ProcessingAttempt
        {
            EventId = ev.Id,
            AttemptNumber = attemptNumber,
            Outcome = exhausted ? AttemptOutcome.Failed : AttemptOutcome.RetryScheduled,
            StartedAt = startedAt,
            CompletedAt = failedAt,
            DurationMs = durationMs,
            ErrorMessage = truncatedError,
            WorkerInstance = workerInstance
        });

        try
        {
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning(
                "Concurrency conflict while recording failure for event {EventId}; state was updated externally.",
                eventId);
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
