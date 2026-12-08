using System.Text.Json;
using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EventHorizon.Infrastructure.Services;

public sealed class EventService(
    EventHorizonDbContext dbContext,
    IOptions<EventProcessingOptions> processingOptions) : IEventService
{
    public async Task<IngestEventResponse> IngestAsync(
        IngestEventRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Severity))
            throw new RequestValidationException($"Invalid severity value '{request.Severity}'.");

        var normalizedPayload = NormalizeAndValidatePayloadJson(request.PayloadJson);

        var rawDefaultMaxRetries = await dbContext.SystemConfigs
            .AsNoTracking()
            .Where(c => c.Id == 1)
            .Select(c => (int?)c.DefaultMaxRetries)
            .FirstOrDefaultAsync(cancellationToken) ?? processingOptions.Value.DefaultMaxRetries;
        var defaultMaxRetries = Math.Clamp(rawDefaultMaxRetries, 0, 20);

        var now = DateTimeOffset.UtcNow;
        var entity = new EventRecord
        {
            EventType = request.EventType.Trim(),
            Source = request.Source.Trim(),
            Severity = request.Severity,
            Actor = request.Actor?.Trim(),
            Target = request.Target?.Trim(),
            IpAddress = request.IpAddress?.Trim(),
            CorrelationId = request.CorrelationId?.Trim(),
            PayloadJson = normalizedPayload,
            OccurredAt = request.OccurredAt ?? now,
            ReceivedAt = now,
            ProcessingStatus = ProcessingStatus.Pending,
            MaxRetries = defaultMaxRetries
        };

        dbContext.Events.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new IngestEventResponse(entity.Id, entity.ProcessingStatus, entity.ReceivedAt);
    }

    private static string NormalizeAndValidatePayloadJson(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return "{}";

        try
        {
            using var _ = JsonDocument.Parse(payloadJson);
            return payloadJson;
        }
        catch (JsonException)
        {
            throw new RequestValidationException("PayloadJson must contain valid JSON.");
        }
    }

    public async Task<PagedResult<EventSummaryDto>> ListAsync(
        ProcessingStatus? status,
        EventSeverity? severity,
        string? eventType,
        string? source,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = dbContext.Events.AsNoTracking();

        if (status.HasValue)
            query = query.Where(e => e.ProcessingStatus == status.Value);

        if (severity.HasValue)
            query = query.Where(e => e.Severity == severity.Value);

        if (!string.IsNullOrWhiteSpace(eventType))
            query = query.Where(e => e.EventType == eventType.Trim());

        if (!string.IsNullOrWhiteSpace(source))
            query = query.Where(e => e.Source == source.Trim());

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(e => e.ReceivedAt)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(e => new EventSummaryDto(
                e.Id,
                e.EventType,
                e.Source,
                e.Severity,
                e.Actor,
                e.Target,
                e.IpAddress,
                e.ProcessingStatus,
                e.RetryCount,
                e.MaxRetries,
                e.OccurredAt,
                e.ReceivedAt,
                e.ProcessedAt,
                e.LastError))
            .ToListAsync(cancellationToken);

        return new PagedResult<EventSummaryDto>(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public async Task<EventDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Events
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new EventDetailDto(
                e.Id,
                e.EventType,
                e.Source,
                e.Severity,
                e.Actor,
                e.Target,
                e.IpAddress,
                e.CorrelationId,
                e.PayloadJson,
                e.ProcessingStatus,
                e.RetryCount,
                e.MaxRetries,
                e.NextRetryAt,
                e.OccurredAt,
                e.ReceivedAt,
                e.ProcessedAt,
                e.LastError,
                e.ProcessingAttempts
                    .OrderBy(a => a.AttemptNumber)
                    .Select(a => new ProcessingAttemptDto(
                        a.Id,
                        a.AttemptNumber,
                        a.Outcome,
                        a.StartedAt,
                        a.CompletedAt,
                        a.DurationMs,
                        a.ErrorMessage,
                        a.WorkerInstance))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Events.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (entity is null)
            return false;

        if (entity.ProcessingStatus is not (ProcessingStatus.Failed or ProcessingStatus.DeadLettered))
        {
            throw new ConflictException(
                $"Event '{id}' in status '{entity.ProcessingStatus}' cannot be manually requeued. Only Failed or DeadLettered events can be retried.");
        }

        var now = DateTimeOffset.UtcNow;
        if (entity.LockedUntil.HasValue && entity.LockedUntil.Value > now)
        {
            throw new ConflictException(
                $"Event '{id}' is currently locked by worker '{entity.ClaimedBy ?? "unknown"}' until {entity.LockedUntil.Value:O}.");
        }

        entity.ProcessingStatus = ProcessingStatus.Pending;
        entity.RetryCount = 0;
        entity.NextRetryAt = now;
        entity.LockedUntil = null;
        entity.ClaimedBy = null;
        entity.ProcessedAt = null;
        entity.LastError = null;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException($"Event '{id}' was modified concurrently by another process.");
        }

        return true;
    }
}
