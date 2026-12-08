using System.ComponentModel.DataAnnotations;

namespace EventHorizon.Application.Contracts.System;

public sealed record SystemConfigDto(
    int PollIntervalSeconds,
    int BatchSize,
    int DefaultMaxRetries,
    int RetryBackoffBaseSeconds,
    int LeaseDurationSeconds,
    DateTimeOffset UpdatedAt,
    string UpdatedBy);

public sealed record UpdateSystemConfigRequest(
    [Range(1, 3600)] int PollIntervalSeconds,
    [Range(1, 500)] int BatchSize,
    [Range(0, 20)] int DefaultMaxRetries,
    [Range(1, 3600)] int RetryBackoffBaseSeconds,
    [Range(5, 3600)] int LeaseDurationSeconds);
