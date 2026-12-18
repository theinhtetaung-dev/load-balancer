using Microsoft.AspNetCore.Mvc;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace LoadBalancer.ReverseProxy.Controllers;

[ApiController]
[Route("api/{**path}")]
public class ProxyController : ControllerBase
{
    private const string ClusterId = "backend-cluster";
    private readonly IHttpForwarder _forwarder;
    private readonly IProxyStateLookup _proxyState;
    private readonly IEnumerable<ILoadBalancingPolicy> _loadBalancingPolicies;
    private readonly ILogger<ProxyController> _logger;

    public ProxyController(
        IHttpForwarder forwarder,
        IProxyStateLookup proxyState,
        IEnumerable<ILoadBalancingPolicy> loadBalancingPolicies,
        ILogger<ProxyController> logger)
    {
        _forwarder = forwarder;
        _proxyState = proxyState;
        _loadBalancingPolicies = loadBalancingPolicies;
        _logger = logger;
    }

    [AcceptVerbs("GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS")]
    public async Task ForwardRequest(CancellationToken cancellationToken)
    {
        if (!_proxyState.TryGetCluster(ClusterId, out ClusterState? cluster))
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        IReadOnlyList<DestinationState> availableDestinations = cluster.DestinationsState.AvailableDestinations;
        if (availableDestinations.Count == 0)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        string policyName = cluster.Model.Config.LoadBalancingPolicy ?? LoadBalancingPolicies.RoundRobin;
        ILoadBalancingPolicy policy = _loadBalancingPolicies.First(item => item.Name == policyName);
        DestinationState? destination = policy.PickDestination(HttpContext, cluster, availableDestinations);

        if (destination == null)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        string destinationAddress = destination.Model.Config.Address;
        ForwarderRequestConfig requestConfig = new ForwarderRequestConfig
        {
            ActivityTimeout = TimeSpan.FromSeconds(3)
        };

        _logger.LogInformation(
            "Forwarding {Method} {Path} to {Destination}",
            Request.Method,
            Request.Path,
            destinationAddress);

        ForwarderError error = await _forwarder.SendAsync(
            HttpContext,
            destinationAddress,
            cluster.Model.HttpClient,
            requestConfig,
            HttpTransformer.Default,
            cancellationToken);

        if (error != ForwarderError.None && !Response.HasStarted)
        {
            Response.StatusCode = error == ForwarderError.RequestTimedOut
                ? StatusCodes.Status504GatewayTimeout
                : StatusCodes.Status502BadGateway;
        }
    }
}
