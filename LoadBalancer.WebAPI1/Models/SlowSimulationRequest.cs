using System.ComponentModel.DataAnnotations;

namespace LoadBalancer.WebAPI1.Models;

public class SlowSimulationRequest
{
    [Range(1, 30000)]
    public int DelayMs { get; set; }
}
