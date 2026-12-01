using System.Text.Json.Serialization;
using QueueSimulator.Api;
using QueueSimulator.Core;
using QueueSimulator.Core.Simulation;

// Starts the web server. It serves the pages (Blazor) and the API on http://localhost:5100.
var builder = WebApplication.CreateBuilder(args);

// Send enums as text ("MM1", "Poisson") instead of numbers.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// The calculator and the simulator (one shared copy of each).
builder.Services.AddSingleton<ConfigurationValidator>();
builder.Services.AddSingleton<QueueCalculator>();
builder.Services.AddSingleton<SimulationEngine>();

// Allow the pages to call the API while developing on another port.
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy.WithOrigins("http://localhost:5101").AllowAnyHeader().AllowAnyMethod());
});

// Requests are small; refuse very large ones.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 65536;
});

var app = builder.Build();

app.UseCors();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapQueueEndpoints();

// Any other address shows the app (the page router handles it).
app.MapFallbackToFile("index.html");

app.Run();

// Lets the tests start the app.
public partial class Program
{
}
