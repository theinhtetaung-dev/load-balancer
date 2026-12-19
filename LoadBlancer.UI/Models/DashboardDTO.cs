namespace LoadBlancer.UI.Models;

public class DashboardStatusResponse
{
    public bool ProxyOnline { get; set; }
    public List<ServerStatusResponse> Servers { get; set; } = new List<ServerStatusResponse>();
}

public class ServerStatusResponse
{
    public int ServerId { get; set; }
    public string ServerName { get; set; } = string.Empty;
    public int Port { get; set; }
    public bool IsOnline { get; set; }
    public bool IsHealthy { get; set; }
    public bool IsSlow { get; set; }
    public int DelayMs { get; set; }
}

public class SendTrafficRequest
{
    public string Endpoint { get; set; } = "/api/whoami";
    public int RequestCount { get; set; } = 1;
    public int DelayMs { get; set; } = 5000;
}

public class SendTrafficResponse
{
    public int TotalRequests { get; set; }
    public int SuccessfulRequests { get; set; }
    public List<TrafficResultResponse> Results { get; set; } = new List<TrafficResultResponse>();
}

public class TrafficResultResponse
{
    public int RequestNumber { get; set; }
    public string Method { get; set; } = "GET";
    public string Endpoint { get; set; } = string.Empty;
    public string ServerName { get; set; } = "Unknown";
    public int? StatusCode { get; set; }
    public long LatencyMs { get; set; }
    public bool IsSuccess { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
}

public class SetServerDelayRequest
{
    public int DelayMs { get; set; }
}

public class ServerActionResponse
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public ServerStatusResponse? Server { get; set; }
}
