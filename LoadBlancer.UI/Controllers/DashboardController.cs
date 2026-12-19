using LoadBlancer.UI.Models;
using LoadBlancer.UI.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoadBlancer.UI.Controllers;

[ApiController]
[Route("dashboard")]
public class DashboardController : ControllerBase
{
    private readonly LoadBalancerDashboardService _dashboardService;

    public DashboardController(LoadBalancerDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("status")]
    public async Task<ActionResult<DashboardStatusResponse>> GetStatus(
        CancellationToken cancellationToken)
    {
        DashboardStatusResponse response = await _dashboardService.GetDashboardStatusAsync(cancellationToken);
        return Ok(response);
    }

    [HttpPost("traffic")]
    public async Task<ActionResult<SendTrafficResponse>> SendTraffic(
        [FromBody] SendTrafficRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            SendTrafficResponse response = await _dashboardService.SendTrafficAsync(request, cancellationToken);
            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }

    [HttpPost("servers/{serverId:int}/{stateAction}")]
    public async Task<ActionResult<ServerActionResponse>> ChangeServerState(
        int serverId,
        string stateAction,
        CancellationToken cancellationToken)
    {
        try
        {
            ServerActionResponse response = await _dashboardService.ChangeServerStateAsync(
                serverId,
                stateAction,
                cancellationToken);

            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (HttpRequestException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
        }
    }

    [HttpPost("servers/{serverId:int}/slow")]
    public async Task<ActionResult<ServerActionResponse>> SetServerDelay(
        int serverId,
        [FromBody] SetServerDelayRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            ServerActionResponse response = await _dashboardService.SetServerDelayAsync(
                serverId,
                request,
                cancellationToken);

            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (HttpRequestException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
        }
    }
}
