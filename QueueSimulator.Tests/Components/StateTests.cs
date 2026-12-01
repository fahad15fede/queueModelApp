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
 [Fact]public async Task SwitchingToMm1ReplacesGeneralWithExponential()
 {
  using var state=State(new());state.Draft.Model=QueueModel.GG1;state.Draft.Arrival.Distribution=DistributionKind.Uniform;state.Draft.Service.Distribution=DistributionKind.Uniform;
  state.Draft.Model=QueueModel.MM1;await state.InputsChanged();
  Assert.Equal(DistributionKind.Exponential,state.Draft.Arrival.Distribution);Assert.Equal(DistributionKind.Exponential,state.Draft.Service.Distribution);Assert.True(state.Resolution!.CalculationReady);
 }
 [Fact]public async Task SwitchingToMg1KeepsExponentialArrivalsButReplacesExponentialService()
 {
  using var state=State(new());state.Draft.Model=QueueModel.MG1;await state.InputsChanged();
  Assert.Equal(DistributionKind.Exponential,state.Draft.Arrival.Distribution);Assert.Equal(DistributionKind.Uniform,state.Draft.Service.Distribution);
  // The service mean 6 becomes a = 3, b = 9 (same average) and the form shows a and b, not a mean.
  var s=state.Draft.Service;Assert.Null(s.Mean);Assert.Equal(3,s.Minimum!.Value);Assert.Equal(9,s.Maximum!.Value);
  Assert.Equal(ParameterEntry.Parameters,state.ServiceEntry);Assert.True(state.Resolution!.CalculationReady);Assert.Equal(360,state.Resolution.Service.Mean);
 }
 [Fact]public async Task UniformSwitchesBetweenAAndBAndMeanAndSpread()
 {
  using var state=State(new());state.Draft.Model=QueueModel.MG1;await state.InputsChanged();
  var s=state.Draft.Service;s.Minimum=new(4);s.Maximum=new(10);await state.InputsChanged();
  await state.ChangeEntry(false,ParameterEntry.MeanAndSpread);
  Assert.Equal(7,s.Mean!.Value);Assert.Equal(3,s.Variance!.Value,10);Assert.Null(s.StandardDeviation);Assert.Null(s.Minimum);Assert.Null(s.Maximum);
  Assert.True(state.Resolution!.CalculationReady);
  await state.ChangeEntry(false,ParameterEntry.Parameters);
  Assert.Equal(4,s.Minimum!.Value,8);Assert.Equal(10,s.Maximum!.Value,8);Assert.Null(s.Mean);Assert.Null(s.Variance);
 }
 [Fact]public async Task GammaSwitchesBetweenKAndThetaAndMeanAndSpread()
 {
  using var state=State(new());state.Draft.Model=QueueModel.MG1;await state.InputsChanged();
  await state.SelectDistribution(false,DistributionKind.Gamma);
  var s=state.Draft.Service;Assert.Equal(2,s.Shape);Assert.Equal(3,s.Scale!.Value);Assert.Null(s.Mean);   // mean 6 kept: k = 2, θ = 3
  await state.ChangeEntry(false,ParameterEntry.MeanAndSpread);
  Assert.Equal(6,s.Mean!.Value);Assert.Equal(2,s.Shape);Assert.Null(s.Scale);Assert.True(state.Resolution!.CalculationReady);
  s.Shape=null;s.Variance=new(12);await state.InputsChanged();                                            // mean 6, σ² 12 → θ = 2, k = 3
  await state.ChangeEntry(false,ParameterEntry.Parameters);
  Assert.Equal(3,s.Shape!.Value,8);Assert.Equal(2,s.Scale!.Value,8);Assert.Null(s.Mean);Assert.Null(s.Variance);
 }
 [Fact]public async Task BackToExponentialKeepsTheUniformMean()
 {
  using var state=State(new());state.Draft.Model=QueueModel.GG1;await state.InputsChanged();
  var s=state.Draft.Service;s.Minimum=new(2);s.Maximum=new(8);
  state.Draft.Model=QueueModel.MM1;await state.InputsChanged();
  Assert.Equal(DistributionKind.Exponential,s.Distribution);Assert.Equal(5,s.Mean!.Value);
 }
}
