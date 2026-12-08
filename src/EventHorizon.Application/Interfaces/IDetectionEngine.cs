using EventHorizon.Application.Detection;
using EventHorizon.Domain.Entities;

namespace EventHorizon.Application.Interfaces;

public interface IDetectionEngine
{
    Task<IReadOnlyList<RuleMatchResult>> EvaluateAsync(
        EventRecord currentEvent,
        IReadOnlyList<DetectionRule> rules,
        IDetectionContextProvider contextProvider,
        CancellationToken cancellationToken = default);
}
