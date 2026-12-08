using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Detection;

public sealed record RuleMatchResult(
    Guid RuleId,
    string Title,
    string Description,
    AlertSeverity Severity,
    string Fingerprint,
    int CooldownSeconds,
    DateTimeOffset OccurredAt,
    IReadOnlyList<Guid> CorrelatedEventIds);
