using QueueSimulator.Contracts;
namespace QueueSimulator.Core;
public sealed class ConfigurationValidator
{
 public ResolutionResponse Resolve(ResolveRequest request)
 {
  var issues=new List<ValidationIssueDto>();
  if(!Enum.IsDefined(request.SetupMode)||!Enum.IsDefined(request.Model)||!Enum.IsDefined(request.OutputTimeUnit))issues.Add(new("request","Unknown mode, model, or output unit."));
  var resolver=new ParameterResolver();var arrival=resolver.Resolve(request.Arrival,"arrival",issues);var service=resolver.Resolve(request.Service,"service",issues);
  var model=request.SetupMode==SetupMode.DistributionWise?ModelClassifier.Classify(arrival.Distribution,service.Distribution):request.Model;
  if(request.SetupMode==SetupMode.ModelWise)
  {
   if((model is QueueModel.MM1 or QueueModel.MG1)&&!CourseDistributionPolicy.IsMarkovian(arrival.Distribution))issues.Add(new("arrival.distribution","This model needs Poisson arrivals (Exponential interarrival times)."));
   if(model==QueueModel.MM1&&!CourseDistributionPolicy.IsMarkovian(service.Distribution))issues.Add(new("service.distribution","M/M/1 needs Poisson/Exponential service. Pick M/G/1 for another service distribution."));
  }
  var missing=new List<string>();
  // M/M/1 only needs means; M/G/1 needs the service variance; G/G/1 needs both variances (Ca², Cs²).
  AddMissing(arrival,"Arrival",model==QueueModel.GG1,missing);
  AddMissing(service,"Service",model!=QueueModel.MM1,missing);
  return new(model,arrival,service,issues.Count==0&&missing.Count==0,issues,missing);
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
}
