using QueueSimulator.Contracts;
namespace QueueSimulator.Core.Simulation;
/// <summary>
/// Puts a simulation next to the queueing formula for the same inputs:
///   • This run: the averages of the table on screen.
///   • Long run: <see cref="Runs"/> runs of <see cref="LongRunCustomers"/> customers each (first come first served, new Ran#
///     numbers), averaged. With many customers the random ups and downs cancel out, so this is the fair comparison.
///   • Theory: the calculator's formula (M/M/1, Pollaczek–Khinchine, G/G/1, Erlang C or Allen–Cunneen).
/// Simulation inputs are means in the simulation's unit; the Poisson table's λ is the mean inter-arrival time, so the
/// formula sees exponential (M) arrivals with that mean.
/// </summary>
public static class TheoryComparer
{
 public const int LongRunCustomers=1000,Runs=5;
 private static readonly ConfigurationValidator Validator=new();
 private static readonly QueueCalculator Calculator=new();

 public static TheoryComparison? Compare(SimulationRequest q,SimulationResponse run,Func<SimulationRequest,SimulationResponse> simulate)
 {
  if(run.Summary is not {} s)return null;
  var thisRun=Averages(run.Rows.Count,s);
  var longRuns=Enumerable.Range(0,Runs).Select(i=>simulate(LongRunRequest(q,i))).Where(r=>r.Summary!=null).ToList();
  var longRun=longRuns.Count==0?thisRun:new SimulatedAverages(
   longRuns.Sum(r=>r.Rows.Count),
   longRuns.Average(r=>r.Summary!.AverageWait),longRuns.Average(r=>r.Summary!.AverageTurnaround),
   longRuns.Average(r=>r.Summary!.AverageQueueLength),longRuns.Average(r=>r.Summary!.AverageInSystem),
   longRuns.Average(r=>r.Summary!.Utilization),longRuns.Average(r=>r.Summary!.ProbabilityWait));

  var notes=new List<string>();
  CalculationResponse? calc=null;
  try
  {
   var resolution=Validator.Resolve(TheoryRequest(q));
   if(resolution.CalculationReady)calc=Calculator.Calculate(resolution);
   else notes.Add("The formula could not be applied to these inputs: "+string.Join(" ",resolution.Issues.Select(i=>i.Message)));
  }
  catch(ArithmeticException e){notes.Add("The formula could not be evaluated: "+e.Message);}
  var rho=calc?.Metrics.Rho??RhoFromMeans(q);
  var stable=rho<1;
  TheoryAverages? theory=null;
  if(calc is {Stable:true,Metrics:{Lq:{} lq,L:{} l,Wq:{} wq,W:{} w}} c)
  {
   var unit=UnitConverter.Seconds(q.Unit);
   theory=new(wq/unit,w/unit,lq,l,rho,c.Metrics.ProbabilityWait);
  }

  // Poisson-table gaps are whole numbers with variance λ, so Ca² = λ/λ² = 1/λ (less spread than exponential, where Ca² = 1).
  // Allen–Cunneen (or the G/G/1 formula) with that Ca² predicts what the table method really gives.
  double? tableCa2=null;TheoryAverages? tableTheory=null;
  if(q.Arrival.Distribution==DistributionKind.Poisson&&q.Arrival.Mean is double m&&m>0)
  {
   tableCa2=1/m;
   if(calc is {Stable:true}&&theory!=null)tableTheory=WithArrivalSpread(q.Servers,m,theory.W-theory.Wq,tableCa2.Value,calc.Resolution.Service.CvSquared??1);
  }

  // Why the numbers can differ: only the reasons that apply to this run.
  if(!stable)notes.Add($"ρ = {Math.Round(rho,3)} ≥ 1: customers arrive faster than the servers can serve them, so the queue keeps growing and the formulas have no answer. The longer the run, the larger the waits.");
  else if(rho>=.85)notes.Add($"ρ = {Math.Round(rho,3)} is close to 1: the queue swings a lot and settles very slowly, so runs that start with an empty queue usually show shorter waits than the formula, even with {LongRunCustomers:N0} customers.");
  if(run.Rows.Count<100)notes.Add($"This run has only {run.Rows.Count} customers, so its averages change a lot from run to run (press Run again). The long run ({Runs} × {LongRunCustomers:N0} customers) is the fair comparison.");
  if(tableCa2 is double ca2)notes.Add($"Poisson-table inter-arrival times are whole numbers 0, 1, 2 … with mean λ and variance λ, so Ca² = 1/λ = {Math.Round(ca2,3)}; exponential (M) gaps have Ca² = 1. Steadier arrivals mean shorter queues, so the M formula overstates the waits. The \"formula with the table's spread\" column puts Ca² = {Math.Round(ca2,3)} into {(q.Servers>1?"Allen–Cunneen":"the G/G/1 formula")} and is the fair comparison for this method.");
  if(q.RoundTimes)notes.Add("Times are rounded to whole numbers, which changes their spread a little.");
  if(calc is {Accuracy:not "Exact under assumptions"})notes.Add(q.Servers>1?"M/G/c and G/G/c use the Allen–Cunneen approximation, so even a very long run will not match it exactly.":"G/G/1 uses an approximation, so even a very long run will not match it exactly.");
  if(q.Arrival.Distribution==DistributionKind.Normal||q.Service.Distribution==DistributionKind.Normal)notes.Add("Negative Normal values are drawn again, which moves the mean up slightly when σ is large.");
  if(q.Priority.Mode!=PriorityMode.None)notes.Add("The formulas are for first come, first served. Priority changes who waits, so compare with Priority: None for a like-for-like check; the long run is first come, first served.");
  if(q.Source==RandomSourceMode.Lcg)notes.Add("The long run uses new Ran# numbers, because the LCG list would repeat over thousands of customers.");
  return new(rho,stable,MethodName(calc?.MethodId,q.Servers),calc?.Accuracy=="Exact under assumptions",thisRun,longRun,longRuns.Count,theory,notes,tableCa2,tableTheory);
 }
 /// <summary>
 /// The formula with the arrivals' real spread: Lq from the G/G/1 formula (c = 1) or Allen–Cunneen (c ≥ 2),
 /// then Wq = Lq × mean inter-arrival, W = Wq + mean service, L = W ÷ mean inter-arrival.
 /// </summary>
 public static TheoryAverages? WithArrivalSpread(int c,double meanInterArrival,double meanService,double ca2,double cs2)
 {
  var a=meanService/meanInterArrival;var rho=a/c;
  if(!(rho<1)||!(rho>0))return null;
  var lq=c==1?Gg1Calculator.Lq(rho,ca2,cs2):AllenCunneen.Lq(MmcCalculator.Solve(c,a).Lq,ca2,cs2);
  var wq=lq*meanInterArrival;var w=wq+meanService;
  return new(wq,w,lq,w/meanInterArrival,rho,null);
 }

 private static SimulatedAverages Averages(int customers,SimulationSummary s)=>new(customers,s.AverageWait,s.AverageTurnaround,s.AverageQueueLength,s.AverageInSystem,s.Utilization,s.ProbabilityWait);
 /// <summary>Same model and distributions; many customers, first come first served, new Ran# numbers for each run.</summary>
 private static SimulationRequest LongRunRequest(SimulationRequest q,int run)=>new()
 {
  Model=q.Model,Servers=q.Servers,Unit=q.Unit,RoundTimes=q.RoundTimes,Arrival=q.Arrival,Service=q.Service,
  CustomerMode=CustomerCountMode.Fixed,Customers=LongRunCustomers,
  Source=RandomSourceMode.Random,RandomSeed=unchecked(q.RandomSeed*7919+run*104_729+13),Streams=RandomStreamMode.Separate,
  Priority=new()
 };
 /// <summary>The calculator's input for the same process: the Poisson table becomes exponential (M) arrivals with mean λ.</summary>
 public static CalculateRequest TheoryRequest(SimulationRequest q)=>new()
 {
  SetupMode=SetupMode.ModelWise,Model=q.Model,Servers=q.Servers,OutputTimeUnit=q.Unit,
  Arrival=Input(q.Arrival,q.Unit),Service=Input(q.Service,q.Unit)
 };
 private static ProcessInputDto Input(SimulationProcessDto p,TimeUnit u)=>p.Distribution switch
 {
  DistributionKind.Uniform=>new(){Distribution=DistributionKind.Uniform,Minimum=new(p.Minimum??0,u),Maximum=new(p.Maximum??0,u)},
  DistributionKind.Normal=>new(){Distribution=DistributionKind.Normal,Mean=new(p.Mean??0,u),StandardDeviation=new(p.StandardDeviation??0,u)},
  DistributionKind.Gamma=>new(){Distribution=DistributionKind.Gamma,Shape=p.Shape,Scale=new(p.Scale??0,u)},
  _=>new(){Distribution=DistributionKind.Exponential,Mean=new(p.Mean??0,u)}
 };
 /// <summary>ρ = mean service ÷ (c × mean inter-arrival), used when the formula itself cannot be applied.</summary>
 private static double RhoFromMeans(SimulationRequest q)
 {
  static double Mean(SimulationProcessDto p)=>p.Distribution switch
  {
   DistributionKind.Uniform=>((p.Minimum??0)+(p.Maximum??0))/2,
   DistributionKind.Gamma=>(p.Shape??0)*(p.Scale??0),
   _=>p.Mean??0
  };
  var a=Mean(q.Arrival);return a>0?Mean(q.Service)/(Math.Max(q.Servers,1)*a):double.PositiveInfinity;
 }
 private static string MethodName(string? id,int c)=>id switch
 {
  "Mm1Exact"=>"M/M/1 formula",
  "Mg1PollaczekKhinchine"=>"Pollaczek–Khinchine (M/G/1)",
  "CourseGg1Approximation"=>"G/G/1 approximation",
  "MmcErlangC"=>$"Erlang C (M/M/{c})",
  "MgcAllenCunneen"=>$"Allen–Cunneen (M/G/{c})",
  "GgcAllenCunneen"=>$"Allen–Cunneen (G/G/{c})",
  _=>"No formula"
 };
}
