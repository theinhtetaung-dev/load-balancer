using System.Net;
using System.Net.Http.Json;
using LoadBalancer.WebAPI1.Models;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LoadBalancer.Testing;

public class WebApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public WebApiTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ServerName", "Test-Server");
        }).CreateClient();
    }

    [Fact]
    public async Task WhoAmI_ReturnsConfiguredServerIdentity()
    {
        ServerResponse? response = await _client.GetFromJsonAsync<ServerResponse>("/api/whoami");
        Assert.NotNull(response);
        Assert.Equal("Test-Server", response.ServerName);
    }

    [Fact]
    public async Task UnhealthySimulation_ChangesReadinessButNotLiveness()
    {
        using HttpResponseMessage unhealthy = await _client.PostAsync("/lab/unhealthy", null);
        Assert.Equal(HttpStatusCode.OK, unhealthy.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/api/process")).StatusCode);
        await _client.PostAsync("/lab/healthy", null);
    }

    [Fact]
    public async Task SlowSimulation_CanBeEnabledAndRestored()
    {
        using HttpResponseMessage slow = await _client.PostAsJsonAsync("/lab/slow", new { delayMs = 25 });
        Assert.Equal(HttpStatusCode.OK, slow.StatusCode);
        SimulationStatusResponse? status = await _client.GetFromJsonAsync<SimulationStatusResponse>("/lab/status");
        Assert.NotNull(status);
        Assert.True(status.IsSlow);
        Assert.Equal(25, status.DelayMs);
        await _client.PostAsync("/lab/normal", null);
    }

    [Fact]
    public async Task SlowEndpoint_RejectsExcessiveDelay()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/slow?delayMs=30001");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
