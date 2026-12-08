using EventHorizon.Application.Contracts.System;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EventHorizon.Infrastructure.Services;

public sealed class SystemConfigService(
    EventHorizonDbContext dbContext,
    IOptions<EventProcessingOptions> defaults) : ISystemConfigService
{
    public async Task<SystemConfigDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var config = await EnsureConfigEntityAsync(cancellationToken);
        return MapToDto(config);
    }

    public async Task<SystemConfigDto> UpdateAsync(
        UpdateSystemConfigRequest request,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var config = await EnsureConfigEntityAsync(cancellationToken);

        config.PollIntervalSeconds = request.PollIntervalSeconds;
        config.BatchSize = request.BatchSize;
        config.DefaultMaxRetries = request.DefaultMaxRetries;
        config.RetryBackoffBaseSeconds = request.RetryBackoffBaseSeconds;
        config.LeaseDurationSeconds = request.LeaseDurationSeconds;
        config.UpdatedAt = DateTimeOffset.UtcNow;
        config.UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? "admin" : updatedBy.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapToDto(config);
    }

    private static void ValidateRequest(UpdateSystemConfigRequest request)
    {
        if (request.PollIntervalSeconds is < 1 or > 3600)
            throw new RequestValidationException("PollIntervalSeconds must be between 1 and 3600.");
        if (request.BatchSize is < 1 or > 500)
            throw new RequestValidationException("BatchSize must be between 1 and 500.");
        if (request.DefaultMaxRetries is < 0 or > 20)
            throw new RequestValidationException("DefaultMaxRetries must be between 0 and 20.");
        if (request.RetryBackoffBaseSeconds is < 1 or > 3600)
            throw new RequestValidationException("RetryBackoffBaseSeconds must be between 1 and 3600.");
        if (request.LeaseDurationSeconds is < 5 or > 3600)
            throw new RequestValidationException("LeaseDurationSeconds must be between 5 and 3600.");
    }

    private async Task<SystemConfig> EnsureConfigEntityAsync(CancellationToken cancellationToken)
    {
        var existing = await dbContext.SystemConfigs.FirstOrDefaultAsync(c => c.Id == 1, cancellationToken);
        if (existing is not null)
            return existing;

        var fallback = defaults.Value;
        var entity = new SystemConfig
        {
            Id = 1,
            PollIntervalSeconds = fallback.PollIntervalSeconds,
            BatchSize = fallback.BatchSize,
            DefaultMaxRetries = fallback.DefaultMaxRetries,
            RetryBackoffBaseSeconds = fallback.RetryBackoffBaseSeconds,
            LeaseDurationSeconds = fallback.LeaseDurationSeconds,
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedBy = "system-defaults"
        };

        dbContext.SystemConfigs.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    private static SystemConfigDto MapToDto(SystemConfig config) =>
        new(
            config.PollIntervalSeconds,
            config.BatchSize,
            config.DefaultMaxRetries,
            config.RetryBackoffBaseSeconds,
            config.LeaseDurationSeconds,
            config.UpdatedAt,
            config.UpdatedBy);
}
