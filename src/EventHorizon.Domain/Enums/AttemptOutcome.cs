namespace EventHorizon.Domain.Enums;

public enum AttemptOutcome
{
    Succeeded = 0,
    Failed = 1,
    RetryScheduled = 2
}
