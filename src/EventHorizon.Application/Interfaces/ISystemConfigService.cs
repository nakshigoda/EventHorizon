using EventHorizon.Application.Contracts.System;

namespace EventHorizon.Application.Interfaces;

public interface ISystemConfigService
{
    Task<SystemConfigDto> GetAsync(CancellationToken cancellationToken = default);
    Task<SystemConfigDto> UpdateAsync(
        UpdateSystemConfigRequest request,
        string updatedBy,
        CancellationToken cancellationToken = default);
}
