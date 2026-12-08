using EventHorizon.Domain.Enums;

namespace EventHorizon.Domain.Entities;

public sealed class EventRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EventType { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public EventSeverity Severity { get; set; } = EventSeverity.Info;
    public string? Actor { get; set; }
    public string? Target { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public string PayloadJson { get; set; } = "{}";

    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public ProcessingStatus ProcessingStatus { get; set; } = ProcessingStatus.Pending;
    public int RetryCount { get; set; }
    public int MaxRetries { get; set; } = 3;
    public DateTimeOffset? NextRetryAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public string? ClaimedBy { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? LastError { get; set; }
    public Guid ConcurrencyToken { get; set; } = Guid.NewGuid();

    public ICollection<ProcessingAttempt> ProcessingAttempts { get; set; } = new List<ProcessingAttempt>();
    public ICollection<SecurityAlert> TriggeredAlerts { get; set; } = new List<SecurityAlert>();
    public ICollection<AlertEvent> AlertLinks { get; set; } = new List<AlertEvent>();
}
