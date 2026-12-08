using EventHorizon.Application.Contracts.Scenarios;

namespace EventHorizon.Application.Interfaces;

public interface IScenarioService
{
    IReadOnlyList<ScenarioDefinitionDto> GetScenarios();
    Task<ScenarioRunResponse?> RunScenarioAsync(
        string key,
        RunScenarioRequest? request = null,
        CancellationToken cancellationToken = default);
    Task<ScenarioRunStatusDto?> GetRunStatusAsync(
        string correlationId,
        CancellationToken cancellationToken = default);
}
