using LoadBalancer.WebAPI.Models;
using LoadBalancer.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBalancer.WebAPI.Controllers;

[ApiController]
[Route("api")]
public class ServerController : ControllerBase
{
    private const int MaximumDelayMs = 30000;
    private readonly ServerStateService _serverState;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ServerController> _logger;

    public ServerController(ServerStateService serverState, IConfiguration configuration, ILogger<ServerController> logger)
    {
        _serverState = serverState;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("whoami")]
    public async Task<ActionResult<ServerResponse>> WhoAmI(CancellationToken cancellationToken)
    {
        return await ProcessRequest("Request processed successfully", cancellationToken);
    }

    [HttpGet("process")]
    public async Task<ActionResult<ServerResponse>> Process(CancellationToken cancellationToken)
    {
        return await ProcessRequest("Business processing completed", cancellationToken);
    }

    [HttpGet("slow")]
    public async Task<ActionResult<ServerResponse>> Slow([FromQuery] int delayMs = 5000, CancellationToken cancellationToken = default)
    {
        if (delayMs < 0 || delayMs > MaximumDelayMs)
        {
            ModelState.AddModelError(nameof(delayMs), $"Delay must be between 0 and {MaximumDelayMs} milliseconds.");
            return ValidationProblem(ModelState);
        }

        if (!_serverState.IsHealthy)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, CreateResponse("Server is not ready"));
        }

        await Task.Delay(delayMs, cancellationToken);
        return Ok(CreateResponse($"Slow request completed after {delayMs} ms"));
    }

    [HttpGet("error")]
    public ActionResult<ServerResponse> Error()
    {
        _logger.LogWarning("{ServerName} intentionally returned an application error", GetServerName());
        return StatusCode(StatusCodes.Status500InternalServerError, CreateResponse("Intentional application-level error"));
    }

    private async Task<ActionResult<ServerResponse>> ProcessRequest(string message, CancellationToken cancellationToken)
    {
        (bool isHealthy, int delayMs) = _serverState.GetSnapshot();
        if (!isHealthy)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, CreateResponse("Server is not ready"));
        }

        if (delayMs > 0)
        {
            await Task.Delay(delayMs, cancellationToken);
        }

        _logger.LogInformation("{ServerName} processed {Path}", GetServerName(), Request.Path);
        return Ok(CreateResponse(message));
    }

    private ServerResponse CreateResponse(string message)
    {
        return new ServerResponse
        {
            ServerName = GetServerName(),
            Port = Request.Host.Port ?? HttpContext.Connection.LocalPort,
            Message = message,
            Timestamp = DateTimeOffset.UtcNow
        };
    }

    private string GetServerName()
    {
        return _configuration["ServerName"] ?? "Server-Unknown";
    }
}
