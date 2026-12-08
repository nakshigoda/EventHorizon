using EventHorizon.Application.Detection;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Persistence;

public sealed class EfDetectionContextProvider(EventHorizonDbContext dbContext) : IDetectionContextProvider
{
    public async Task<IReadOnlyList<EventRecord>> GetWindowEventsAsync(
        EventRecord currentEvent,
        DetectionRule rule,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        CancellationToken cancellationToken = default)
    {
        var groupValue = DetectionEngine.ExtractField(currentEvent, rule.GroupByField);
        if (string.IsNullOrWhiteSpace(groupValue))
            return [];

        var normalizedValue = groupValue.Trim().ToLowerInvariant();

        var query = dbContext.Events
            .AsNoTracking()
            .Where(e => e.OccurredAt >= windowStart && e.OccurredAt <= windowEnd);

        query = rule.GroupByField!.Trim().ToLowerInvariant() switch
        {
            "actor" => query.Where(e => e.Actor != null && e.Actor.ToLower() == normalizedValue),
            "ipaddress" => query.Where(e => e.IpAddress != null && e.IpAddress.ToLower() == normalizedValue),
            "source" => query.Where(e => e.Source.ToLower() == normalizedValue),
            "target" => query.Where(e => e.Target != null && e.Target.ToLower() == normalizedValue),
            "correlationid" => query.Where(e => e.CorrelationId != null && e.CorrelationId.ToLower() == normalizedValue),
            _ => query.Where(_ => false)
        };

        return await query
            .OrderBy(e => e.OccurredAt)
            .Take(500)
            .ToListAsync(cancellationToken);
    }
}
