using System.ComponentModel.DataAnnotations;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Events;

public sealed record IngestEventRequest(
    [Required, MaxLength(128)] string EventType,
    [Required, MaxLength(128)] string Source,
    EventSeverity Severity = EventSeverity.Info,
    [MaxLength(128)] string? Actor = null,
    [MaxLength(256)] string? Target = null,
    [MaxLength(64)] string? IpAddress = null,
    [MaxLength(128)] string? CorrelationId = null,
    string? PayloadJson = null,
    DateTimeOffset? OccurredAt = null);

public sealed record IngestEventResponse(
    Guid Id,
    ProcessingStatus ProcessingStatus,
    DateTimeOffset ReceivedAt);

public sealed record ProcessingAttemptDto(
    Guid Id,
    int AttemptNumber,
    AttemptOutcome Outcome,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs,
    string? ErrorMessage,
    string WorkerInstance);

public sealed record EventSummaryDto(
    Guid Id,
    string EventType,
    string Source,
    EventSeverity Severity,
    string? Actor,
    string? Target,
    string? IpAddress,
    ProcessingStatus ProcessingStatus,
    int RetryCount,
    int MaxRetries,
    DateTimeOffset OccurredAt,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? ProcessedAt,
    string? LastError);

public sealed record EventDetailDto(
    Guid Id,
    string EventType,
    string Source,
    EventSeverity Severity,
    string? Actor,
    string? Target,
    string? IpAddress,
    string? CorrelationId,
    string PayloadJson,
    ProcessingStatus ProcessingStatus,
    int RetryCount,
    int MaxRetries,
    DateTimeOffset? NextRetryAt,
    DateTimeOffset OccurredAt,
    DateTimeOffset ReceivedAt,
    DateTimeOffset? ProcessedAt,
    string? LastError,
    IReadOnlyList<ProcessingAttemptDto> Attempts);
