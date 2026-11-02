using System.Net;
using System.Text.Json;
using QueueSimulator.Web.Services;
namespace QueueSimulator.Tests;
public class StateTests
{
 private sealed class Handler : HttpMessageHandler
 {
  public int Calculations;
  public TaskCompletionSource OldStarted=new(TaskCreationOptions.RunContinuationsAsynchronously);
  public TaskCompletionSource ReleaseOld=new(TaskCreationOptions.RunContinuationsAsynchronously);
  public bool DelayOld;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken ct)
  {
   if(message.Content==null)return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new OptionsResponse([],[],[],[]),QueueApiClient.Json),System.Text.Encoding.UTF8,"application/json")};
   var json=await message.Content.ReadAsStringAsync(ct);var req=JsonSerializer.Deserialize<CalculateRequest>(json,QueueApiClient.Json)!;
   var resolution=new ConfigurationValidator().Resolve(req);object response;
   if(message.RequestUri!.AbsolutePath.EndsWith("resolve"))
   {
    if(DelayOld&&req.Arrival.Mean?.Value==10){OldStarted.TrySetResult();await ReleaseOld.Task;}response=resolution;
   }
   else{Calculations++;response=new QueueCalculator().Calculate(resolution);}
   return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(response,response.GetType(),QueueApiClient.Json),System.Text.Encoding.UTF8,"application/json")};
  }
 }
 private static QueueState State(Handler handler)=>new(new QueueApiClient(new HttpClient(handler){BaseAddress=new Uri("http://localhost/")}));
 [Fact]public async Task OlderResolutionDoesNotReplaceNewInput()
 {
  var handler=new Handler{DelayOld=true};using var state=State(handler);var old=state.InputsChanged();await handler.OldStarted.Task;
  state.Draft.Arrival.Mean=new(20);await state.InputsChanged();handler.ReleaseOld.TrySetResult();await old;
  Assert.Equal(1200,state.Resolution!.Arrival.Mean);
 }
 [Fact]public async Task DisplayUnitChangeAfterCalculateNeverRecalculates()
 {
  var handler=new Handler();using var state=State(handler);await state.InputsChanged();await state.Calculate();var metrics=state.Calculation!.Metrics;
  foreach(var u in TimeFormat.Units)state.SetDisplayUnit(u);
  Assert.Equal(1,handler.Calculations);Assert.Equal(metrics,state.Calculation.Metrics);Assert.False(state.Stale);Assert.Equal(TimeUnit.Hour,state.DisplayUnit);
 }
 [Fact]public async Task EditingMarksResultsStaleAndPreservesSnapshot()
 {
  using var state=State(new());await state.InputsChanged();await state.Calculate();state.Draft.Arrival.Mean=new(20);await state.InputsChanged();Assert.True(state.Stale);Assert.Equal(10,state.CalculationConfiguration!.Arrival.Mean!.Value);
 }
 [Fact]public async Task CalculationReturnsToOverview()
 {
  using var state=State(new());await state.InputsChanged();state.Tab="Working";await state.Calculate();Assert.NotNull(state.Calculation);Assert.Equal("Overview",state.Tab);
 }
 [Fact]public async Task SwitchingToMm1KeepsPoissonButReplacesUniform()
 {
  using var state=State(new());state.Draft.Model=QueueModel.GG1;state.Draft.Arrival.Distribution=DistributionKind.Poisson;state.Draft.Service.Distribution=DistributionKind.Uniform;
  state.Draft.Model=QueueModel.MM1;await state.InputsChanged();
  Assert.Equal(DistributionKind.Poisson,state.Draft.Arrival.Distribution);Assert.Equal(DistributionKind.Poisson,state.Draft.Service.Distribution);Assert.True(state.Resolution!.CalculationReady);
 }
}
