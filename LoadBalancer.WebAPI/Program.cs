using LoadBalancer.WebAPI.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddSingleton<ServerStateService>();

var app = builder.Build();
app.MapControllers();
app.Run();

public partial class Program
{
}
