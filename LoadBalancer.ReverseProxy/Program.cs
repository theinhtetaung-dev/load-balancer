using Yarp.ReverseProxy.Health;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.Configure<TransportFailureRateHealthPolicyOptions>(options =>
{
    options.DetectionWindowSize = TimeSpan.FromSeconds(60);
    options.MinimalTotalCountThreshold = 5;
    options.DefaultFailureRateLimit = 0.30;
});

var app = builder.Build();

app.MapControllers();
app.Run();

public partial class Program
{
}
