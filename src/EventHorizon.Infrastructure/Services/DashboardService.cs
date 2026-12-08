using EventHorizon.Application.Contracts.Dashboard;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class DashboardService(EventHorizonDbContext dbContext) : IDashboardService
{
    public async Task<DashboardOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var eventCounts = await dbContext.Events
            .AsNoTracking()
            .GroupBy(e => e.ProcessingStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountStatus(ProcessingStatus status) =>
            eventCounts.FirstOrDefault(x => x.Status == status)?.Count ?? 0;

        var pending = CountStatus(ProcessingStatus.Pending);
        var processing = CountStatus(ProcessingStatus.Processing);
        var processed = CountStatus(ProcessingStatus.Processed);
        var failed = CountStatus(ProcessingStatus.Failed);
        var deadLettered = CountStatus(ProcessingStatus.DeadLettered);

        var openAlerts = await dbContext.SecurityAlerts
            .AsNoTracking()
            .CountAsync(a => a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged || a.Status == AlertStatus.Investigating, cancellationToken);

        var criticalAlerts = await dbContext.SecurityAlerts
            .AsNoTracking()
            .CountAsync(a => a.Severity == AlertSeverity.Critical && a.Status != AlertStatus.Resolved && a.Status != AlertStatus.Dismissed, cancellationToken);

        var enabledRules = await dbContext.DetectionRules
            .AsNoTracking()
            .CountAsync(r => r.IsEnabled, cancellationToken);

        return new DashboardOverviewDto(
            TotalEvents: pending + processing + processed + failed + deadLettered,
            PendingEvents: pending,
            ProcessingEvents: processing,
            ProcessedEvents: processed,
            FailedEvents: failed,
            DeadLetteredEvents: deadLettered,
            OpenAlerts: openAlerts,
            CriticalAlerts: criticalAlerts,
            EnabledRules: enabledRules,
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    public async Task<ProcessingHealthDto> GetProcessingHealthAsync(CancellationToken cancellationToken = default)
    {
        var eventCounts = await dbContext.Events
            .AsNoTracking()
            .GroupBy(e => e.ProcessingStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountStatus(ProcessingStatus status) =>
            eventCounts.FirstOrDefault(x => x.Status == status)?.Count ?? 0;

        var totalAttempts = await dbContext.ProcessingAttempts.AsNoTracking().CountAsync(cancellationToken);
        var failedAttempts = await dbContext.ProcessingAttempts
            .AsNoTracking()
            .CountAsync(a => a.Outcome != AttemptOutcome.Succeeded, cancellationToken);

        var avgDuration = await dbContext.ProcessingAttempts
            .AsNoTracking()
            .Where(a => a.DurationMs.HasValue)
            .AverageAsync(a => (double?)a.DurationMs, cancellationToken);

        var lastProcessedAt = await dbContext.Events
            .AsNoTracking()
            .Where(e => e.ProcessedAt.HasValue)
            .MaxAsync(e => e.ProcessedAt, cancellationToken);

        return new ProcessingHealthDto(
            PendingCount: CountStatus(ProcessingStatus.Pending),
            ProcessingCount: CountStatus(ProcessingStatus.Processing),
            ProcessedCount: CountStatus(ProcessingStatus.Processed),
            FailedCount: CountStatus(ProcessingStatus.Failed),
            DeadLetteredCount: CountStatus(ProcessingStatus.DeadLettered),
            TotalAttempts: totalAttempts,
            FailedAttempts: failedAttempts,
            AverageDurationMs: avgDuration,
            LastProcessedAt: lastProcessedAt);
    }

    public async Task<SystemStatusDto> GetSystemStatusAsync(CancellationToken cancellationToken = default)
    {
        var canConnect = false;
        try
        {
            canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            canConnect = false;
        }

        return new SystemStatusDto(
            Service: "EventHorizon.Api",
            Status: canConnect ? "Ready" : "Degraded",
            DatabaseConnected: canConnect,
            DatabaseProvider: dbContext.Database.ProviderName ?? "Microsoft.EntityFrameworkCore.Sqlite",
            TimestampUtc: DateTimeOffset.UtcNow);
    }

    public async Task<DashboardActivityDto> GetActivityAsync(CancellationToken cancellationToken = default)
    {
        var statusGroups = await dbContext.SecurityAlerts
            .AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountAlertStatus(AlertStatus status) =>
            statusGroups.FirstOrDefault(x => x.Status == status)?.Count ?? 0;

        var lifecycle = new AlertLifecycleBreakdownDto(
            Open: CountAlertStatus(AlertStatus.Open),
            Acknowledged: CountAlertStatus(AlertStatus.Acknowledged),
            Investigating: CountAlertStatus(AlertStatus.Investigating),
            Resolved: CountAlertStatus(AlertStatus.Resolved),
            Dismissed: CountAlertStatus(AlertStatus.Dismissed));

        var severityGroups = await dbContext.SecurityAlerts
            .AsNoTracking()
            .Where(a => a.Status != AlertStatus.Resolved && a.Status != AlertStatus.Dismissed)
            .GroupBy(a => a.Severity)
            .Select(g => new { Severity = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int CountSeverity(AlertSeverity severity) =>
            severityGroups.FirstOrDefault(x => x.Severity == severity)?.Count ?? 0;

        var activeSeverity = new AlertSeverityBreakdownDto(
            Low: CountSeverity(AlertSeverity.Low),
            Medium: CountSeverity(AlertSeverity.Medium),
            High: CountSeverity(AlertSeverity.High),
            Critical: CountSeverity(AlertSeverity.Critical));

        var recentAttempts = await dbContext.ProcessingAttempts
            .AsNoTracking()
            .OrderByDescending(a => a.StartedAt)
            .Take(8)
            .Select(a => new RecentAttemptDto(
                a.Id,
                a.EventId,
                a.Event.EventType,
                a.AttemptNumber,
                a.Outcome,
                a.DurationMs,
                a.WorkerInstance,
                a.StartedAt,
                a.ErrorMessage))
            .ToListAsync(cancellationToken);

        var recentInvestigations = await dbContext.AlertHistoryEntries
            .AsNoTracking()
            .OrderByDescending(h => h.CreatedAt)
            .Take(8)
            .Select(h => new RecentInvestigationActivityDto(
                h.Id,
                h.AlertId,
                h.Alert.Title,
                h.Action,
                h.FromStatus,
                h.ToStatus,
                h.ActorUsername,
                h.Details,
                h.CreatedAt))
            .ToListAsync(cancellationToken);

        return new DashboardActivityDto(
            AlertLifecycle: lifecycle,
            ActiveAlertSeverity: activeSeverity,
            RecentAttempts: recentAttempts,
            RecentInvestigations: recentInvestigations);
    }
}
