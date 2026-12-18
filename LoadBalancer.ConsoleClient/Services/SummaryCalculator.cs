using LoadBalancer.ConsoleClient.Models;

namespace LoadBalancer.ConsoleClient.Services;

public static class SummaryCalculator
{
    public static TestSummary Calculate(IReadOnlyCollection<RequestResult> results, TimeSpan duration)
    {
        TestSummary summary = new TestSummary();
        summary.TotalRequests = results.Count;
        summary.SuccessfulRequests = results.Count(result => result.IsSuccess);
        summary.FailedRequests = results.Count - summary.SuccessfulRequests;
        summary.NoResponseFailures = results.Count(result => !result.StatusCode.HasValue);
        summary.SuccessRate = results.Count == 0 ? 0 : summary.SuccessfulRequests * 100.0 / results.Count;
        summary.DurationSeconds = duration.TotalSeconds;
        summary.RequestsPerSecond = duration.TotalSeconds <= 0 ? 0 : results.Count / duration.TotalSeconds;

        long[] latencies = results.Select(result => result.LatencyMs).OrderBy(value => value).ToArray();
        if (latencies.Length > 0)
        {
            summary.AverageLatencyMs = latencies.Average();
            summary.MinimumLatencyMs = latencies[0];
            summary.MaximumLatencyMs = latencies[^1];
            int p95Index = (int)Math.Ceiling(latencies.Length * 0.95) - 1;
            summary.P95LatencyMs = latencies[Math.Max(0, p95Index)];
        }

        summary.Distribution = results
            .GroupBy(result => result.ServerName ?? "Unknown")
            .ToDictionary(group => group.Key, group => group.Count());
        summary.StatusCodes = results
            .Where(result => result.StatusCode.HasValue)
            .GroupBy(result => result.StatusCode!.Value)
            .ToDictionary(group => group.Key, group => group.Count());
        return summary;
    }
}
