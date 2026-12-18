using LoadBalancer.WebAPI.Models;
using LoadBalancer.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBalancer.WebAPI.Controllers;

[ApiController]
[Route("lab")]
public class SimulationController : ControllerBase
{
    private readonly ServerStateService _serverState;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SimulationController> _logger;

    public SimulationController(ServerStateService serverState, IConfiguration configuration, ILogger<SimulationController> logger)
    {
        _serverState = serverState;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("unhealthy")]
    public ActionResult<SimulationStatusResponse> SetUnhealthy()
    {
        _serverState.SetHealth(false);
        _logger.LogWarning("{ServerName} readiness changed to unhealthy", GetServerName());
        return Ok(CreateStatus());
    }

    [HttpPost("healthy")]
    public ActionResult<SimulationStatusResponse> SetHealthy()
    {
        _serverState.SetHealth(true);
        _logger.LogInformation("{ServerName} readiness restored", GetServerName());
        return Ok(CreateStatus());
    }

    [HttpPost("slow")]
    public ActionResult<SimulationStatusResponse> SetSlow([FromBody] SlowSimulationRequest request)
    {
        _serverState.SetDelay(request.DelayMs);
        _logger.LogWarning("{ServerName} simulated delay set to {DelayMs} ms", GetServerName(), request.DelayMs);
        return Ok(CreateStatus());
    }

    [HttpPost("normal")]
    public ActionResult<SimulationStatusResponse> SetNormal()
    {
        _serverState.SetDelay(0);
        _logger.LogInformation("{ServerName} processing restored to normal", GetServerName());
        return Ok(CreateStatus());
    }

    [HttpGet("status")]
    public ActionResult<SimulationStatusResponse> Status()
    {
        return Ok(CreateStatus());
    }

    private SimulationStatusResponse CreateStatus()
    {
        (bool isHealthy, int delayMs) = _serverState.GetSnapshot();
        return new SimulationStatusResponse
        {
            ServerName = GetServerName(),
            IsHealthy = isHealthy,
            IsSlow = delayMs > 0,
            DelayMs = delayMs
        };
    }

    private string GetServerName()
    {
        return _configuration["ServerName"] ?? "Server-Unknown";
    }
}
