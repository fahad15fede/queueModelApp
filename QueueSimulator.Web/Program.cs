using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using QueueSimulator.Web;
using QueueSimulator.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The "api/..." requests are answered inside the browser by LocalApiHandler,
// so the website works without a server (for example on GitHub Pages).
builder.Services.AddScoped(_ => new HttpClient(new LocalApiHandler())
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

builder.Services.AddScoped<QueueApiClient>();
builder.Services.AddScoped<QueueState>();
builder.Services.AddScoped<ExportService>();

await builder.Build().RunAsync();
