namespace QueueSimulator.Contracts;
public static class CourseDistributionPolicy
{
 /// <summary>"M" (Markovian / memoryless) choices: a Poisson process or Exponential times.</summary>
 public static readonly DistributionKind[] Markovian=[DistributionKind.Poisson,DistributionKind.Exponential];
 public static readonly DistributionKind[] General=[DistributionKind.Uniform,DistributionKind.Gamma,DistributionKind.Normal];
 public static readonly DistributionKind[] All=[DistributionKind.Poisson,DistributionKind.Exponential,DistributionKind.Uniform,DistributionKind.Gamma,DistributionKind.Normal];
 public static bool IsMarkovian(DistributionKind d)=>d is DistributionKind.Poisson or DistributionKind.Exponential;
 /// <summary>
 /// Model-wise: M/M/1 = M arrivals + M service; M/G/1 = M arrivals + any service; G/G/1 = any + any.
 /// Distribution-wise: pick any arrival type and any service type; the model is detected.
 /// </summary>
 public static IReadOnlyList<DistributionKind> Allowed(SetupMode mode,QueueModel model,bool arrival)
 {
  if(mode==SetupMode.DistributionWise)return All;
  if(model==QueueModel.MM1||model==QueueModel.MG1&&arrival)return Markovian;
  return All;
 }
 public static string Label(DistributionKind d)=>d switch
 {
  DistributionKind.Poisson=>"Poisson (M)",
  DistributionKind.Exponential=>"Exponential (M)",
  _=>d.ToString()
 };
}
