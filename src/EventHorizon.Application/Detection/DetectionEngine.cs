using System.Text.RegularExpressions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Detection;

public sealed class DetectionEngine : IDetectionEngine
{
    public async Task<IReadOnlyList<RuleMatchResult>> EvaluateAsync(
        EventRecord currentEvent,
        IReadOnlyList<DetectionRule> rules,
        IDetectionContextProvider contextProvider,
        CancellationToken cancellationToken = default)
    {
        var matches = new List<RuleMatchResult>();

        foreach (var rule in rules)
        {
            if (!rule.IsEnabled)
                continue;

            if (!MatchesEventHeader(currentEvent, rule))
                continue;

            var match = rule.ConditionType switch
            {
                RuleConditionType.Threshold => await EvaluateThresholdAsync(
                    currentEvent, rule, contextProvider, cancellationToken),
                RuleConditionType.SeverityMatch => EvaluateSeverityMatch(currentEvent, rule),
                RuleConditionType.FieldPattern => EvaluateFieldPattern(currentEvent, rule),
                _ => null
            };

            if (match is not null)
                matches.Add(match);
        }

        return matches;
    }

    private static async Task<RuleMatchResult?> EvaluateThresholdAsync(
        EventRecord currentEvent,
        DetectionRule rule,
        IDetectionContextProvider contextProvider,
        CancellationToken cancellationToken)
    {
        var groupValue = ExtractField(currentEvent, rule.GroupByField);
        if (string.IsNullOrWhiteSpace(groupValue))
            return null;

        var windowStart = currentEvent.OccurredAt.AddSeconds(-Math.Max(1, rule.WindowSeconds));
        var windowEnd = currentEvent.OccurredAt;

        var candidates = await contextProvider.GetWindowEventsAsync(
            currentEvent, rule, windowStart, windowEnd, cancellationToken);

        var matchedEvents = candidates
            .Append(currentEvent)
            .DistinctBy(e => e.Id)
            .Where(e =>
                e.OccurredAt >= windowStart &&
                e.OccurredAt <= windowEnd &&
                MatchesEventHeader(e, rule) &&
                string.Equals(ExtractField(e, rule.GroupByField), groupValue, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.ReceivedAt)
            .ToList();

        if (matchedEvents.Count < rule.ThresholdCount)
            return null;

        var normalizedField = rule.GroupByField!.Trim().ToLowerInvariant();
        var fingerprint = $"{rule.Id:N}:{normalizedField}:{groupValue.Trim().ToLowerInvariant()}";

        return new RuleMatchResult(
            RuleId: rule.Id,
            Title: $"{rule.Name} ({groupValue})",
            Description: $"{matchedEvents.Count} matching '{currentEvent.EventType}' events observed for {rule.GroupByField} '{groupValue}' within {rule.WindowSeconds}s (threshold: {rule.ThresholdCount}).",
            Severity: rule.ResultingSeverity,
            Fingerprint: fingerprint,
            CooldownSeconds: rule.CooldownSeconds,
            OccurredAt: currentEvent.OccurredAt,
            CorrelatedEventIds: matchedEvents.Select(e => e.Id).ToList());
    }

    private static RuleMatchResult? EvaluateSeverityMatch(EventRecord currentEvent, DetectionRule rule)
    {
        var minSeverity = rule.MinimumSeverity ?? EventSeverity.Info;
        if (currentEvent.Severity < minSeverity)
            return null;

        var subject = (currentEvent.Actor ?? currentEvent.Target ?? currentEvent.Source).Trim();
        var fingerprint = $"{rule.Id:N}:{subject.ToLowerInvariant()}:{currentEvent.EventType.Trim().ToLowerInvariant()}";

        return new RuleMatchResult(
            RuleId: rule.Id,
            Title: $"{rule.Name}: {subject}",
            Description: $"Event '{currentEvent.EventType}' from '{currentEvent.Source}' (severity: {currentEvent.Severity}) matched '{rule.Name}'. Actor: {currentEvent.Actor ?? "n/a"}, Target: {currentEvent.Target ?? "n/a"}, IP: {currentEvent.IpAddress ?? "n/a"}.",
            Severity: rule.ResultingSeverity,
            Fingerprint: fingerprint,
            CooldownSeconds: rule.CooldownSeconds,
            OccurredAt: currentEvent.OccurredAt,
            CorrelatedEventIds: [currentEvent.Id]);
    }

    private static RuleMatchResult? EvaluateFieldPattern(EventRecord currentEvent, DetectionRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.MatchField) || string.IsNullOrWhiteSpace(rule.MatchPattern))
            return null;

        var fieldValue = ExtractField(currentEvent, rule.MatchField);
        if (string.IsNullOrWhiteSpace(fieldValue))
            return null;

        if (!MatchesPattern(fieldValue, rule.MatchPattern, allowSubstringWithoutWildcards: true))
            return null;

        var subject = (currentEvent.Actor ?? currentEvent.Target ?? currentEvent.Source).Trim();
        var fingerprint = $"{rule.Id:N}:{rule.MatchField.Trim().ToLowerInvariant()}:{subject.ToLowerInvariant()}";

        return new RuleMatchResult(
            RuleId: rule.Id,
            Title: $"{rule.Name}: {subject}",
            Description: $"Field '{rule.MatchField}' on event '{currentEvent.EventType}' matched pattern '{rule.MatchPattern}'.",
            Severity: rule.ResultingSeverity,
            Fingerprint: fingerprint,
            CooldownSeconds: rule.CooldownSeconds,
            OccurredAt: currentEvent.OccurredAt,
            CorrelatedEventIds: [currentEvent.Id]);
    }

    public static bool MatchesEventHeader(EventRecord ev, DetectionRule rule)
    {
        if (!MatchesPattern(ev.EventType, rule.EventTypePattern, allowSubstringWithoutWildcards: false))
            return false;

        if (!string.IsNullOrWhiteSpace(rule.SourcePattern) &&
            !MatchesPattern(ev.Source, rule.SourcePattern, allowSubstringWithoutWildcards: false))
        {
            return false;
        }

        if (rule.ConditionType != RuleConditionType.SeverityMatch &&
            rule.MinimumSeverity.HasValue &&
            ev.Severity < rule.MinimumSeverity.Value)
        {
            return false;
        }

        return true;
    }

    public static string? ExtractField(EventRecord ev, string? fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
            return null;

        return fieldName.Trim().ToLowerInvariant() switch
        {
            "actor" => ev.Actor,
            "ipaddress" => ev.IpAddress,
            "source" => ev.Source,
            "target" => ev.Target,
            "correlationid" => ev.CorrelationId,
            "payloadjson" => ev.PayloadJson,
            _ => null
        };
    }

    public static bool MatchesPattern(string value, string patternExpression, bool allowSubstringWithoutWildcards)
    {
        var alternatives = patternExpression.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var pattern in alternatives)
        {
            if (pattern == "*")
                return true;

            if (pattern.Contains('*'))
            {
                var regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
                if (Regex.IsMatch(value, regexPattern, RegexOptions.IgnoreCase | RegexOptions.Singleline))
                    return true;
            }
            else if (allowSubstringWithoutWildcards)
            {
                if (value.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            else
            {
                if (string.Equals(value, pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }
}
