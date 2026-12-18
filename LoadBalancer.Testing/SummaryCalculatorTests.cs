using LoadBalancer.ConsoleClient.Models;
using LoadBalancer.ConsoleClient.Services;

namespace LoadBalancer.Testing;

public class SummaryCalculatorTests
{
    [Fact]
    public void Calculate_ProducesDistributionStatusAndLatencyStatistics()
    {
        RequestResult[] results =
        {
            new RequestResult { ServerName = "Server-1", StatusCode = 200, IsSuccess = true, LatencyMs = 10 },
            new RequestResult { ServerName = "Server-2", StatusCode = 200, IsSuccess = true, LatencyMs = 20 },
            new RequestResult { StatusCode = 503, IsSuccess = false, LatencyMs = 30 },
            new RequestResult { IsSuccess = false, LatencyMs = 40 }
        };

        TestSummary summary = SummaryCalculator.Calculate(results, TimeSpan.FromSeconds(2));

        Assert.Equal(4, summary.TotalRequests);
        Assert.Equal(2, summary.SuccessfulRequests);
        Assert.Equal(2, summary.FailedRequests);
        Assert.Equal(1, summary.NoResponseFailures);
        Assert.Equal(25, summary.AverageLatencyMs);
        Assert.Equal(40, summary.P95LatencyMs);
        Assert.Equal(2, summary.Distribution["Unknown"]);
        Assert.Equal(1, summary.StatusCodes[503]);
        Assert.Equal(2, summary.RequestsPerSecond);
    }

    [Fact]
    public void Calculate_HandlesEmptyResults()
    {
        TestSummary summary = SummaryCalculator.Calculate(Array.Empty<RequestResult>(), TimeSpan.Zero);
        Assert.Equal(0, summary.TotalRequests);
        Assert.Equal(0, summary.AverageLatencyMs);
        Assert.Equal(0, summary.RequestsPerSecond);
    }
}
