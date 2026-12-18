namespace LoadBalancer.WebAPI.Models;

public class HealthResponse
{
    public string ServerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}
