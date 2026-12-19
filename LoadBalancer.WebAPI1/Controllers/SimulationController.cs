using LoadBalancer.WebAPI1.Models;
using LoadBalancer.WebAPI1.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBalancer.WebAPI1.Controllers;

[ApiController]
[Route("lab")]
public class SimulationController : ControllerBase
{
    private readonly ServerStateService _serverState;
    private readonly IConfiguration _configuration;

    public SimulationController(ServerStateService serverState, IConfiguration configuration)
    {
        _serverState = serverState;
        _configuration = configuration;
    }

    [HttpPost("unhealthy")]
    public ActionResult<SimulationStatusResponse> SetUnhealthy()
    {
        _serverState.SetHealth(false);
        return Ok(CreateStatusResponse());
    }

    [HttpPost("healthy")]
    public ActionResult<SimulationStatusResponse> SetHealthy()
    {
        _serverState.SetHealth(true);
        return Ok(CreateStatusResponse());
    }

    [HttpPost("slow")]
    public ActionResult<SimulationStatusResponse> SetSlow([FromBody] SlowSimulationRequest request)
    {
        _serverState.SetDelay(request.DelayMs);
        return Ok(CreateStatusResponse());
    }

    [HttpPost("normal")]
    public ActionResult<SimulationStatusResponse> SetNormal()
    {
        _serverState.SetDelay(0);
        return Ok(CreateStatusResponse());
    }

    [HttpGet("status")]
    public ActionResult<SimulationStatusResponse> Status()
    {
        return Ok(CreateStatusResponse());
    }

    private SimulationStatusResponse CreateStatusResponse()
    {
        (bool isHealthy, int delayMs) = _serverState.GetCurrentState();

        return new SimulationStatusResponse
        {
            ServerName = _configuration["ServerName"] ?? "WebAPI-Unknown",
            IsHealthy = isHealthy,
            IsSlow = delayMs > 0,
            DelayMs = delayMs
        };
    }
}
