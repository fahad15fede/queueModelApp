using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
public sealed class QueueApiClient(HttpClient http)
{
 public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter()}};
 public Task<ResolutionResponse> Resolve(ResolveRequest r,CancellationToken ct)=>Post<ResolutionResponse>("resolve",r,ct);
 public Task<CalculationResponse> Calculate(ResolveRequest r,CancellationToken ct)=>Post<CalculationResponse>("calculate",r,ct);
 public Task<SimulationResponse> Simulate(SimulationRequest r,CancellationToken ct)=>Post<SimulationResponse>("simulate",r,ct);
 public Task<OptionsResponse?> Options()=>http.GetFromJsonAsync<OptionsResponse>("api/options",Json);
 private async Task<T> Post<T>(string endpoint,object request,CancellationToken ct)
 {
  HttpResponseMessage sent;
  // No answer at all (server stopped, network down): one plain message instead of the browser's "Failed to fetch".
  try{sent=await http.PostAsync("api/"+endpoint,JsonContent.Create(request,request.GetType(),options:Json),ct);}
  catch(HttpRequestException){throw new HttpRequestException(Offline);}
  using var response=sent;
  if(!response.IsSuccessStatusCode){var body=await response.Content.ReadAsStringAsync(ct);var message="The request could not be completed. Check your inputs and try again.";try{var error=JsonSerializer.Deserialize<ValidationErrorResponse>(body,Json);if(error!=null)message=string.Join(" ",(error.Issues??[]).Select(i=>$"{i.Path}: {i.Message}").Concat(error.MissingAlternatives??[]));}catch(JsonException){}throw new HttpRequestException(message);}
  return await response.Content.ReadFromJsonAsync<T>(Json,ct)??throw new HttpRequestException("Empty API response.");
 }
 public const string Offline="Cannot reach the QueueLab server. Start it again (.\\run.ps1) and then change a value or press Run again.";
 public static T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value,Json),Json)!;
}
