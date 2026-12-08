namespace EventHorizon.Domain.Enums;

public enum ProcessingStatus
{
    Pending = 0,
    Processing = 1,
    Processed = 2,
    Failed = 3,
    DeadLettered = 4
}
