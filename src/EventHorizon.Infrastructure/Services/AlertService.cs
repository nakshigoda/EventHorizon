using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class AlertService(EventHorizonDbContext dbContext) : IAlertService
{
    private static readonly IReadOnlyDictionary<AlertStatus, AlertStatus[]> AllowedTransitions =
        new Dictionary<AlertStatus, AlertStatus[]>
        {
            [AlertStatus.Open] = [AlertStatus.Acknowledged, AlertStatus.Investigating, AlertStatus.Resolved, AlertStatus.Dismissed],
            [AlertStatus.Acknowledged] = [AlertStatus.Investigating, AlertStatus.Resolved, AlertStatus.Dismissed],
            [AlertStatus.Investigating] = [AlertStatus.Acknowledged, AlertStatus.Resolved, AlertStatus.Dismissed],
            [AlertStatus.Resolved] = [AlertStatus.Open, AlertStatus.Investigating],
            [AlertStatus.Dismissed] = [AlertStatus.Open]
        };
    public async Task<PagedResult<AlertSummaryDto>> ListAsync(
        AlertStatus? status,
        AlertSeverity? severity,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = dbContext.SecurityAlerts.AsNoTracking();

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        if (severity.HasValue)
            query = query.Where(a => a.Severity == severity.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(a => new AlertSummaryDto(
                a.Id,
                a.Title,
                a.Description,
                a.Severity,
                a.Status,
                a.RuleId,
                a.Rule.Name,
                a.TriggeringEventId,
                a.AlertLinks.Count,
                a.OccurredAt,
                a.CreatedAt,
                a.AcknowledgedAt,
                a.ResolvedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AlertSummaryDto>(items, totalCount, normalizedPage, normalizedPageSize);
    }

    public async Task<AlertDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.SecurityAlerts
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AlertDetailDto(
                a.Id,
                a.Title,
                a.Description,
                a.Severity,
                a.Status,
                a.Fingerprint,
                a.RuleId,
                a.Rule.Name,
                a.TriggeringEventId,
                a.OccurredAt,
                a.CreatedAt,
                a.AcknowledgedAt,
                a.ResolvedAt,
                a.ResolutionNotes,
                a.AlertLinks.Select(l => l.EventId).ToList()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AlertInvestigationDto?> GetInvestigationAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var alertDetail = await GetByIdAsync(id, cancellationToken);
        if (alertDetail is null)
            return null;

        var rule = await dbContext.DetectionRules
            .AsNoTracking()
            .Where(r => r.Id == alertDetail.RuleId)
            .Select(r => new DetectionRuleDto(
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
                r.UpdatedAt))
            .FirstAsync(cancellationToken);

        var correlatedIds = alertDetail.CorrelatedEventIds;
        var correlatedEvents = correlatedIds.Count == 0
            ? []
            : await dbContext.Events
                .AsNoTracking()
                .Where(e => correlatedIds.Contains(e.Id))
                .OrderBy(e => e.OccurredAt)
                .ThenBy(e => e.ReceivedAt)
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
                .ToListAsync(cancellationToken);

        var notes = await dbContext.AlertInvestigationNotes
            .AsNoTracking()
            .Where(n => n.AlertId == id)
            .OrderBy(n => n.CreatedAt)
            .Select(n => new AlertInvestigationNoteDto(
                n.Id,
                n.AlertId,
                n.AuthorUserId,
                n.AuthorUsername,
                n.Content,
                n.CreatedAt))
            .ToListAsync(cancellationToken);

        var history = await dbContext.AlertHistoryEntries
            .AsNoTracking()
            .Where(h => h.AlertId == id)
            .OrderBy(h => h.CreatedAt)
            .Select(h => new AlertHistoryEntryDto(
                h.Id,
                h.AlertId,
                h.Action,
                h.FromStatus,
                h.ToStatus,
                h.ActorUsername,
                h.Details,
                h.CreatedAt))
            .ToListAsync(cancellationToken);

        var recommendedAction = BuildRecommendedAction(rule);

        return new AlertInvestigationDto(
            alertDetail,
            rule,
            correlatedEvents,
            notes,
            history,
            recommendedAction);
    }

    public Task<AlertDetailDto?> UpdateStatusAsync(
        Guid id,
        UpdateAlertStatusRequest request,
        CancellationToken cancellationToken = default) =>
        UpdateStatusAsync(id, request, "system", cancellationToken);

    public async Task<AlertDetailDto?> UpdateStatusAsync(
        Guid id,
        UpdateAlertStatusRequest request,
        string actorUsername,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Status))
            throw new RequestValidationException($"Invalid alert status '{request.Status}'.");

        var alert = await dbContext.SecurityAlerts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (alert is null)
            return null;

        var actor = string.IsNullOrWhiteSpace(actorUsername) ? "system" : actorUsername.Trim();
        var now = DateTimeOffset.UtcNow;
        var previousStatus = alert.Status;
        var statusChanged = alert.Status != request.Status;

        if (statusChanged)
        {
            if (!AllowedTransitions.TryGetValue(alert.Status, out var allowed) ||
                !allowed.Contains(request.Status))
            {
                throw new ConflictException(
                    $"Cannot transition alert '{id}' from '{alert.Status}' to '{request.Status}'.");
            }

            alert.Status = request.Status;

            if (request.Status == AlertStatus.Acknowledged)
                alert.AcknowledgedAt ??= now;

            if (request.Status is AlertStatus.Resolved or AlertStatus.Dismissed)
                alert.ResolvedAt = now;
            else
                alert.ResolvedAt = null;
        }

        var notesUpdated = false;
        if (request.ResolutionNotes is not null)
        {
            var trimmedNotes = request.ResolutionNotes.Trim();
            if (trimmedNotes.Length > 2000)
                throw new RequestValidationException("ResolutionNotes cannot exceed 2000 characters.");

            var nextNotes = string.IsNullOrWhiteSpace(trimmedNotes) ? null : trimmedNotes;
            notesUpdated = !string.Equals(alert.ResolutionNotes, nextNotes, StringComparison.Ordinal);
            alert.ResolutionNotes = nextNotes;
        }

        if (statusChanged)
        {
            dbContext.AlertHistoryEntries.Add(new AlertHistoryEntry
            {
                AlertId = alert.Id,
                Action = "StatusChanged",
                FromStatus = previousStatus,
                ToStatus = alert.Status,
                ActorUsername = actor,
                Details = notesUpdated && alert.ResolutionNotes is not null
                    ? $"Transitioned to {alert.Status} with resolution notes."
                    : $"Transitioned from {previousStatus} to {alert.Status}.",
                CreatedAt = now
            });
        }
        else if (notesUpdated)
        {
            dbContext.AlertHistoryEntries.Add(new AlertHistoryEntry
            {
                AlertId = alert.Id,
                Action = "ResolutionNotesUpdated",
                FromStatus = alert.Status,
                ToStatus = alert.Status,
                ActorUsername = actor,
                Details = "Updated resolution notes.",
                CreatedAt = now
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<AlertInvestigationNoteDto?> AddNoteAsync(
        Guid id,
        AddInvestigationNoteRequest request,
        Guid? authorUserId,
        string authorUsername,
        CancellationToken cancellationToken = default)
    {
        var trimmed = request.Content.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new RequestValidationException("Investigation note content is required.");

        if (trimmed.Length > 2000)
            throw new RequestValidationException("Investigation note cannot exceed 2000 characters.");

        var alertExists = await dbContext.SecurityAlerts
            .AsNoTracking()
            .AnyAsync(a => a.Id == id, cancellationToken);

        if (!alertExists)
            return null;

        var now = DateTimeOffset.UtcNow;
        var actor = string.IsNullOrWhiteSpace(authorUsername) ? "analyst" : authorUsername.Trim();

        var note = new AlertInvestigationNote
        {
            AlertId = id,
            AuthorUserId = authorUserId,
            AuthorUsername = actor,
            Content = trimmed,
            CreatedAt = now
        };

        dbContext.AlertInvestigationNotes.Add(note);
        dbContext.AlertHistoryEntries.Add(new AlertHistoryEntry
        {
            AlertId = id,
            Action = "NoteAdded",
            ActorUsername = actor,
            Details = trimmed.Length <= 140 ? trimmed : $"{trimmed[..137]}...",
            CreatedAt = now
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AlertInvestigationNoteDto(
            note.Id,
            note.AlertId,
            note.AuthorUserId,
            note.AuthorUsername,
            note.Content,
            note.CreatedAt);
    }

    private static string BuildRecommendedAction(DetectionRuleDto rule)
    {
        if (rule.EventTypePattern.Contains("login", StringComparison.OrdinalIgnoreCase))
            return "Verify source IP reputation, confirm whether authentication attempts were legitimate, and enforce credential reset or IP block if unauthorized.";
        if (rule.EventTypePattern.Contains("lock", StringComparison.OrdinalIgnoreCase))
            return "Contact the affected user to verify recent login activity, inspect source hosts for credential spraying, and unlock only after identity verification.";
        if (rule.EventTypePattern.Contains("privileg", StringComparison.OrdinalIgnoreCase) ||
            rule.EventTypePattern.Contains("admin", StringComparison.OrdinalIgnoreCase))
            return "Validate the privilege elevation against an approved change ticket, audit recent actions by both actor and target accounts, and revert unauthorized role assignments.";
        if (rule.EventTypePattern.Contains("service", StringComparison.OrdinalIgnoreCase))
            return "Inspect the affected host's Service Control Manager and crash logs to confirm whether the service stop was planned maintenance or tampering.";
        return "Review the correlated event timeline and payload evidence, document findings in investigation notes, and transition the alert status accordingly.";
    }
}
