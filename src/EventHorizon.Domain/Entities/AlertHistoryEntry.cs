using EventHorizon.Domain.Enums;

namespace EventHorizon.Domain.Entities;

public sealed class AlertHistoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlertId { get; set; }
    public SecurityAlert Alert { get; set; } = null!;

    public string Action { get; set; } = string.Empty;
    public AlertStatus? FromStatus { get; set; }
    public AlertStatus? ToStatus { get; set; }
    public string ActorUsername { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
