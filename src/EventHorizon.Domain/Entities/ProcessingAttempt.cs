using EventHorizon.Domain.Enums;

namespace EventHorizon.Domain.Entities;

public sealed class ProcessingAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EventId { get; set; }
    public EventRecord Event { get; set; } = null!;

    public int AttemptNumber { get; set; }
    public AttemptOutcome Outcome { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public long? DurationMs { get; set; }
    public string? ErrorMessage { get; set; }
    public string WorkerInstance { get; set; } = string.Empty;
}
