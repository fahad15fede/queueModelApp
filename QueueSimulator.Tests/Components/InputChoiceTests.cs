using QueueSimulator.Web.Services;
using QueueSimulator.Web.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
namespace QueueSimulator.Tests;
public class InputChoiceTests
{
 [Fact]public void SwitchingMeansToRatesPreservesMeaningAndClearsMeans()
 {
  var a=new ProcessInputDto{Mean=new(10,TimeUnit.Minute)};var s=new ProcessInputDto{Mean=new(6,TimeUnit.Minute)};
  foreach(var p in new[]{a,s})PrimaryInputSelection.Switch(p,PrimaryInputBasis.Rates);
  Assert.Null(a.Mean);Assert.Null(s.Mean);Assert.Equal(.1,a.Rate!.Value,12);Assert.Equal(1.0/6,s.Rate!.Value,12);Assert.Equal(TimeUnit.Minute,a.Rate.Unit);
 }
 [Fact]public void RoundTripPreservesUnitsAndValues()
 {
  var p=new ProcessInputDto{Mean=new(.2,TimeUnit.Hour)};PrimaryInputSelection.Switch(p,PrimaryInputBasis.Rates);PrimaryInputSelection.Switch(p,PrimaryInputBasis.MeanTimes);
  Assert.Null(p.Rate);Assert.Equal(.2,p.Mean!.Value,12);Assert.Equal(TimeUnit.Hour,p.Mean.Unit);
 }
 [Theory][InlineData(PrimaryInputBasis.MeanTimes)][InlineData(PrimaryInputBasis.Rates)]public void OnlySelectedPrimaryInputRemains(PrimaryInputBasis basis)
 {
  var p=new ProcessInputDto{Mean=new(10),Rate=new(.1)};PrimaryInputSelection.KeepSelected(p,basis);
  if(basis==PrimaryInputBasis.MeanTimes){Assert.Null(p.Rate);Assert.NotNull(p.Mean);}else{Assert.Null(p.Mean);Assert.NotNull(p.Rate);}
 }
 [Theory][InlineData(true,PrimaryInputBasis.MeanTimes,"Mean inter-arrival time","Arrival rate")][InlineData(false,PrimaryInputBasis.MeanTimes,"Mean service time","Service rate")][InlineData(true,PrimaryInputBasis.Rates,"Arrival rate","Mean inter-arrival time")][InlineData(false,PrimaryInputBasis.Rates,"Service rate","Mean service time")]
 public async Task FormRendersOneClearPrimaryField(bool arrival,PrimaryInputBasis basis,string expected,string absent)
 {
  using var services=new ServiceCollection().AddLogging().BuildServiceProvider();await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
  var html=await renderer.Dispatcher.InvokeAsync(async ()=>{var output=await renderer.RenderComponentAsync<ProcessInputForm>(ParameterView.FromDictionary(new Dictionary<string,object?>{{nameof(ProcessInputForm.Input),new ProcessInputDto()},{nameof(ProcessInputForm.Arrival),arrival},{nameof(ProcessInputForm.Basis),basis}}));return output.ToHtmlString();});
  Assert.Contains(expected,html);Assert.DoesNotContain(absent,html);Assert.DoesNotContain("Mean duration",html);
 }
 [Fact]public async Task MissingErrorRendersNoErrorPanel()
 {
  using var services=new ServiceCollection().AddLogging().BuildServiceProvider();await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
  var html=await renderer.Dispatcher.InvokeAsync(async ()=>{var output=await renderer.RenderComponentAsync<ValidationSummary>();return output.ToHtmlString();});Assert.DoesNotContain("role=\"alert\"",html);Assert.DoesNotContain("State.Error",html);
 }
 private sealed class ResolveHandler : HttpMessageHandler
 {
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken ct)
  {
   var body=await message.Content!.ReadAsStringAsync(ct);var request=System.Text.Json.JsonSerializer.Deserialize<CalculateRequest>(body,QueueApiClient.Json)!;
   var result=new ConfigurationValidator().Resolve(request);
   return new(System.Net.HttpStatusCode.OK){Content=new StringContent(System.Text.Json.JsonSerializer.Serialize(result,QueueApiClient.Json),System.Text.Encoding.UTF8,"application/json")};
  }
 }
 private static QueueState NewState()=>new(new QueueApiClient(new HttpClient(new ResolveHandler()){BaseAddress=new Uri("http://localhost/")}));
 [Fact]public async Task ArrivalAsRateAndServiceAsMeanAreIndependent()
 {
  using var state=NewState();await state.InputsChanged();var arrivalMean=state.Resolution!.Arrival.Mean;var serviceMean=state.Resolution.Service.Mean;
  await state.ChangeInputBasis(true,PrimaryInputBasis.Rates);
  // Only arrival switched: arrival is a rate, service is still a mean.
  Assert.Null(state.Draft.Arrival.Mean);Assert.Equal(.1,state.Draft.Arrival.Rate!.Value,12);
  Assert.Null(state.Draft.Service.Rate);Assert.Equal(6,state.Draft.Service.Mean!.Value,12);
  Assert.Equal(PrimaryInputBasis.Rates,state.ArrivalBasis);Assert.Equal(PrimaryInputBasis.MeanTimes,state.ServiceBasis);
  Assert.True(state.Resolution!.CalculationReady);Assert.Equal(arrivalMean!.Value,state.Resolution.Arrival.Mean!.Value,10);Assert.Equal(serviceMean!.Value,state.Resolution.Service.Mean!.Value,10);
  // Entering a new arrival rate in another unit keeps the service mean untouched.
  state.Draft.Arrival.Rate=new(6,TimeUnit.Hour);await state.InputsChanged();
  Assert.Equal(6,state.Draft.Service.Mean!.Value,12);Assert.Equal(600,state.Resolution!.Arrival.Mean!.Value,8);
 }
 [Fact]public async Task ServiceAsRateAndArrivalAsMeanAreIndependent()
 {
  using var state=NewState();await state.InputsChanged();
  await state.ChangeInputBasis(false,PrimaryInputBasis.Rates);
  Assert.Equal(10,state.Draft.Arrival.Mean!.Value,12);Assert.Null(state.Draft.Arrival.Rate);
  Assert.Null(state.Draft.Service.Mean);Assert.Equal(1.0/6,state.Draft.Service.Rate!.Value,12);
  await state.ChangeInputBasis(false,PrimaryInputBasis.MeanTimes);
  Assert.Equal(6,state.Draft.Service.Mean!.Value,10);Assert.Null(state.Draft.Service.Rate);
 }
 [Fact]public void MixedEntryGivesSameTheoryAsBothMeans()
 {
  var calc=new QueueCalculator();var v=new ConfigurationValidator();
  var means=calc.Calculate(v.Resolve(new(){Arrival=new(){Mean=new(10)},Service=new(){Mean=new(6)}}));
  var mixed=calc.Calculate(v.Resolve(new(){Arrival=new(){Rate=new(6,TimeUnit.Hour)},Service=new(){Mean=new(360,TimeUnit.Second)}}));
  var reverse=calc.Calculate(v.Resolve(new(){Arrival=new(){Mean=new(1.0/6,TimeUnit.Hour)},Service=new(){Rate=new(10,TimeUnit.Hour)}}));
  foreach(var c in new[]{mixed,reverse}){Assert.Equal(means.Metrics.Rho!.Value,c.Metrics.Rho!.Value,10);Assert.Equal(means.Metrics.Wq!.Value,c.Metrics.Wq!.Value,6);Assert.Equal(means.Metrics.W!.Value,c.Metrics.W!.Value,6);}
 }
 [Fact]public async Task FormShowsItsOwnMeanRateToggle()
 {
  using var services=new ServiceCollection().AddLogging().BuildServiceProvider();await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
  var html=await renderer.Dispatcher.InvokeAsync(async ()=>(await renderer.RenderComponentAsync<ProcessInputForm>(ParameterView.FromDictionary(new Dictionary<string,object?>{{nameof(ProcessInputForm.Input),new ProcessInputDto()},{nameof(ProcessInputForm.Arrival),false},{nameof(ProcessInputForm.Basis),PrimaryInputBasis.Rates}}))).ToHtmlString());
  Assert.Contains(">Mean time<",html);Assert.Contains(">Rate ",html);Assert.Contains("Service rate",html);Assert.DoesNotContain("Mean service time",html);
 }
}
