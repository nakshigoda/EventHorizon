using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Dashboard;

public sealed record DashboardOverviewDto(
    int TotalEvents,
    int PendingEvents,
    int ProcessingEvents,
    int ProcessedEvents,
    int FailedEvents,
    int DeadLetteredEvents,
    int OpenAlerts,
    int CriticalAlerts,
    int EnabledRules,
    DateTimeOffset GeneratedAt);

public sealed record ProcessingHealthDto(
    int PendingCount,
    int ProcessingCount,
    int ProcessedCount,
    int FailedCount,
    int DeadLetteredCount,
    int TotalAttempts,
    int FailedAttempts,
    double? AverageDurationMs,
    DateTimeOffset? LastProcessedAt);

public sealed record SystemStatusDto(
    string Service,
    string Status,
    bool DatabaseConnected,
    string DatabaseProvider,
    DateTimeOffset TimestampUtc);

public sealed record AlertLifecycleBreakdownDto(
    int Open,
    int Acknowledged,
    int Investigating,
    int Resolved,
    int Dismissed);

public sealed record AlertSeverityBreakdownDto(
    int Low,
    int Medium,
    int High,
    int Critical);

public sealed record RecentAttemptDto(
    Guid Id,
    Guid EventId,
    string EventType,
    int AttemptNumber,
    AttemptOutcome Outcome,
    long? DurationMs,
    string WorkerInstance,
    DateTimeOffset StartedAt,
    string? ErrorMessage);

public sealed record RecentInvestigationActivityDto(
    Guid Id,
    Guid AlertId,
    string AlertTitle,
    string Action,
    AlertStatus? FromStatus,
    AlertStatus? ToStatus,
    string ActorUsername,
    string? Details,
    DateTimeOffset CreatedAt);

public sealed record DashboardActivityDto(
    AlertLifecycleBreakdownDto AlertLifecycle,
    AlertSeverityBreakdownDto ActiveAlertSeverity,
    IReadOnlyList<RecentAttemptDto> RecentAttempts,
    IReadOnlyList<RecentInvestigationActivityDto> RecentInvestigations);
