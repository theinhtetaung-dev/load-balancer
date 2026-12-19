using LoadBalancer.WebAPI2.Models;
using LoadBalancer.WebAPI2.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBalancer.WebAPI2.Controllers;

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
        return CreateReadinessResult();
    }

    [HttpGet("ready")]
    public ActionResult<HealthResponse> Ready()
    {
        return CreateReadinessResult();
    }

    [HttpGet("live")]
    public ActionResult<HealthResponse> Live()
    {
        return Ok(CreateResponse("Alive"));
    }

    private ActionResult<HealthResponse> CreateReadinessResult()
    {
        if (_serverState.IsHealthy)
        {
            return Ok(CreateResponse("Healthy"));
        }

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            CreateResponse("Unhealthy"));
    }

    private HealthResponse CreateResponse(string status)
    {
        return new HealthResponse
        {
            ServerName = _configuration["ServerName"] ?? "WebAPI-Unknown",
            Status = status
        };
    }
}
