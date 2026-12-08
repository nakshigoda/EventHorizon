using EventHorizon.Application.Detection;

namespace EventHorizon.UnitTests;

public sealed class RetryBackoffCalculatorTests
{
    [Fact]
    public void ComputeNextRetryAt_AppliesExponentialBackoffWithCap()
    {
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(now.AddSeconds(10), RetryBackoffCalculator.ComputeNextRetryAt(now, retryCount: 1, baseSeconds: 10));
        Assert.Equal(now.AddSeconds(20), RetryBackoffCalculator.ComputeNextRetryAt(now, retryCount: 2, baseSeconds: 10));
        Assert.Equal(now.AddSeconds(40), RetryBackoffCalculator.ComputeNextRetryAt(now, retryCount: 3, baseSeconds: 10));
        Assert.Equal(now.AddSeconds(3600), RetryBackoffCalculator.ComputeNextRetryAt(now, retryCount: 10, baseSeconds: 10));
    }
}
