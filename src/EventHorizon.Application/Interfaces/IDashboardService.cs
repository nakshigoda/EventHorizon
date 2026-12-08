using EventHorizon.Application.Contracts.Dashboard;

namespace EventHorizon.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<ProcessingHealthDto> GetProcessingHealthAsync(CancellationToken cancellationToken = default);
    Task<SystemStatusDto> GetSystemStatusAsync(CancellationToken cancellationToken = default);
    Task<DashboardActivityDto> GetActivityAsync(CancellationToken cancellationToken = default);
}
