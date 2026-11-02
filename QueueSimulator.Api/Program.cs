using System.Text.Json.Serialization;
using QueueSimulator.Core;
using QueueSimulator.Api;
var builder=WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<ConfigurationValidator>();builder.Services.AddSingleton<QueueCalculator>();
builder.Services.AddCors(o=>o.AddDefaultPolicy(p=>p.WithOrigins("http://localhost:5101").AllowAnyHeader().AllowAnyMethod()));
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=65536);
var app=builder.Build();app.UseCors();app.UseBlazorFrameworkFiles();app.UseStaticFiles();
app.MapGet("/health",()=>Results.Ok(new {status="ok"}));app.MapQueueEndpoints();
app.MapFallbackToFile("index.html");app.Run();
public partial class Program { }
