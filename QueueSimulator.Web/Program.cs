using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using QueueSimulator.Web;
using QueueSimulator.Web.Services;
var builder=WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddScoped(_=>new HttpClient{BaseAddress=new Uri(builder.Configuration["ApiBaseUrl"]??builder.HostEnvironment.BaseAddress)});
builder.Services.AddScoped<QueueApiClient>();builder.Services.AddScoped<QueueState>();builder.Services.AddScoped<ExportService>();
await builder.Build().RunAsync();
