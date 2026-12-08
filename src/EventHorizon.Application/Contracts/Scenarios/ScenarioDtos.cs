using System.ComponentModel.DataAnnotations;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Scenarios;

public sealed record ScenarioDefinitionDto(
    string Key,
    string Name,
    string Category,
    string Description,
    string ExpectedRuleName,
    AlertSeverity ExpectedSeverity,
    int EventCount,
    string DefaultActor,
    string DefaultTarget);

public sealed record RunScenarioRequest(
    [MaxLength(128)] string? Actor = null,
    [MaxLength(256)] string? Target = null,
    [MaxLength(64)] string? IpAddress = null);

public sealed record ScenarioRunResponse(
    string ScenarioKey,
    string ScenarioName,
    string CorrelationId,
    int GeneratedEventCount,
    IReadOnlyList<Guid> EventIds,
    DateTimeOffset SubmittedAt);

public sealed record ScenarioRunStatusDto(
    string CorrelationId,
    int TotalEvents,
    int PendingEvents,
    int ProcessingEvents,
    int ProcessedEvents,
    int FailedEvents,
    int DeadLetteredEvents,
    bool IsCompleted,
    IReadOnlyList<Contracts.Events.EventSummaryDto> Events,
    IReadOnlyList<Contracts.Alerts.AlertSummaryDto> Alerts);
