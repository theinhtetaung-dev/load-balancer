using LoadBalancer.WebAPI.Models;
using LoadBalancer.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBalancer.WebAPI.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly ServerStateService _serverState;
    private readonly IConfiguration _configuration;

    public HealthController(ServerStateService serverState, IConfiguration configuration)
    {
        _serverState = serverState;
        _configuration = configuration;
    }

    [HttpGet]
    public ActionResult<HealthResponse> Health()
    {
        return ReadinessResult();
    }

    [HttpGet("live")]
    public ActionResult<HealthResponse> Live()
    {
        return Ok(CreateResponse("Alive"));
    }

    [HttpGet("ready")]
    public ActionResult<HealthResponse> Ready()
    {
        return ReadinessResult();
    }

    private ActionResult<HealthResponse> ReadinessResult()
    {
        HealthResponse response = CreateResponse(_serverState.IsHealthy ? "Healthy" : "Unhealthy");
        if (_serverState.IsHealthy)
        {
            return Ok(response);
        }

        return StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }

    private HealthResponse CreateResponse(string status)
    {
        return new HealthResponse
        {
            ServerName = _configuration["ServerName"] ?? "Server-Unknown",
            Status = status
        };
    }
}
