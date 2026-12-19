namespace LoadBalancer.WebAPI2.Models;

public class SimulationStatusResponse
{
    public string ServerName { get; set; } = string.Empty;
    public bool IsHealthy { get; set; }
    public bool IsSlow { get; set; }
    public int DelayMs { get; set; }
}
