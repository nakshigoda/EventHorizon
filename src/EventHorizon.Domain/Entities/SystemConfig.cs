namespace EventHorizon.Domain.Entities;

public sealed class SystemConfig
{
    public int Id { get; set; } = 1;
    public int PollIntervalSeconds { get; set; } = 3;
    public int BatchSize { get; set; } = 25;
    public int DefaultMaxRetries { get; set; } = 3;
    public int RetryBackoffBaseSeconds { get; set; } = 10;
    public int LeaseDurationSeconds { get; set; } = 60;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string UpdatedBy { get; set; } = "system";
}
