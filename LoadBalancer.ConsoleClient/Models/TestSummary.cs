namespace LoadBalancer.ConsoleClient.Models;

public class TestSummary
{
    public int TotalRequests { get; set; }
    public int SuccessfulRequests { get; set; }
    public int FailedRequests { get; set; }
    public int NoResponseFailures { get; set; }
    public double SuccessRate { get; set; }
    public double AverageLatencyMs { get; set; }
    public long MinimumLatencyMs { get; set; }
    public long MaximumLatencyMs { get; set; }
    public long P95LatencyMs { get; set; }
    public double DurationSeconds { get; set; }
    public double RequestsPerSecond { get; set; }
    public Dictionary<string, int> Distribution { get; set; } = new Dictionary<string, int>();
    public Dictionary<int, int> StatusCodes { get; set; } = new Dictionary<int, int>();
}
