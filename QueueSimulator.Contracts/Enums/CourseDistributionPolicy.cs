namespace QueueSimulator.Contracts;
/// <summary>
/// Course rules for which distribution each queue model accepts (Kendall notation):
///   M = Markovian = Exponential times (a Poisson arrival process has Exponential inter-arrival times).
///   G = General   = any NON-exponential distribution (Uniform, Gamma, Normal).
/// M/M/1: Exponential arrivals and Exponential service.
/// M/G/1: Exponential arrivals and a general (non-exponential) service distribution.
/// G/G/1: general (non-exponential) arrivals and general (non-exponential) service.
/// Distribution-wise: pick both freely and the model is detected; G arrivals with M service (G/M/1)
/// is not supported and is rejected by the validator.
/// </summary>
public static class CourseDistributionPolicy
{
 public static readonly DistributionKind[] Markovian=[DistributionKind.Exponential];
 public static readonly DistributionKind[] General=[DistributionKind.Uniform,DistributionKind.Gamma,DistributionKind.Normal];
 public static readonly DistributionKind[] All=[DistributionKind.Exponential,DistributionKind.Uniform,DistributionKind.Gamma,DistributionKind.Normal];
 /// <summary>Poisson is still accepted from API callers and means the same as Exponential ("M").</summary>
 public static bool IsMarkovian(DistributionKind d)=>d is DistributionKind.Poisson or DistributionKind.Exponential;
 public static IReadOnlyList<DistributionKind> Allowed(SetupMode mode,QueueModel model,bool arrival)
 {
  if(mode==SetupMode.DistributionWise)return All;
  return model switch
  {
   QueueModel.MM1=>Markovian,
   QueueModel.MG1=>arrival?Markovian:General,
   _=>General
  };
 }
 /// <summary>Which letter the selected model needs for this process: 'M' or 'G'.</summary>
 public static char RequiredLetter(QueueModel model,bool arrival)=>model switch
 {
  QueueModel.MM1=>'M',
  QueueModel.MG1=>arrival?'M':'G',
  _=>'G'
 };
 public static string Label(DistributionKind d)=>d switch
 {
  DistributionKind.Poisson=>"Exponential (M)",
  DistributionKind.Exponential=>"Exponential (M)",
  DistributionKind.Uniform=>"Uniform (G)",
  DistributionKind.Gamma=>"Gamma (G)",
  DistributionKind.Normal=>"Normal (G)",
  _=>d.ToString()
 };
}
/// <summary>Shared limits and names used by the API and the web app.</summary>
public static class QueueNames
{
 public const int MaxServers=100;
 /// <summary>Kendall name with the number of servers, e.g. M/M/1 or G/G/3.</summary>
 public static string Model(QueueModel m,int servers=1)=>(m switch{QueueModel.MM1=>"M/M/",QueueModel.MG1=>"M/G/",_=>"G/G/"})+Math.Max(servers,1);
}
