using System.ComponentModel.DataAnnotations;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Alerts;

public sealed record AlertSummaryDto(
    Guid Id,
    string Title,
    string Description,
    AlertSeverity Severity,
    AlertStatus Status,
    Guid RuleId,
    string RuleName,
    Guid? TriggeringEventId,
    int CorrelatedEventCount,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset? ResolvedAt);

public sealed record AlertDetailDto(
    Guid Id,
    string Title,
    string Description,
    AlertSeverity Severity,
    AlertStatus Status,
    string? Fingerprint,
    Guid RuleId,
    string RuleName,
    Guid? TriggeringEventId,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset? ResolvedAt,
    string? ResolutionNotes,
    IReadOnlyList<Guid> CorrelatedEventIds);

public sealed record UpdateAlertStatusRequest(
    AlertStatus Status,
    [MaxLength(2000)] string? ResolutionNotes = null);

public sealed record AlertInvestigationNoteDto(
    Guid Id,
    Guid AlertId,
    Guid? AuthorUserId,
    string AuthorUsername,
    string Content,
    DateTimeOffset CreatedAt);

public sealed record AlertHistoryEntryDto(
    Guid Id,
    Guid AlertId,
    string Action,
    AlertStatus? FromStatus,
    AlertStatus? ToStatus,
    string ActorUsername,
    string? Details,
    DateTimeOffset CreatedAt);

public sealed record AddInvestigationNoteRequest(
    [Required, MaxLength(2000)] string Content);

public sealed record AlertInvestigationDto(
    AlertDetailDto Alert,
    DetectionRuleDto Rule,
    IReadOnlyList<EventDetailDto> CorrelatedEvents,
    IReadOnlyList<AlertInvestigationNoteDto> Notes,
    IReadOnlyList<AlertHistoryEntryDto> History,
    string RecommendedAction);
