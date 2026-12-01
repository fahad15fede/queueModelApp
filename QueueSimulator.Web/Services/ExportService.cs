using System.Text.Json;
using System.Globalization;
using Microsoft.JSInterop;
using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
public sealed class ExportService(IJSRuntime js)
{
 public ValueTask Json(QueueState state)=>js.InvokeVoidAsync("queueDownload","queue-results.json","application/json",JsonSerializer.Serialize(new {configuration=state.CalculationConfiguration??state.Draft,theory=state.Calculation,stale=state.Stale},new JsonSerializerOptions(QueueApiClient.Json){WriteIndented=true}));
 private static string N(double? value)=>value?.ToString("R",CultureInfo.InvariantCulture)??"";
 /// <summary>One theory row; every time/rate column is repeated in seconds, minutes and hours.</summary>
 public ValueTask Summary(QueueState state)
 {
  var c=state.Calculation;if(c==null)return ValueTask.CompletedTask;var m=c.Metrics;var r=c.Resolution;
  string Header(string name,int power)=>string.Join(",",TimeFormat.Units.Select(u=>$"{name}_{(power==-1?"per_":"")}{u.ToString().ToLowerInvariant()}{(power==2?"_squared":"")}"));
  string Values(double? v,int power)=>string.Join(",",TimeFormat.Units.Select(u=>N(v is null?null:TimeFormat.FromCanonical(v.Value,u,power))));
  var rows=new List<string>
  {
   $"model,servers,rho,idle_fraction,Lq_customers,L_customers,{Header("Wq",1)},{Header("W",1)},{Header("lambda",-1)},{Header("mu",-1)},{Header("mean_interarrival",1)},{Header("mean_service",1)},stable,stale,method_version",
   $"{QueueNames.Model(r.Model,r.Servers)},{r.Servers},{N(m.Rho)},{N(m.IdleFraction)},{N(m.Lq)},{N(m.L)},{Values(m.Wq,1)},{Values(m.W,1)},{Values(r.Arrival.Rate,-1)},{Values(r.Service.Rate,-1)},{Values(r.Arrival.Mean,1)},{Values(r.Service.Mean,1)},{c.Stable},{state.Stale},{c.MethodId}/{c.MethodVersion}"
  };
  return js.InvokeVoidAsync("queueDownload","queue-summary.csv","text/csv",string.Join("\n",rows));
 }
}
