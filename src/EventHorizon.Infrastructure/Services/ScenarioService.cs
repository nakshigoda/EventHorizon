using System.Text.Json;
using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Contracts.Scenarios;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class ScenarioService(
    IEventService eventService,
    EventHorizonDbContext dbContext) : IScenarioService
{
    private static readonly IReadOnlyList<ScenarioDefinitionDto> Catalog =
    [
        new(
            Key: "brute-force-login",
            Name: "Brute-Force Login Attempt",
            Category: "Credential Access",
            Description: "Dispatches 6 failed SSH/gateway authentication events for the same user within 90 seconds to trigger the threshold detection rule.",
            ExpectedRuleName: "Repeated Failed Login Attempts",
            ExpectedSeverity: AlertSeverity.High,
            EventCount: 6,
            DefaultActor: "j.miller",
            DefaultTarget: "corp-vpn-gateway"),
        new(
            Key: "privilege-escalation",
            Name: "Privilege Escalation",
            Category: "Privilege Escalation",
            Description: "Emits an identity directory change elevating a standard account to GlobalAdministrator with previousRole/newRole audit metadata.",
            ExpectedRuleName: "Privileged Access Change",
            ExpectedSeverity: AlertSeverity.High,
            EventCount: 1,
            DefaultActor: "ops.helpdesk",
            DefaultTarget: "m.chen"),
        new(
            Key: "account-lockout",
            Name: "Account Lockout",
            Category: "Credential Access",
            Description: "Submits 3 consecutive failed logins followed by an Active Directory account lockout event for the targeted identity.",
            ExpectedRuleName: "Account Lockout Detected",
            ExpectedSeverity: AlertSeverity.High,
            EventCount: 4,
            DefaultActor: "r.patel",
            DefaultTarget: "corp-dc01"),
        new(
            Key: "windows-service-stopped",
            Name: "Windows Service Stopped",
            Category: "Impact / Availability",
            Description: "Generates a Windows Service Control Manager stop event for a monitored host service with host and exit-code context.",
            ExpectedRuleName: "Windows Service Stopped",
            ExpectedSeverity: AlertSeverity.Medium,
            EventCount: 1,
            DefaultActor: "NT AUTHORITY\\SYSTEM",
            DefaultTarget: "MSSQLSERVER")
    ];

    public IReadOnlyList<ScenarioDefinitionDto> GetScenarios() => Catalog;

    public async Task<ScenarioRunResponse?> RunScenarioAsync(
        string key,
        RunScenarioRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var definition = Catalog.FirstOrDefault(
            s => string.Equals(s.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

        if (definition is null)
            return null;

        var now = DateTimeOffset.UtcNow;
        var correlationId = $"sim-{definition.Key}-{Guid.NewGuid():N}"[..28];
        var actor = string.IsNullOrWhiteSpace(request?.Actor) ? definition.DefaultActor : request.Actor.Trim();
        var target = string.IsNullOrWhiteSpace(request?.Target) ? definition.DefaultTarget : request.Target.Trim();
        var ipAddress = string.IsNullOrWhiteSpace(request?.IpAddress) ? "198.51.100.42" : request.IpAddress.Trim();

        var requests = BuildScenarioEvents(definition.Key, correlationId, actor, target, ipAddress, now);
        var eventIds = new List<Guid>(requests.Count);

        foreach (var ingestRequest in requests)
        {
            var response = await eventService.IngestAsync(ingestRequest, cancellationToken);
            eventIds.Add(response.Id);
        }

        return new ScenarioRunResponse(
            ScenarioKey: definition.Key,
            ScenarioName: definition.Name,
            CorrelationId: correlationId,
            GeneratedEventCount: eventIds.Count,
            EventIds: eventIds,
            SubmittedAt: now);
    }

    public async Task<ScenarioRunStatusDto?> GetRunStatusAsync(
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(correlationId))
            return null;

        var trimmed = correlationId.Trim();
        var events = await dbContext.Events
            .AsNoTracking()
            .Where(e => e.CorrelationId == trimmed)
            .OrderBy(e => e.OccurredAt)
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

        if (events.Count == 0)
            return null;

        var eventIds = events.Select(e => e.Id).ToList();

        var alerts = await dbContext.SecurityAlerts
            .AsNoTracking()
            .Where(a => a.AlertLinks.Any(l => eventIds.Contains(l.EventId)))
            .OrderByDescending(a => a.CreatedAt)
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

        var pending = events.Count(e => e.ProcessingStatus == ProcessingStatus.Pending);
        var processing = events.Count(e => e.ProcessingStatus == ProcessingStatus.Processing);
        var processed = events.Count(e => e.ProcessingStatus == ProcessingStatus.Processed);
        var failed = events.Count(e => e.ProcessingStatus == ProcessingStatus.Failed);
        var deadLettered = events.Count(e => e.ProcessingStatus == ProcessingStatus.DeadLettered);

        return new ScenarioRunStatusDto(
            CorrelationId: trimmed,
            TotalEvents: events.Count,
            PendingEvents: pending,
            ProcessingEvents: processing,
            ProcessedEvents: processed,
            FailedEvents: failed,
            DeadLetteredEvents: deadLettered,
            IsCompleted: pending == 0 && processing == 0 && failed == 0,
            Events: events,
            Alerts: alerts);
    }

    private static IReadOnlyList<IngestEventRequest> BuildScenarioEvents(
        string key,
        string correlationId,
        string actor,
        string target,
        string ipAddress,
        DateTimeOffset now)
    {
        return key switch
        {
            "brute-force-login" => Enumerable.Range(0, 6)
                .Select(i => new IngestEventRequest(
                    EventType: "auth.login.failed",
                    Source: "identity-gateway",
                    Severity: i >= 4 ? EventSeverity.Medium : EventSeverity.Low,
                    Actor: actor,
                    Target: target,
                    IpAddress: ipAddress,
                    CorrelationId: correlationId,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        attemptSequence = i + 1,
                        authMethod = "password",
                        reason = "invalid_credentials",
                        userAgent = "OpenSSH_9.6"
                    }),
                    OccurredAt: now.AddSeconds(-90 + i * 15)))
                .ToList(),

            "privilege-escalation" =>
            [
                new IngestEventRequest(
                    EventType: "iam.privileged_access.changed",
                    Source: "iam-directory",
                    Severity: EventSeverity.High,
                    Actor: actor,
                    Target: target,
                    IpAddress: ipAddress,
                    CorrelationId: correlationId,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        actor,
                        target,
                        previousRole = "StandardUser",
                        newRole = "GlobalAdministrator",
                        justification = "Unplanned directory elevation",
                        timestamp = now
                    }),
                    OccurredAt: now)
            ],

            "account-lockout" =>
            [
                .. Enumerable.Range(0, 3).Select(i => new IngestEventRequest(
                    EventType: "auth.login.failed",
                    Source: "active-directory",
                    Severity: EventSeverity.Low,
                    Actor: actor,
                    Target: target,
                    IpAddress: ipAddress,
                    CorrelationId: correlationId,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        attempt = i + 1,
                        logonType = "KerberosPreAuth",
                        status = "0xC000006A"
                    }),
                    OccurredAt: now.AddSeconds(-45 + i * 10))),
                new IngestEventRequest(
                    EventType: "auth.account.locked",
                    Source: "active-directory",
                    Severity: EventSeverity.High,
                    Actor: actor,
                    Target: target,
                    IpAddress: ipAddress,
                    CorrelationId: correlationId,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        eventId = 4740,
                        callerComputer = "WS-FIN-114",
                        lockoutDurationMinutes = 30
                    }),
                    OccurredAt: now)
            ],

            "windows-service-stopped" =>
            [
                new IngestEventRequest(
                    EventType: "windows.service.stopped",
                    Source: "win-app-04",
                    Severity: EventSeverity.Medium,
                    Actor: actor,
                    Target: target,
                    IpAddress: "10.14.2.40",
                    CorrelationId: correlationId,
                    PayloadJson: JsonSerializer.Serialize(new
                    {
                        serviceName = target,
                        host = "win-app-04.corp.local",
                        eventId = 7036,
                        exitCode = 1067,
                        timestamp = now
                    }),
                    OccurredAt: now)
            ],

            _ => []
        };
    }
}
