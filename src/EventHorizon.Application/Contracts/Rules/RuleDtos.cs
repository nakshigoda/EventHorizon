using System.ComponentModel.DataAnnotations;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Rules;

public sealed record DetectionRuleDto(
    Guid Id,
    string Name,
    string Description,
    RuleConditionType ConditionType,
    string EventTypePattern,
    string? SourcePattern,
    EventSeverity? MinimumSeverity,
    string? GroupByField,
    int ThresholdCount,
    int WindowSeconds,
    string? MatchField,
    string? MatchPattern,
    AlertSeverity ResultingSeverity,
    int CooldownSeconds,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateDetectionRuleRequest(
    [Required, MaxLength(128)] string Name,
    [MaxLength(512)] string Description,
    RuleConditionType ConditionType,
    [Required, MaxLength(128)] string EventTypePattern,
    [MaxLength(128)] string? SourcePattern,
    EventSeverity? MinimumSeverity,
    [MaxLength(64)] string? GroupByField,
    int ThresholdCount,
    int WindowSeconds,
    [MaxLength(64)] string? MatchField,
    [MaxLength(256)] string? MatchPattern,
    AlertSeverity ResultingSeverity,
    int CooldownSeconds = 300,
    bool IsEnabled = true);

public sealed record UpdateDetectionRuleRequest(
    [MaxLength(128)] string? Name,
    [MaxLength(512)] string? Description,
    bool? IsEnabled,
    AlertSeverity? ResultingSeverity,
    int? ThresholdCount,
    int? WindowSeconds,
    int? CooldownSeconds);
