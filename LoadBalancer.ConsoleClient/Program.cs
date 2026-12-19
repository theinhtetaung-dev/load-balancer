using System.Diagnostics;
using LoadBalancer.ConsoleClient.Models;
using LoadBalancer.ConsoleClient.Services;

using HttpClient httpClient = new HttpClient
{
    BaseAddress = new Uri("http://localhost:5000")
};

LoadTestService loadTestService = new LoadTestService(httpClient);

while (true)
{
    PrintMenu();
    string? choice = Console.ReadLine();

    if (choice == "1")
    {
        await RunTest(loadTestService, 1, 1, "/api/whoami");
    }
    else if (choice == "2")
    {
        int requestCount = ReadNumber("Number of requests [10]: ", 10, 1, 100000);
        await RunTest(loadTestService, requestCount, 1, "/api/whoami");
    }
    else if (choice == "3")
    {
        await RunContinuousTest(loadTestService);
    }
    else if (choice == "4")
    {
        int requestCount = ReadNumber("Total requests [100]: ", 100, 1, 100000);
        int maximumConcurrency = ReadNumber("Maximum concurrency [20]: ", 20, 1, 1000);
        await RunTest(loadTestService, requestCount, maximumConcurrency, "/api/whoami");
    }
    else if (choice == "5")
    {
        int delayMilliseconds = ReadNumber("Backend delay in milliseconds [5000]: ", 5000, 0, 30000);
        await RunTest(loadTestService, 1, 1, $"/api/slow?delayMs={delayMilliseconds}");
    }
    else if (choice == "6")
    {
        await RunTest(loadTestService, 5, 1, "/api/error");
    }
    else if (choice == "7")
    {
        Console.WriteLine("Goodbye!");
        break;
    }
    else
    {
        Console.WriteLine("Invalid option.");
    }
}

static void PrintMenu()
{
    Console.WriteLine("\n================================");
    Console.WriteLine("      LOAD BALANCER TESTER");
    Console.WriteLine("================================");
    Console.WriteLine("1. Send a single request");
    Console.WriteLine("2. Send sequential requests");
    Console.WriteLine("3. Send continuous requests");
    Console.WriteLine("4. Send concurrent requests");
    Console.WriteLine("5. Test slow requests");
    Console.WriteLine("6. Test application errors");
    Console.WriteLine("7. Exit");
    Console.Write("\nSelect an option: ");
}

static int ReadNumber(string prompt, int defaultValue, int minimumValue, int maximumValue)
{
    Console.Write(prompt);
    string? input = Console.ReadLine();

    bool isNumber = int.TryParse(input, out int value);
    bool isInRange = value >= minimumValue && value <= maximumValue;

    if (isNumber && isInRange)
    {
        return value;
    }

    Console.WriteLine($"Invalid value. Using {defaultValue}.");
    return defaultValue;
}

static async Task RunTest(
    LoadTestService loadTestService,
    int requestCount,
    int maximumConcurrency,
    string requestPath)
{
    try
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        Stopwatch stopwatch = Stopwatch.StartNew();
        IReadOnlyCollection<RequestResult> results;

        if (maximumConcurrency == 1)
        {
            results = await loadTestService.RunSequentialAsync(requestCount, requestPath, timeout.Token);
        }
        else
        {
            results = await loadTestService.RunConcurrentAsync(
                requestCount,
                maximumConcurrency,
                requestPath,
                timeout.Token);
        }

        stopwatch.Stop();
        LoadTestService.PrintSummary(results, stopwatch.Elapsed);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Test cancelled because it took too long.");
    }
}

static async Task RunContinuousTest(LoadTestService loadTestService)
{
    Console.WriteLine("Requests will continue until you press Enter.");

    List<RequestResult> results = new List<RequestResult>();
    Stopwatch stopwatch = Stopwatch.StartNew();
    int requestId = 1;

    while (true)
    {
        if (Console.KeyAvailable)
        {
            ConsoleKeyInfo pressedKey = Console.ReadKey(intercept: true);
            if (pressedKey.Key == ConsoleKey.Enter)
            {
                break;
            }
        }

        RequestResult result = await loadTestService.SendAsync(
            requestId,
            "/api/whoami",
            CancellationToken.None);

        results.Add(result);
        requestId++;
        await Task.Delay(500);
    }

    stopwatch.Stop();
    LoadTestService.PrintSummary(results, stopwatch.Elapsed);
}
