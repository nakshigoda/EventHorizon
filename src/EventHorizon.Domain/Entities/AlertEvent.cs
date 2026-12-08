namespace EventHorizon.Domain.Entities;

public sealed class AlertEvent
{
    public Guid AlertId { get; set; }
    public SecurityAlert Alert { get; set; } = null!;

    public Guid EventId { get; set; }
    public EventRecord Event { get; set; } = null!;

    public DateTimeOffset LinkedAt { get; set; } = DateTimeOffset.UtcNow;
}
