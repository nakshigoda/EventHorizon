using System.ComponentModel.DataAnnotations;

namespace EventHorizon.Application.Options;

public sealed class EventProcessingOptions
{
    public const string SectionName = "EventProcessing";

    [Range(1, 3600)]
    public int PollIntervalSeconds { get; set; } = 3;

    [Range(1, 500)]
    public int BatchSize { get; set; } = 25;

    [Range(0, 20)]
    public int DefaultMaxRetries { get; set; } = 3;

    [Range(1, 3600)]
    public int RetryBackoffBaseSeconds { get; set; } = 10;

    [Range(5, 3600)]
    public int LeaseDurationSeconds { get; set; } = 60;
}
