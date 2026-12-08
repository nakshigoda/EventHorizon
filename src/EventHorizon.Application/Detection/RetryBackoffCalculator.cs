namespace EventHorizon.Application.Detection;

public static class RetryBackoffCalculator
{
    private const int MaxBackoffSeconds = 3600;

    public static DateTimeOffset ComputeNextRetryAt(DateTimeOffset now, int retryCount, int baseSeconds)
    {
        var exponent = Math.Clamp(retryCount - 1, 0, 12);
        var delaySeconds = Math.Min(MaxBackoffSeconds, baseSeconds * Math.Pow(2, exponent));
        return now.AddSeconds(delaySeconds);
    }
}
