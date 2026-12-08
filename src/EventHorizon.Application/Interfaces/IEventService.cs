using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Interfaces;

public interface IEventService
{
    Task<IngestEventResponse> IngestAsync(IngestEventRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<EventSummaryDto>> ListAsync(
        ProcessingStatus? status,
        EventSeverity? severity,
        string? eventType,
        string? source,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);
    Task<EventDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken = default);
}
