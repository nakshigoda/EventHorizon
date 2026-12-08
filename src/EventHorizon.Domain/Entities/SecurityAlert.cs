using EventHorizon.Domain.Enums;

namespace EventHorizon.Domain.Entities;

public sealed class SecurityAlert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; } = AlertSeverity.Medium;
    public AlertStatus Status { get; set; } = AlertStatus.Open;
    public string? Fingerprint { get; set; }

    public Guid RuleId { get; set; }
    public DetectionRule Rule { get; set; } = null!;

    public Guid? TriggeringEventId { get; set; }
    public EventRecord? TriggeringEvent { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }

    public ICollection<AlertEvent> AlertLinks { get; set; } = new List<AlertEvent>();
    public ICollection<AlertInvestigationNote> InvestigationNotes { get; set; } = new List<AlertInvestigationNote>();
    public ICollection<AlertHistoryEntry> HistoryEntries { get; set; } = new List<AlertHistoryEntry>();
}
