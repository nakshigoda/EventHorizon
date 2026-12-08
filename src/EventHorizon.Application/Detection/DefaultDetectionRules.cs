using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Detection;

public static class DefaultDetectionRules
{
    public static IReadOnlyList<DetectionRule> CreateDefaults(DateTimeOffset? timestamp = null)
    {
        var now = timestamp ?? DateTimeOffset.UtcNow;

        return
        [
            new DetectionRule
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                Name = "Repeated Failed Login Attempts",
                Description = "Triggers a High severity alert when 5 or more failed login attempts occur for the same username within 5 minutes.",
                ConditionType = RuleConditionType.Threshold,
                EventTypePattern = "*login*fail*",
                GroupByField = "Actor",
                ThresholdCount = 5,
                WindowSeconds = 300,
                ResultingSeverity = AlertSeverity.High,
                CooldownSeconds = 300,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new DetectionRule
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                Name = "Account Lockout Detected",
                Description = "Triggers a High severity alert when an account lockout event is observed.",
                ConditionType = RuleConditionType.SeverityMatch,
                EventTypePattern = "*account*lock*",
                MinimumSeverity = EventSeverity.Info,
                ThresholdCount = 1,
                WindowSeconds = 300,
                ResultingSeverity = AlertSeverity.High,
                CooldownSeconds = 300,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new DetectionRule
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
                Name = "Privileged Access Change",
                Description = "Triggers a High severity alert when privileged access, admin membership, or role elevation changes are detected.",
                ConditionType = RuleConditionType.SeverityMatch,
                EventTypePattern = "*privileg*|*privilege*|*admin*change*|*role*elevat*",
                MinimumSeverity = EventSeverity.Info,
                ThresholdCount = 1,
                WindowSeconds = 300,
                ResultingSeverity = AlertSeverity.High,
                CooldownSeconds = 300,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new DetectionRule
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111104"),
                Name = "Windows Service Stopped",
                Description = "Triggers a Medium severity alert when a Windows or system service stops unexpectedly.",
                ConditionType = RuleConditionType.SeverityMatch,
                EventTypePattern = "*service*stop*",
                MinimumSeverity = EventSeverity.Info,
                ThresholdCount = 1,
                WindowSeconds = 300,
                ResultingSeverity = AlertSeverity.Medium,
                CooldownSeconds = 300,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        ];
    }
}
