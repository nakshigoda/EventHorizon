using EventHorizon.Application.Contracts.Rules;

namespace EventHorizon.Application.Interfaces;

public interface IRuleService
{
    Task<IReadOnlyList<DetectionRuleDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<DetectionRuleDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DetectionRuleDto> CreateAsync(CreateDetectionRuleRequest request, CancellationToken cancellationToken = default);
    Task<DetectionRuleDto?> UpdateAsync(Guid id, UpdateDetectionRuleRequest request, CancellationToken cancellationToken = default);
}
