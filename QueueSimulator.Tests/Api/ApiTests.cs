using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
namespace QueueSimulator.Tests;
public sealed class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
 private readonly HttpClient http;
 private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter()}};
 public ApiTests(WebApplicationFactory<Program> factory){http=factory.CreateClient();}
 [Fact]public async Task Health(){var response=await http.GetAsync("/health");Assert.Equal(HttpStatusCode.OK,response.StatusCode);}
 [Theory][InlineData(SetupMode.ModelWise)][InlineData(SetupMode.DistributionWise)]public async Task BothFlowsResolveAndCalculate(SetupMode mode)
 {
  var req=new CalculateRequest{SetupMode=mode,Arrival=new(){Mean=new(10)},Service=new(){Mean=new(6)}};
  using var resolution=await http.PostAsJsonAsync("/api/resolve",req,Json);Assert.Equal(HttpStatusCode.OK,resolution.StatusCode);
  var r=await resolution.Content.ReadFromJsonAsync<ResolutionResponse>(Json);Assert.True(r!.CalculationReady);
  using var calculation=await http.PostAsJsonAsync("/api/calculate",req,Json);Assert.Equal(HttpStatusCode.OK,calculation.StatusCode);
  var c=await calculation.Content.ReadFromJsonAsync<CalculationResponse>(Json);Assert.Equal(.6,c!.Metrics.Rho!.Value,8);
 }
 [Fact]public async Task PoissonArrivalsWithUniformServiceCalculateAsMg1()
 {
  var req=new CalculateRequest{SetupMode=SetupMode.DistributionWise,Arrival=new(){Distribution=DistributionKind.Poisson,Rate=new(6,TimeUnit.Hour)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(4),Maximum=new(8)}};
  using var response=await http.PostAsJsonAsync("/api/calculate",req,Json);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
  var c=await response.Content.ReadFromJsonAsync<CalculationResponse>(Json);Assert.Equal(QueueModel.MG1,c!.Resolution.Model);Assert.Equal(.6,c.Metrics.Rho!.Value,8);
 }
 [Fact]public async Task SimulateEndpointReturnsTheTable()
 {
  var req=new SimulationRequest{Model=QueueModel.MG1,Customers=5,Arrival=new(){Mean=10},Service=new(){Distribution=DistributionKind.Uniform,Minimum=4,Maximum=8}};
  using var response=await http.PostAsJsonAsync("/api/simulate",req,Json);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
  var r=await response.Content.ReadFromJsonAsync<SimulationResponse>(Json);Assert.Empty(r!.Issues);Assert.Equal(5,r.Rows.Count);Assert.NotNull(r.Summary);
 }
 [Fact]public async Task MissingInputReturnsPartialResolution(){using var response=await http.PostAsJsonAsync("/api/resolve",new ResolveRequest(),Json);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var r=await response.Content.ReadFromJsonAsync<ResolutionResponse>(Json);Assert.False(r!.CalculationReady);}
 [Fact]public async Task InvalidCalculation422(){using var response=await http.PostAsJsonAsync("/api/calculate",new CalculateRequest(),Json);Assert.Equal(HttpStatusCode.UnprocessableEntity,response.StatusCode);}
 [Fact]public async Task MalformedBody400(){using var response=await http.PostAsync("/api/resolve",new StringContent("{ broken",System.Text.Encoding.UTF8,"application/json"));Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);}
 [Fact]public async Task UnstableReturnsDomainResult(){var req=CalculatorTests.Fixture();req.Service.Mean=new(20);req.Service.Rate=null;using var response=await http.PostAsJsonAsync("/api/calculate",req,Json);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var result=await response.Content.ReadFromJsonAsync<CalculationResponse>(Json);Assert.False(result!.Stable);Assert.Null(result.Metrics.W);}
}
