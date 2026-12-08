using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace EventHorizon.Worker;

public sealed class EventProcessingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<EventProcessingOptions> options,
    ILogger<EventProcessingWorker> logger) : BackgroundService
{
    private readonly string _workerInstance = $"{Environment.MachineName}-{Environment.ProcessId}";
    private bool _defaultRulesSeeded;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "EventHorizon Worker {WorkerInstance} started (PollInterval={PollIntervalSeconds}s, BatchSize={BatchSize}, Lease={LeaseDurationSeconds}s).",
            _workerInstance,
            options.Value.PollIntervalSeconds,
            options.Value.BatchSize,
            options.Value.LeaseDurationSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            var processedCount = 0;
            var pollIntervalSeconds = options.Value.PollIntervalSeconds;
            var batchSize = options.Value.BatchSize;

            try
            {
                using var scope = scopeFactory.CreateScope();

                if (!_defaultRulesSeeded)
                {
                    var seeder = scope.ServiceProvider.GetRequiredService<IDetectionRuleSeeder>();
                    await seeder.EnsureDefaultRulesAsync(stoppingToken);
                    _defaultRulesSeeded = true;
                }

                var configService = scope.ServiceProvider.GetRequiredService<ISystemConfigService>();
                var effectiveConfig = await configService.GetAsync(stoppingToken);
                pollIntervalSeconds = effectiveConfig.PollIntervalSeconds;
                batchSize = effectiveConfig.BatchSize;

                var processor = scope.ServiceProvider.GetRequiredService<IEventProcessingService>();
                processedCount = await processor.ProcessPendingBatchAsync(_workerInstance, stoppingToken);

                if (processedCount > 0)
                {
                    logger.LogInformation(
                        "Worker {WorkerInstance} processed {ProcessedCount} event(s).",
                        _workerInstance,
                        processedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled error in EventProcessingWorker loop.");
            }

            if (processedCount >= batchSize)
                continue;

            var delay = TimeSpan.FromSeconds(Math.Max(1, pollIntervalSeconds));
            await Task.Delay(delay, stoppingToken);
        }
    }
}
