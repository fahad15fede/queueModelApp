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
 public async Task Initialize(){try{await api.Options();}catch(HttpRequestException){Error=QueueApiClient.Offline;}await InputsChanged();}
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
   if(!choices.Contains(pair.Input.Distribution))SetDistribution(pair.Arrival,choices[0]);
  }
 }

 // ---------- Uniform / Gamma: parameters (a, b or k, θ) or mean and spread ----------
 public ParameterEntry ArrivalEntry {get;private set;}
 public ParameterEntry ServiceEntry {get;private set;}
 public ParameterEntry Entry(bool arrival)=>arrival?ArrivalEntry:ServiceEntry;
 private ProcessInputDto Input(bool arrival)=>arrival?Draft.Arrival:Draft.Service;
 private void SetEntry(bool arrival,ParameterEntry entry){if(arrival)ArrivalEntry=entry;else ServiceEntry=entry;}
 public static bool UsesParameters(DistributionKind d)=>d is DistributionKind.Uniform or DistributionKind.Gamma;
 public async Task SelectDistribution(bool arrival,DistributionKind distribution){SetDistribution(arrival,distribution);await InputsChanged();}
 /// <summary>
 /// Changes the distribution and keeps the same average: Uniform starts as a = mean/2, b = 3·mean/2 and Gamma as
 /// k = 2, θ = mean/2 (both shown as parameters). Going back to a mean-based distribution keeps (a + b)/2 or kθ as the mean.
 /// </summary>
 public void SetDistribution(bool arrival,DistributionKind distribution)
 {
  var p=Input(arrival);var mean=MeanOf(p);
  ChangeDistribution(p,distribution);
  if(UsesParameters(distribution))
  {
   SetEntry(arrival,ParameterEntry.Parameters);p.Mean=null;p.Rate=null;
   if(mean is {Value:>0} m)
   {
    if(distribution==DistributionKind.Uniform){p.Minimum=new(m.Value/2,m.Unit);p.Maximum=new(m.Value*1.5,m.Unit);}
    else{p.Shape=2;p.Scale=new(m.Value/2,m.Unit);}
   }
  }
  else if(p.Mean==null&&p.Rate==null&&mean!=null)SetMean(p,Basis(arrival),mean);
 }
 /// <summary>Switches how a Uniform/Gamma process is entered and converts what was typed, so the meaning stays the same.</summary>
 public async Task ChangeEntry(bool arrival,ParameterEntry entry)
 {
  if(Entry(arrival)==entry)return;
  var p=Input(arrival);var resolved=arrival?Resolution?.Arrival:Resolution?.Service;
  if(resolved?.Distribution!=p.Distribution)resolved=null;
  if(entry==ParameterEntry.MeanAndSpread)
  {
   var mean=MeanOf(p);
   if(p.Distribution==DistributionKind.Uniform&&p.Minimum is {} a&&p.Maximum is {} b)
   {
    // Variance (b − a)²/12 is exact for whole a and b (36/12 = 3), so switching back gives a and b exactly.
    var variance=Math.Round(Math.Pow(In(b,a.Unit)-a.Value,2)/12,6);
    if(variance>0)p.Variance=new(variance,a.Unit);
   }
   p.Minimum=null;p.Maximum=null;p.Scale=null; // Gamma keeps k as its spread value
   if(mean!=null)SetMean(p,Basis(arrival),mean);
  }
  else
  {
   var unit=p.Mean?.Unit??p.Rate?.Unit??p.StandardDeviation?.Unit??TimeUnit.Minute;
   // Rounded to 4 decimals so float noise (2.9999999997) does not show in the boxes.
   QuantityInputDto? Q(double? canonical)=>canonical is {} v&&double.IsFinite(v)?new(Math.Round(TimeFormat.FromCanonical(v,unit),4),unit):null;
   if(p.Distribution==DistributionKind.Uniform){p.Minimum=Q(resolved?.Minimum);p.Maximum=Q(resolved?.Maximum);}
   else{p.Shape=resolved?.Shape is {} k&&double.IsFinite(k)?Math.Round(k,4):p.Shape;p.Scale=Q(resolved?.Scale);}
   p.Mean=null;p.Rate=null;p.Variance=null;p.StandardDeviation=null;p.Cv=null;p.CvSquared=null;
  }
  SetEntry(arrival,entry);
  await InputsChanged();
 }
 /// <summary>The mean time the user gave, directly or through the rate, a and b, or k and θ.</summary>
 private static QuantityInputDto? MeanOf(ProcessInputDto p)
 {
  if(p.Mean is {Value:>0} m)return m;
  if(p.Rate is {Value:>0} r)return new(1/r.Value,r.Unit);
  if(p.Distribution==DistributionKind.Uniform&&p.Minimum is {} a&&p.Maximum is {} b)return new((a.Value+In(b,a.Unit))/2,a.Unit);
  if(p.Distribution==DistributionKind.Gamma&&p.Shape is double k&&k>0&&p.Scale is {} t)return new(k*t.Value,t.Unit);
  return null;
 }
 private static double In(QuantityInputDto q,TimeUnit unit)=>q.Value*TimeFormat.Factor(q.Unit)/TimeFormat.Factor(unit);
 private static void SetMean(ProcessInputDto p,PrimaryInputBasis basis,QuantityInputDto mean)
 {
  if(basis==PrimaryInputBasis.Rates){p.Rate=new(1/mean.Value,mean.Unit);p.Mean=null;}else{p.Mean=mean;p.Rate=null;}
 }
 /// <summary>Keeps the mean/rate, clears parameters that belong to the old distribution.</summary>
 public static void ChangeDistribution(ProcessInputDto p,DistributionKind distribution)
 {
  p.Distribution=distribution;p.Minimum=null;p.Maximum=null;p.Shape=null;p.Scale=null;
  p.Variance=null;p.StandardDeviation=null;p.Cv=null;p.CvSquared=null;
 }
 public void Dispose(){resolveCancel?.Cancel();resolveCancel?.Dispose();}
}
