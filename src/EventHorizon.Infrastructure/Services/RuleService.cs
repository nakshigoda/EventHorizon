using System.Linq.Expressions;
using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class RuleService(EventHorizonDbContext dbContext) : IRuleService
{
    private static readonly HashSet<string> AllowedGroupByFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Actor",
        "IpAddress",
        "Source",
        "Target",
        "CorrelationId"
    };

    private static readonly HashSet<string> AllowedMatchFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Actor",
        "Source",
        "Target",
        "IpAddress",
        "CorrelationId",
        "PayloadJson"
    };

    private static readonly Expression<Func<DetectionRule, DetectionRuleDto>> ProjectToDto = r =>
        new DetectionRuleDto(
            r.Id,
            r.Name,
            r.Description,
            r.ConditionType,
            r.EventTypePattern,
            r.SourcePattern,
            r.MinimumSeverity,
            r.GroupByField,
            r.ThresholdCount,
            r.WindowSeconds,
            r.MatchField,
            r.MatchPattern,
            r.ResultingSeverity,
            r.CooldownSeconds,
            r.IsEnabled,
            r.CreatedAt,
            r.UpdatedAt);

    public async Task<IReadOnlyList<DetectionRuleDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.DetectionRules
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(ProjectToDto)
            .ToListAsync(cancellationToken);
    }

    public async Task<DetectionRuleDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.DetectionRules
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(ProjectToDto)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<DetectionRuleDto> CreateAsync(
        CreateDetectionRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = request.Name.Trim();
        var now = DateTimeOffset.UtcNow;

        var entity = new DetectionRule
        {
            Name = normalizedName,
            Description = request.Description.Trim(),
            ConditionType = request.ConditionType,
            EventTypePattern = request.EventTypePattern.Trim(),
            SourcePattern = NormalizeOptional(request.SourcePattern),
            MinimumSeverity = request.MinimumSeverity,
            GroupByField = NormalizeOptional(request.GroupByField),
            ThresholdCount = request.ThresholdCount,
            WindowSeconds = request.WindowSeconds,
            MatchField = NormalizeOptional(request.MatchField),
            MatchPattern = NormalizeOptional(request.MatchPattern),
            ResultingSeverity = request.ResultingSeverity,
            CooldownSeconds = request.CooldownSeconds,
            IsEnabled = request.IsEnabled,
            CreatedAt = now,
            UpdatedAt = now
        };

        ValidateRule(entity);
        await EnsureUniqueNameAsync(entity.Name, excludeId: null, cancellationToken);

        dbContext.DetectionRules.Add(entity);
        await SaveWithConflictHandlingAsync(entity.Name, cancellationToken);

        return (await GetByIdAsync(entity.Id, cancellationToken))!;
    }

    public async Task<DetectionRuleDto?> UpdateAsync(
        Guid id,
        UpdateDetectionRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.DetectionRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null)
            return null;

        if (request.Name is not null)
        {
            var trimmedName = request.Name.Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
                throw new RequestValidationException("Rule name cannot be empty.");

            entity.Name = trimmedName;
        }

        if (request.Description is not null)
            entity.Description = request.Description.Trim();

        if (request.IsEnabled.HasValue)
            entity.IsEnabled = request.IsEnabled.Value;

        if (request.ResultingSeverity.HasValue)
            entity.ResultingSeverity = request.ResultingSeverity.Value;

        if (request.ThresholdCount.HasValue)
            entity.ThresholdCount = request.ThresholdCount.Value;

        if (request.WindowSeconds.HasValue)
            entity.WindowSeconds = request.WindowSeconds.Value;

        if (request.CooldownSeconds.HasValue)
            entity.CooldownSeconds = request.CooldownSeconds.Value;

        ValidateRule(entity);
        await EnsureUniqueNameAsync(entity.Name, excludeId: entity.Id, cancellationToken);

        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await SaveWithConflictHandlingAsync(entity.Name, cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        var normalizedLower = name.ToLowerInvariant();
        var exists = await dbContext.DetectionRules
            .AsNoTracking()
            .AnyAsync(
                r => r.Name.ToLower() == normalizedLower && (!excludeId.HasValue || r.Id != excludeId.Value),
                cancellationToken);

        if (exists)
            throw new ConflictException($"A detection rule named '{name}' already exists.");
    }

    private async Task SaveWithConflictHandlingAsync(string ruleName, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 } ||
            ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            throw new ConflictException($"A detection rule named '{ruleName}' already exists.");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void ValidateRule(DetectionRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Name))
            throw new RequestValidationException("Rule name is required.");

        if (string.IsNullOrWhiteSpace(rule.EventTypePattern))
            throw new RequestValidationException("EventTypePattern is required.");

        if (!Enum.IsDefined(rule.ConditionType))
            throw new RequestValidationException($"Invalid ConditionType '{rule.ConditionType}'.");

        if (!Enum.IsDefined(rule.ResultingSeverity))
            throw new RequestValidationException($"Invalid ResultingSeverity '{rule.ResultingSeverity}'.");

        if (rule.MinimumSeverity.HasValue && !Enum.IsDefined(rule.MinimumSeverity.Value))
            throw new RequestValidationException($"Invalid MinimumSeverity '{rule.MinimumSeverity.Value}'.");

        if (rule.ThresholdCount < 1)
            throw new RequestValidationException("ThresholdCount must be at least 1.");

        if (rule.WindowSeconds < 1)
            throw new RequestValidationException("WindowSeconds must be at least 1.");

        if (rule.CooldownSeconds < 0)
            throw new RequestValidationException("CooldownSeconds cannot be negative.");

        switch (rule.ConditionType)
        {
            case RuleConditionType.Threshold:
                if (string.IsNullOrWhiteSpace(rule.GroupByField) || !AllowedGroupByFields.Contains(rule.GroupByField))
                {
                    throw new RequestValidationException(
                        $"Threshold rules require GroupByField to be one of: {string.Join(", ", AllowedGroupByFields)}.");
                }
                break;

            case RuleConditionType.SeverityMatch:
                if (!rule.MinimumSeverity.HasValue)
                    throw new RequestValidationException("SeverityMatch rules require MinimumSeverity.");
                break;

            case RuleConditionType.FieldPattern:
                if (string.IsNullOrWhiteSpace(rule.MatchField) || !AllowedMatchFields.Contains(rule.MatchField))
                {
                    throw new RequestValidationException(
                        $"FieldPattern rules require MatchField to be one of: {string.Join(", ", AllowedMatchFields)}.");
                }
                if (string.IsNullOrWhiteSpace(rule.MatchPattern))
                    throw new RequestValidationException("FieldPattern rules require a non-empty MatchPattern.");
                break;
        }
    }
}
