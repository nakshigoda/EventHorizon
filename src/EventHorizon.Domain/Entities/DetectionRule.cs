using EventHorizon.Domain.Enums;

namespace EventHorizon.Domain.Entities;

public sealed class DetectionRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public RuleConditionType ConditionType { get; set; } = RuleConditionType.Threshold;
    public string EventTypePattern { get; set; } = string.Empty;
    public string? SourcePattern { get; set; }
    public EventSeverity? MinimumSeverity { get; set; }
    public string? GroupByField { get; set; }
    public int ThresholdCount { get; set; } = 1;
    public int WindowSeconds { get; set; } = 300;
    public string? MatchField { get; set; }
    public string? MatchPattern { get; set; }
    public AlertSeverity ResultingSeverity { get; set; } = AlertSeverity.Medium;
    public int CooldownSeconds { get; set; } = 300;
    public bool IsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<SecurityAlert> Alerts { get; set; } = new List<SecurityAlert>();
}
