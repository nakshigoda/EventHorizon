using EventHorizon.Domain.Entities;

namespace EventHorizon.Application.Interfaces;

public interface IDetectionContextProvider
{
    Task<IReadOnlyList<EventRecord>> GetWindowEventsAsync(
        EventRecord currentEvent,
        DetectionRule rule,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        CancellationToken cancellationToken = default);
}
