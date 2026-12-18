namespace LoadBalancer.ConsoleClient.Models;

public class RequestResult
{
    public int RequestId { get; set; }
    public string? ServerName { get; set; }
    public int? StatusCode { get; set; }
    public long LatencyMs { get; set; }
    public bool IsSuccess { get; set; }
    public string? Error { get; set; }
}
