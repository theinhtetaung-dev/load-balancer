using System.Diagnostics;
using System.Text.Json;
using System.Net.Http.Json;
using LoadBlancer.UI.Models;

namespace LoadBlancer.UI.Services;

public class LoadBalancerDashboardService
{
    private const string ProxyAddress = "http://localhost:5000";
    private readonly HttpClient _httpClient;
    private readonly Dictionary<int, string> _serverAddresses = new Dictionary<int, string>
    {
        [1] = "http://localhost:5001",
        [2] = "http://localhost:5002",
        [3] = "http://localhost:5003"
    };

    public LoadBalancerDashboardService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<DashboardStatusResponse> GetDashboardStatusAsync(CancellationToken cancellationToken)
    {
        DashboardStatusResponse response = new DashboardStatusResponse();
        response.ProxyOnline = await IsProxyOnlineAsync(cancellationToken);

        foreach (KeyValuePair<int, string> server in _serverAddresses)
        {
            ServerStatusResponse status = await GetServerStatusAsync(
                server.Key,
                server.Value,
                cancellationToken);

            response.Servers.Add(status);
        }

        return response;
    }

    public async Task<SendTrafficResponse> SendTrafficAsync(
        SendTrafficRequest request,
        CancellationToken cancellationToken)
    {
        ValidateTrafficRequest(request);
        string endpoint = BuildEndpoint(request);
        SendTrafficResponse response = new SendTrafficResponse();

        for (int requestNumber = 1; requestNumber <= request.RequestCount; requestNumber++)
        {
            TrafficResultResponse result = await SendSingleRequestAsync(
                requestNumber,
                endpoint,
                cancellationToken);

            response.Results.Add(result);
        }

        response.TotalRequests = response.Results.Count;
        response.SuccessfulRequests = response.Results.Count(result => result.IsSuccess);
        return response;
    }

    public async Task<ServerActionResponse> ChangeServerStateAsync(
        int serverId,
        string action,
        CancellationToken cancellationToken)
    {
        string serverAddress = GetServerAddress(serverId);
        string normalizedAction = action.ToLowerInvariant();

        if (normalizedAction != "healthy" &&
            normalizedAction != "unhealthy" &&
            normalizedAction != "normal")
        {
            throw new ArgumentException("Unsupported server action.");
        }

        using HttpResponseMessage response = await _httpClient.PostAsync(
            $"{serverAddress}/lab/{normalizedAction}",
            content: null,
            cancellationToken);

        ServerStatusResponse status = await GetServerStatusAsync(
            serverId,
            serverAddress,
            cancellationToken);

        return new ServerActionResponse
        {
            IsSuccess = response.IsSuccessStatusCode,
            Message = $"WebAPI-{serverId} changed to {normalizedAction} state.",
            Server = status
        };
    }

    public async Task<ServerActionResponse> SetServerDelayAsync(
        int serverId,
        SetServerDelayRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DelayMs < 1 || request.DelayMs > 30000)
        {
            throw new ArgumentException("Delay must be between 1 and 30000 milliseconds.");
        }

        string serverAddress = GetServerAddress(serverId);
        using HttpResponseMessage response = await _httpClient.PostAsJsonAsync(
            $"{serverAddress}/lab/slow",
            request,
            cancellationToken);

        ServerStatusResponse status = await GetServerStatusAsync(
            serverId,
            serverAddress,
            cancellationToken);

        return new ServerActionResponse
        {
            IsSuccess = response.IsSuccessStatusCode,
            Message = $"WebAPI-{serverId} delay changed to {request.DelayMs} ms.",
            Server = status
        };
    }

    private async Task<bool> IsProxyOnlineAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = new HttpRequestMessage(
                HttpMethod.Head,
                $"{ProxyAddress}/api/whoami");

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    private async Task<ServerStatusResponse> GetServerStatusAsync(
        int serverId,
        string serverAddress,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(
                $"{serverAddress}/lab/status",
                cancellationToken);

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            using JsonDocument document = JsonDocument.Parse(responseBody);
            JsonElement root = document.RootElement;

            return new ServerStatusResponse
            {
                ServerId = serverId,
                ServerName = ReadString(root, "serverName", $"WebAPI-{serverId}"),
                Port = 5000 + serverId,
                IsOnline = true,
                IsHealthy = ReadBoolean(root, "isHealthy"),
                IsSlow = ReadBoolean(root, "isSlow"),
                DelayMs = ReadInteger(root, "delayMs")
            };
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new ServerStatusResponse
            {
                ServerId = serverId,
                ServerName = $"WebAPI-{serverId}",
                Port = 5000 + serverId,
                IsOnline = false,
                IsHealthy = false
            };
        }
    }

    private async Task<TrafficResultResponse> SendSingleRequestAsync(
        int requestNumber,
        string endpoint,
        CancellationToken cancellationToken)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(
                $"{ProxyAddress}{endpoint}",
                cancellationToken);

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            stopwatch.Stop();

            return new TrafficResultResponse
            {
                RequestNumber = requestNumber,
                Endpoint = endpoint,
                ServerName = ReadServerName(responseBody),
                StatusCode = (int)response.StatusCode,
                LatencyMs = stopwatch.ElapsedMilliseconds,
                IsSuccess = response.IsSuccessStatusCode,
                ResponseBody = responseBody
            };
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            stopwatch.Stop();

            return new TrafficResultResponse
            {
                RequestNumber = requestNumber,
                Endpoint = endpoint,
                LatencyMs = stopwatch.ElapsedMilliseconds,
                IsSuccess = false,
                ResponseBody = exception.Message
            };
        }
    }

    private static void ValidateTrafficRequest(SendTrafficRequest request)
    {
        string[] allowedEndpoints =
        {
            "/api/whoami",
            "/api/process",
            "/api/slow",
            "/api/error"
        };

        if (!allowedEndpoints.Contains(request.Endpoint))
        {
            throw new ArgumentException("Unsupported endpoint.");
        }

        if (request.RequestCount < 1 || request.RequestCount > 50)
        {
            throw new ArgumentException("Request count must be between 1 and 50.");
        }

        if (request.DelayMs < 0 || request.DelayMs > 30000)
        {
            throw new ArgumentException("Delay must be between 0 and 30000 milliseconds.");
        }
    }

    private static string BuildEndpoint(SendTrafficRequest request)
    {
        if (request.Endpoint == "/api/slow")
        {
            return $"{request.Endpoint}?delayMs={request.DelayMs}";
        }

        return request.Endpoint;
    }

    private string GetServerAddress(int serverId)
    {
        if (_serverAddresses.TryGetValue(serverId, out string? address))
        {
            return address;
        }

        throw new ArgumentException("Server ID must be 1, 2, or 3.");
    }

    private static string ReadServerName(string responseBody)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(responseBody);
            return ReadString(document.RootElement, "serverName", "Unknown");
        }
        catch (JsonException)
        {
            return "Unknown";
        }
    }

    private static string ReadString(JsonElement element, string propertyName, string defaultValue)
    {
        if (element.TryGetProperty(propertyName, out JsonElement property))
        {
            return property.GetString() ?? defaultValue;
        }

        return defaultValue;
    }

    private static bool ReadBoolean(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement property) && property.GetBoolean();
    }

    private static int ReadInteger(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement property) ? property.GetInt32() : 0;
    }
}
