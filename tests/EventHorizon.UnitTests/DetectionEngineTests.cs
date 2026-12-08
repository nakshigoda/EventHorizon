using EventHorizon.Application.Detection;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;

namespace EventHorizon.UnitTests;

public sealed class DetectionEngineTests
{
    private sealed class StubContextProvider(IReadOnlyList<EventRecord> history) : IDetectionContextProvider
    {
        public Task<IReadOnlyList<EventRecord>> GetWindowEventsAsync(
            EventRecord currentEvent,
            DetectionRule rule,
            DateTimeOffset windowStart,
            DateTimeOffset windowEnd,
            CancellationToken cancellationToken = default)
        {
            var filtered = history
                .Where(e => e.OccurredAt >= windowStart && e.OccurredAt <= windowEnd)
                .ToList();
            return Task.FromResult<IReadOnlyList<EventRecord>>(filtered);
        }
    }

    [Fact]
    public async Task RepeatedFailedLogins_FiveAttemptsWithinFiveMinutes_GeneratesHighAlert()
    {
        var now = DateTimeOffset.UtcNow;
        var rules = DefaultDetectionRules.CreateDefaults(now);

        var history = Enumerable.Range(1, 4)
            .Select(i => new EventRecord
            {
                Id = Guid.NewGuid(),
                EventType = "auth.login.failed",
                Source = "identity-service",
                Severity = EventSeverity.Low,
                Actor = "alice",
                OccurredAt = now.AddSeconds(-30 * i),
                ReceivedAt = now.AddSeconds(-30 * i)
            })
            .ToList();

        var fifthAttempt = new EventRecord
        {
            Id = Guid.NewGuid(),
            EventType = "auth.login.failed",
            Source = "identity-service",
            Severity = EventSeverity.Low,
            Actor = "alice",
            OccurredAt = now,
            ReceivedAt = now
        };

        var engine = new DetectionEngine();
        var matches = await engine.EvaluateAsync(fifthAttempt, rules, new StubContextProvider(history));

        var match = Assert.Single(matches);
        Assert.Equal(AlertSeverity.High, match.Severity);
        Assert.Equal(5, match.CorrelatedEventIds.Count);
        Assert.Contains("alice", match.Title);
    }

    [Fact]
    public async Task RepeatedFailedLogins_FourAttemptsOrOutsideWindow_DoesNotTriggerAlert()
    {
        var now = DateTimeOffset.UtcNow;
        var rules = DefaultDetectionRules.CreateDefaults(now);

        var history = new List<EventRecord>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EventType = "auth.login.failed",
                Source = "identity-service",
                Actor = "alice",
                OccurredAt = now.AddMinutes(-10) // Outside 5-minute window
            },
            new()
            {
                Id = Guid.NewGuid(),
                EventType = "auth.login.failed",
                Source = "identity-service",
                Actor = "alice",
                OccurredAt = now.AddMinutes(-2)
            },
            new()
            {
                Id = Guid.NewGuid(),
                EventType = "auth.login.failed",
                Source = "identity-service",
                Actor = "alice",
                OccurredAt = now.AddMinutes(-1)
            },
            new()
            {
                Id = Guid.NewGuid(),
                EventType = "auth.login.failed",
                Source = "identity-service",
                Actor = "bob", // Different username
                OccurredAt = now.AddSeconds(-20)
            }
        };

        var current = new EventRecord
        {
            Id = Guid.NewGuid(),
            EventType = "auth.login.failed",
            Source = "identity-service",
            Actor = "alice",
            OccurredAt = now
        };

        var engine = new DetectionEngine();
        var matches = await engine.EvaluateAsync(current, rules, new StubContextProvider(history));

        Assert.Empty(matches);
    }

    [Theory]
    [InlineData("auth.account.locked", AlertSeverity.High)]
    [InlineData("iam.privileged_access.changed", AlertSeverity.High)]
    [InlineData("windows.service.stopped", AlertSeverity.Medium)]
    public async Task BuiltInSingleEventRules_MatchExpectedSeverity(string eventType, AlertSeverity expectedSeverity)
    {
        var now = DateTimeOffset.UtcNow;
        var rules = DefaultDetectionRules.CreateDefaults(now);

        var ev = new EventRecord
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            Source = "dc-01",
            Severity = EventSeverity.Medium,
            Actor = "svc_admin",
            Target = "Spooler",
            OccurredAt = now
        };

        var engine = new DetectionEngine();
        var matches = await engine.EvaluateAsync(ev, rules, new StubContextProvider([]));

        var match = Assert.Single(matches);
        Assert.Equal(expectedSeverity, match.Severity);
        Assert.Contains(ev.Id, match.CorrelatedEventIds);
    }

    [Fact]
    public async Task FieldPatternRule_MatchesPayloadJsonSubstring()
    {
        var now = DateTimeOffset.UtcNow;
        var customRule = new DetectionRule
        {
            Id = Guid.NewGuid(),
            Name = "Suspicious Admin Group Payload",
            Description = "Detects Domain Admins mention in payload",
            ConditionType = RuleConditionType.FieldPattern,
            EventTypePattern = "ad.group.*",
            MatchField = "PayloadJson",
            MatchPattern = "Domain Admins",
            ResultingSeverity = AlertSeverity.Critical,
            CooldownSeconds = 300,
            IsEnabled = true
        };

        var ev = new EventRecord
        {
            Id = Guid.NewGuid(),
            EventType = "ad.group.member_added",
            Source = "ad-audit",
            Actor = "ops_user",
            PayloadJson = "{\"group\":\"Domain Admins\",\"member\":\"temp_acct\"}",
            OccurredAt = now
        };

        var engine = new DetectionEngine();
        var matches = await engine.EvaluateAsync(ev, [customRule], new StubContextProvider([]));

        var match = Assert.Single(matches);
        Assert.Equal(AlertSeverity.Critical, match.Severity);
    }
}
