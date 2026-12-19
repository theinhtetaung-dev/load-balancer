namespace LoadBalancer.WebAPI1.Models;

public class ServerResponse
{
    public string ServerName { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
}
