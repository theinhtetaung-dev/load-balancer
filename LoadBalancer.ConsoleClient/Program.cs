using System.Diagnostics;
using LoadBalancer.ConsoleClient.Models;
using LoadBalancer.ConsoleClient.Services;

using HttpClient httpClient = new HttpClient();
httpClient.BaseAddress = new Uri("http://localhost:5000");

LoadTestService loadTestService = new LoadTestService(httpClient);

while (true)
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

    string? choice = Console.ReadLine();

    if (choice == "7")
    {
        Console.WriteLine("Goodbye!");
        break;
    }

    int requestCount = 1;
    int maximumConcurrency = 1;
    string requestPath = "/api/whoami";

    if (choice == "2")
    {
        Console.Write("Number of requests [10]: ");
        string? input = Console.ReadLine();
        if (!int.TryParse(input, out requestCount) || requestCount < 1 || requestCount > 100000)
        {
            requestCount = 10;
            Console.WriteLine("Invalid value. Using 10.");
        }
    }
    else if (choice == "3")
    {
        Console.WriteLine("Press Enter to stop continuous testing.");
        Task stopTask = Task.Run(Console.ReadLine);
        List<RequestResult> continuousResults = new List<RequestResult>();
        Stopwatch continuousStopwatch = Stopwatch.StartNew();
        int requestId = 1;

        while (!stopTask.IsCompleted)
        {
            RequestResult result = await loadTestService.SendAsync(requestId, "/api/whoami", CancellationToken.None);
            continuousResults.Add(result);
            requestId++;
            await Task.WhenAny(stopTask, Task.Delay(500));
        }

        continuousStopwatch.Stop();
        LoadTestService.PrintSummary(continuousResults, continuousStopwatch.Elapsed);
        continue;
    }
    else if (choice == "4")
    {
        Console.Write("Total requests [100]: ");
        string? countInput = Console.ReadLine();
        if (!int.TryParse(countInput, out requestCount) || requestCount < 1 || requestCount > 100000)
        {
            requestCount = 100;
            Console.WriteLine("Invalid value. Using 100.");
        }

        Console.Write("Maximum concurrency [20]: ");
        string? concurrencyInput = Console.ReadLine();
        if (!int.TryParse(concurrencyInput, out maximumConcurrency) || maximumConcurrency < 1 || maximumConcurrency > 1000)
        {
            maximumConcurrency = 20;
            Console.WriteLine("Invalid value. Using 20.");
        }
    }
    else if (choice == "5")
    {
        Console.Write("Backend delay in milliseconds [5000]: ");
        string? delayInput = Console.ReadLine();
        int delayMilliseconds;

        if (!int.TryParse(delayInput, out delayMilliseconds) || delayMilliseconds < 0 || delayMilliseconds > 30000)
        {
            delayMilliseconds = 5000;
            Console.WriteLine("Invalid value. Using 5000.");
        }

        requestPath = $"/api/slow?delayMs={delayMilliseconds}";
    }
    else if (choice == "6")
    {
        requestCount = 5;
        requestPath = "/api/error";
    }
    else if (choice != "1")
    {
        Console.WriteLine("Invalid option.");
        continue;
    }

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
            results = await loadTestService.RunConcurrentAsync(requestCount, maximumConcurrency, requestPath, timeout.Token);
        }

        stopwatch.Stop();
        LoadTestService.PrintSummary(results, stopwatch.Elapsed);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Test cancelled because it took too long.");
    }
}
