namespace QueueSimulator.Tests;
public class MixedDistributionTests
{
 private static CalculationResponse Calc(ResolveRequest r){var res=new ConfigurationValidator().Resolve(r);Assert.True(res.CalculationReady,string.Join(" ",res.Issues.Select(i=>i.Message).Concat(res.MissingAlternatives)));return new QueueCalculator().Calculate(res);}
 [Fact]public void PoissonMm1MatchesExponentialMm1()
 {
  var poisson=CalculatorTests.Fixture();poisson.Arrival.Distribution=DistributionKind.Poisson;poisson.Service.Distribution=DistributionKind.Poisson;
  Assert.Equal(Calc(CalculatorTests.Fixture()).Metrics,Calc(poisson).Metrics);
 }
 [Fact]public void PoissonResolvesSpreadLikeExponential()
 {
  var issues=new List<ValidationIssueDto>();var r=new ParameterResolver().Resolve(new(){Distribution=DistributionKind.Poisson,Rate=new(6,TimeUnit.Hour)},"arrival",issues);
  Assert.Empty(issues);Assert.Equal(600,r.Mean!.Value,8);Assert.Equal(600,r.StandardDeviation!.Value,8);Assert.Equal(1,r.CvSquared);
 }
 [Fact]public void ModelWiseMg1AcceptsPoissonArrivalAndUniformService()
 {
  var c=Calc(new(){Model=QueueModel.MG1,Arrival=new(){Distribution=DistributionKind.Poisson,Mean=new(10)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(4),Maximum=new(8)}});
  // Var(S) = (8-4)^2/12 = 4/3 min^2; lambda = 0.1/min; rho = 0.6 -> Lq = (0.36 + 0.01*4/3)/0.8
  Assert.Equal((0.36+0.01*4.0/3)/0.8,c.Metrics.Lq!.Value,10);
 }
 [Fact]public void Mm1RejectsUniformServiceWithHelpfulMessage()
 {
  var r=new ConfigurationValidator().Resolve(new(){Model=QueueModel.MM1,Arrival=new(){Mean=new(10)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(4),Maximum=new(8)}});
  Assert.False(r.CalculationReady);Assert.Contains(r.Issues,i=>i.Path=="service.distribution"&&i.Message.Contains("M/G/1"));
 }
 private static ProcessInputDto P(DistributionKind d,double mean)=>d switch
 {
  DistributionKind.Uniform=>new(){Distribution=d,Minimum=new(mean-2),Maximum=new(mean+2)},
  DistributionKind.Gamma=>new(){Distribution=d,Mean=new(mean),Variance=new(4)},
  DistributionKind.Normal=>new(){Distribution=d,Mean=new(mean),StandardDeviation=new(1)},
  _=>new(){Distribution=d,Mean=new(mean)}
 };
 [Theory]
 [InlineData(DistributionKind.Uniform,DistributionKind.Normal,QueueModel.GG1)]
 [InlineData(DistributionKind.Gamma,DistributionKind.Uniform,QueueModel.GG1)]
 [InlineData(DistributionKind.Poisson,DistributionKind.Normal,QueueModel.MG1)]
 [InlineData(DistributionKind.Exponential,DistributionKind.Gamma,QueueModel.MG1)]
 [InlineData(DistributionKind.Exponential,DistributionKind.Poisson,QueueModel.MM1)]
 public void DistributionModeDetectsTheCourseModel(DistributionKind arrival,DistributionKind service,QueueModel expected)
 {
  var c=Calc(new(){SetupMode=SetupMode.DistributionWise,Arrival=P(arrival,10),Service=P(service,6)});
  Assert.Equal(expected,c.Resolution.Model);Assert.Equal(.6,c.Metrics.Rho!.Value,10);
 }
 [Theory][InlineData(DistributionKind.Uniform)][InlineData(DistributionKind.Gamma)][InlineData(DistributionKind.Normal)]
 public void DistributionModeRejectsGeneralArrivalsWithExponentialService(DistributionKind arrival)
 {
  var r=new ConfigurationValidator().Resolve(new(){SetupMode=SetupMode.DistributionWise,Arrival=P(arrival,10),Service=P(DistributionKind.Exponential,6)});
  Assert.False(r.CalculationReady);Assert.Contains(r.Issues,i=>i.Path=="service.distribution"&&i.Message.Contains("G/M/1"));
 }
 [Fact]public void PolicyChoices()
 {
  Assert.Equal(CourseDistributionPolicy.Markovian,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MM1,true));
  Assert.Equal(CourseDistributionPolicy.Markovian,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MM1,false));
  Assert.Equal(CourseDistributionPolicy.Markovian,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MG1,true));
  Assert.Equal(CourseDistributionPolicy.General,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MG1,false));
  Assert.Equal(CourseDistributionPolicy.General,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.GG1,true));
  Assert.Equal(CourseDistributionPolicy.General,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.GG1,false));
  Assert.Equal(CourseDistributionPolicy.All,CourseDistributionPolicy.Allowed(SetupMode.DistributionWise,QueueModel.MM1,false));
  Assert.Equal([DistributionKind.Exponential],CourseDistributionPolicy.Markovian);
  Assert.DoesNotContain(DistributionKind.Exponential,CourseDistributionPolicy.General);
 }
 [Fact]public void Mg1RejectsExponentialService()
 {
  var r=new ConfigurationValidator().Resolve(new(){Model=QueueModel.MG1,Arrival=new(){Mean=new(10)},Service=new(){Distribution=DistributionKind.Exponential,Mean=new(6)}});
  Assert.False(r.CalculationReady);Assert.Contains(r.Issues,i=>i.Path=="service.distribution");
 }
 [Fact]public void Mg1RejectsGeneralArrivals()
 {
  var r=new ConfigurationValidator().Resolve(new(){Model=QueueModel.MG1,Arrival=new(){Distribution=DistributionKind.Uniform,Minimum=new(8),Maximum=new(12)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(4),Maximum=new(8)}});
  Assert.False(r.CalculationReady);Assert.Contains(r.Issues,i=>i.Path=="arrival.distribution");
 }
}
