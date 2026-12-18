using System.ComponentModel.DataAnnotations;

namespace LoadBalancer.WebAPI.Models;

public class SlowSimulationRequest
{
    [Range(1, 30000)]
    public int DelayMs { get; set; }
}
