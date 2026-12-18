using System.Diagnostics;
using System.Net;
using System.Text.Json;
using LoadBalancer.ConsoleClient.Models;

namespace LoadBalancer.ConsoleClient.Services;

public class LoadTestService
{
    private readonly HttpClient _httpClient;

    public LoadTestService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<RequestResult> SendAsync(int requestId, string path, CancellationToken cancellationToken)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(path, cancellationToken);
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            string? serverName = ReadServerName(body);
            stopwatch.Stop();
            RequestResult result = new RequestResult
            {
                RequestId = requestId,
                ServerName = serverName,
                StatusCode = (int)response.StatusCode,
                LatencyMs = stopwatch.ElapsedMilliseconds,
                IsSuccess = response.IsSuccessStatusCode,
                Error = response.IsSuccessStatusCode ? null : body
            };
            PrintResult(result);
            return result;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            stopwatch.Stop();
            RequestResult result = new RequestResult
            {
                RequestId = requestId,
                LatencyMs = stopwatch.ElapsedMilliseconds,
                IsSuccess = false,
                Error = exception.Message
            };
            PrintResult(result);
            return result;
        }
    }

    public async Task<IReadOnlyCollection<RequestResult>> RunSequentialAsync(int count, string path, CancellationToken cancellationToken)
    {
        List<RequestResult> results = new List<RequestResult>();
        for (int requestId = 1; requestId <= count; requestId++)
        {
            results.Add(await SendAsync(requestId, path, cancellationToken));
        }
        return results;
    }

    public async Task<IReadOnlyCollection<RequestResult>> RunConcurrentAsync(int count, int maximumConcurrency, string path, CancellationToken cancellationToken)
    {
        List<RequestResult> results = new List<RequestResult>();

        for (int firstRequestId = 1; firstRequestId <= count; firstRequestId += maximumConcurrency)
        {
            List<Task<RequestResult>> requestTasks = new List<Task<RequestResult>>();
            int lastRequestId = Math.Min(firstRequestId + maximumConcurrency - 1, count);

            for (int requestId = firstRequestId; requestId <= lastRequestId; requestId++)
            {
                requestTasks.Add(SendAsync(requestId, path, cancellationToken));
            }

            RequestResult[] batchResults = await Task.WhenAll(requestTasks);
            results.AddRange(batchResults);
        }

        return results;
    }

    public static void PrintSummary(IReadOnlyCollection<RequestResult> results, TimeSpan duration)
    {
        TestSummary summary = SummaryCalculator.Calculate(results, duration);
        Console.WriteLine("\n================================");
        Console.WriteLine("          TEST SUMMARY");
        Console.WriteLine("================================");
        Console.WriteLine($"Total Requests:       {summary.TotalRequests}");
        Console.WriteLine($"Successful Requests:  {summary.SuccessfulRequests}");
        Console.WriteLine($"Failed Requests:      {summary.FailedRequests}");
        Console.WriteLine($"No HTTP Response:     {summary.NoResponseFailures}");
        Console.WriteLine($"Success Rate:         {summary.SuccessRate:F1}%");
        Console.WriteLine("\nRequest Distribution:");
        foreach (KeyValuePair<string, int> item in summary.Distribution.OrderBy(item => item.Key))
        {
            Console.WriteLine($"{item.Key,-20} {item.Value}");
        }
        Console.WriteLine("\nHTTP Status Codes:");
        foreach (KeyValuePair<int, int> item in summary.StatusCodes.OrderBy(item => item.Key))
        {
            Console.WriteLine($"{item.Key} {(HttpStatusCode)item.Key,-18} {item.Value}");
        }
        Console.WriteLine("\nPerformance (all requests, including failures):");
        Console.WriteLine($"Average Latency:      {summary.AverageLatencyMs:F1} ms");
        Console.WriteLine($"Minimum Latency:      {summary.MinimumLatencyMs} ms");
        Console.WriteLine($"Maximum Latency:      {summary.MaximumLatencyMs} ms");
        Console.WriteLine($"P95 Latency:          {summary.P95LatencyMs} ms");
        Console.WriteLine($"Total Duration:       {summary.DurationSeconds:F2} seconds");
        Console.WriteLine($"Requests Per Second:  {summary.RequestsPerSecond:F1}");
    }

    private static string? ReadServerName(string responseBody)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("serverName", out JsonElement value))
            {
                return value.GetString();
            }
        }
        catch (JsonException)
        {
        }
        return null;
    }

    private static void PrintResult(RequestResult result)
    {
        string serverName = result.ServerName ?? "Unknown";
        string status = result.StatusCode?.ToString() ?? "No response";
        Console.WriteLine($"Request #{result.RequestId:000} | {serverName,-10} | {status,-11} | {result.LatencyMs,5} ms" +
            (result.Error == null ? string.Empty : $" | {result.Error}"));
    }
}
