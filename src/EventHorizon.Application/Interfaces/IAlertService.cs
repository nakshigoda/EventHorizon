using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Common;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Interfaces;

public interface IAlertService
{
    Task<PagedResult<AlertSummaryDto>> ListAsync(
        AlertStatus? status,
        AlertSeverity? severity,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);
    Task<AlertDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AlertInvestigationDto?> GetInvestigationAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AlertDetailDto?> UpdateStatusAsync(Guid id, UpdateAlertStatusRequest request, CancellationToken cancellationToken = default);
    Task<AlertDetailDto?> UpdateStatusAsync(Guid id, UpdateAlertStatusRequest request, string actorUsername, CancellationToken cancellationToken = default);
    Task<AlertInvestigationNoteDto?> AddNoteAsync(
        Guid id,
        AddInvestigationNoteRequest request,
        Guid? authorUserId,
        string authorUsername,
        CancellationToken cancellationToken = default);
}
