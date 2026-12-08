namespace EventHorizon.Application.Interfaces;

public interface IEventProcessingService
{
    Task<int> ProcessPendingBatchAsync(string workerInstance, CancellationToken cancellationToken = default);
}
