using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
/// <summary>
/// Holds what the user typed (Draft), the live resolution of those inputs, and the last calculation.
/// Flow: edit input → InputsChanged() asks the API to resolve (derive missing values) → Calculate() gets the formulas.
/// </summary>
public sealed class QueueState(QueueApiClient api) : IDisposable
{
 public CalculateRequest Draft {get;}=new(){Arrival=new(){Mean=new(10)},Service=new(){Mean=new(6)}};
 /// <summary>Arrival and service each choose independently: enter a mean time or a rate.</summary>
 public PrimaryInputBasis ArrivalBasis {get;private set;}=PrimaryInputBasis.MeanTimes;
 public PrimaryInputBasis ServiceBasis {get;private set;}=PrimaryInputBasis.MeanTimes;
 public PrimaryInputBasis Basis(bool arrival)=>arrival?ArrivalBasis:ServiceBasis;
 /// <summary>Switches one process only; its value is converted (mean 10 min ⇄ rate 0.1/min).</summary>
 public async Task ChangeInputBasis(bool arrival,PrimaryInputBasis basis)
 {
  if(basis==Basis(arrival))return;
  PrimaryInputSelection.Switch(arrival?Draft.Arrival:Draft.Service,basis);
  if(arrival)ArrivalBasis=basis;else ServiceBasis=basis;
  await InputsChanged();
 }
 public ResolutionResponse? Resolution {get;private set;}
 public CalculationResponse? Calculation {get;private set;}
 public CalculateRequest? CalculationConfiguration {get;private set;}
 /// <summary>Display-only: switching it re-formats results instantly and never recalculates.</summary>
 public TimeUnit DisplayUnit {get;private set;}=TimeUnit.Minute;
 public bool Stale {get;private set;}
 public bool Calculating {get;private set;}
 public bool Resolving {get;private set;}
 public string? Error {get;private set;}
 public string Tab {get;set;}="Overview";
 public event Action? Changed;
 private int version;
 private CancellationTokenSource? resolveCancel;
 public async Task Initialize(){try{await api.Options();}catch(HttpRequestException){Error="Cannot reach the API. Start the API host and refresh.";}await InputsChanged();}
 public void SetDisplayUnit(TimeUnit unit){DisplayUnit=unit;Draft.OutputTimeUnit=unit;Changed?.Invoke();}
 public async Task InputsChanged()
 {
  EnsureDistributionChoices();
  PrimaryInputSelection.KeepSelected(Draft.Arrival,ArrivalBasis);PrimaryInputSelection.KeepSelected(Draft.Service,ServiceBasis);
  var current=++version;Stale=Calculation!=null;Resolution=null;Resolving=true;Error=null;
  resolveCancel?.Cancel();resolveCancel?.Dispose();resolveCancel=new();var ct=resolveCancel.Token;Changed?.Invoke();
  try{await Task.Delay(250,ct);var result=await api.Resolve(QueueApiClient.Copy(Draft),ct);if(current==version)Resolution=result;}
  catch(OperationCanceledException){}catch(HttpRequestException e){if(current==version)Error=e.Message;}
  finally{if(current==version){Resolving=false;Changed?.Invoke();}}
 }
 public async Task Calculate()
 {
  if(Calculating)return;
  var current=version;Error=null;Calculating=true;Changed?.Invoke();
  var request=QueueApiClient.Copy(Draft);
  try{var value=await api.Calculate(request,CancellationToken.None);if(current==version){Calculation=value;CalculationConfiguration=request;Stale=false;Tab="Overview";}}
  catch(HttpRequestException e){Error=e.Message;}
  finally{Calculating=false;Changed?.Invoke();}
 }
 public void EnsureDistributionChoices()
 {
  foreach(var pair in new[]{(Input:Draft.Arrival,Arrival:true),(Input:Draft.Service,Arrival:false)})
  {
   var choices=CourseDistributionPolicy.Allowed(Draft.SetupMode,Draft.Model,pair.Arrival);
   if(!choices.Contains(pair.Input.Distribution))ChangeDistribution(pair.Input,choices[0]);
  }
 }
 /// <summary>Keeps the mean/rate, clears parameters that belong to the old distribution.</summary>
 public static void ChangeDistribution(ProcessInputDto p,DistributionKind distribution)
 {
  p.Distribution=distribution;p.Minimum=null;p.Maximum=null;p.Shape=null;p.Scale=null;
  p.Variance=null;p.StandardDeviation=null;p.Cv=null;p.CvSquared=null;
 }
 public void Dispose(){resolveCancel?.Cancel();resolveCancel?.Dispose();}
}
