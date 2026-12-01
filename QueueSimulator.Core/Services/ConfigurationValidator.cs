using QueueSimulator.Contracts;
namespace QueueSimulator.Core;
public sealed class ConfigurationValidator
{
 public const int MaxServers=QueueNames.MaxServers;
 public ResolutionResponse Resolve(ResolveRequest request)
 {
  var issues=new List<ValidationIssueDto>();
  if(!Enum.IsDefined(request.SetupMode)||!Enum.IsDefined(request.Model)||!Enum.IsDefined(request.OutputTimeUnit))issues.Add(new("request","Unknown mode, model, or output unit."));
  var resolver=new ParameterResolver();var arrival=resolver.Resolve(request.Arrival,"arrival",issues);var service=resolver.Resolve(request.Service,"service",issues);
  var model=request.SetupMode==SetupMode.DistributionWise?ModelClassifier.Classify(arrival.Distribution,service.Distribution):request.Model;
  if(request.SetupMode==SetupMode.ModelWise)
  {
   var name=ModelClassifier.Name(model,request.Servers);
   if(CourseDistributionPolicy.RequiredLetter(model,true)=='M'&&!CourseDistributionPolicy.IsMarkovian(arrival.Distribution))issues.Add(new("arrival.distribution",$"{name} needs Exponential inter-arrival times (M)."));
   if(CourseDistributionPolicy.RequiredLetter(model,true)=='G'&&CourseDistributionPolicy.IsMarkovian(arrival.Distribution))issues.Add(new("arrival.distribution",$"{name} needs a general (non-exponential) inter-arrival distribution (G). Choose M/M/1 or M/G/1 for Exponential arrivals."));
   if(CourseDistributionPolicy.RequiredLetter(model,false)=='M'&&!CourseDistributionPolicy.IsMarkovian(service.Distribution))issues.Add(new("service.distribution",$"{name} needs Exponential service times (M). Choose M/G/1 for a general service distribution."));
   if(CourseDistributionPolicy.RequiredLetter(model,false)=='G'&&CourseDistributionPolicy.IsMarkovian(service.Distribution))issues.Add(new("service.distribution",$"{name} needs a general (non-exponential) service distribution (G). Choose M/M/1 for Exponential service."));
  }
  else if(!CourseDistributionPolicy.IsMarkovian(arrival.Distribution)&&CourseDistributionPolicy.IsMarkovian(service.Distribution))
   issues.Add(new("service.distribution","General arrivals with Exponential service (G/M/1) is not supported. Use a general service distribution (G/G/1) or Exponential arrivals (M/M/1)."));
  var missing=new List<string>();
  // M/M/1 only needs means; M/G/1 needs the service variance; G/G/1 needs both variances (Ca², Cs²).
  AddMissing(arrival,"Arrival",model==QueueModel.GG1,missing);
  AddMissing(service,"Service",model!=QueueModel.MM1,missing);
  if(request.Servers<1||request.Servers>MaxServers)issues.Add(new("servers",$"The number of servers c must be a whole number from 1 to {MaxServers}."));
  return new(model,arrival,service,issues.Count==0&&missing.Count==0,issues,missing,"Second",request.Servers);
 }
 private static void AddMissing(ResolvedProcess p,string role,bool needsSpread,List<string> missing)
 {
  if(p.Mean is null)
  {
   var meanAlternatives=p.Distribution switch
   {
    DistributionKind.Gamma=>"provide k and θ, mean/rate + variance, or another sufficient Gamma pair",
    DistributionKind.Uniform=>"provide both bounds a/b, mean/rate, or one bound + variance",
    _=>"provide mean or rate"
   };
   missing.Add($"{role} ({p.Distribution}): {meanAlternatives}.");
  }
  if(needsSpread&&p.Variance is null)
  {
   var spreadAlternatives=p.Distribution switch
   {
    DistributionKind.Normal=>"provide variance (σ²) or standard deviation (σ)",
    DistributionKind.Gamma=>p.Mean.HasValue?"add variance, shape k or scale θ to your mean/rate":"provide k and θ or mean/rate + variance",
    DistributionKind.Uniform=>"provide bounds a/b, variance, SD, or the appropriate coefficient",
    _=>"provide variance or SD"
   };
   missing.Add($"{role} ({p.Distribution}): {spreadAlternatives}.");
  }
 }
}
public static class ModelClassifier
{
 public static QueueModel Classify(DistributionKind a,DistributionKind s)=>CourseDistributionPolicy.IsMarkovian(a)?(CourseDistributionPolicy.IsMarkovian(s)?QueueModel.MM1:QueueModel.MG1):QueueModel.GG1;
 /// <summary>Kendall name with the number of servers, e.g. M/M/1 or G/G/3.</summary>
 public static string Name(QueueModel m,int servers=1)=>QueueNames.Model(m,servers);
}
