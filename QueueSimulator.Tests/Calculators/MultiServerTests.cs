namespace QueueSimulator.Tests;
public class MultiServerTests
{
 private static CalculationResponse Calc(ResolveRequest r){var res=new ConfigurationValidator().Resolve(r);Assert.True(res.CalculationReady,string.Join(" ",res.Issues.Select(i=>i.Message).Concat(res.MissingAlternatives)));return new QueueCalculator().Calculate(res);}
 private static ResolveRequest Mm2()=>new(){Model=QueueModel.MM1,Servers=2,Arrival=new(){Rate=new(10,TimeUnit.Hour)},Service=new(){Rate=new(6,TimeUnit.Hour)}};

 [Fact]public void Mm2MatchesTheTextbookExample()
 {
  // λ = 10/h, μ = 6/h, c = 2: a = 5/3, ρ = 5/6, P0 = 1/11, Lq = 125/33.
  var c=Calc(Mm2());
  Assert.Equal(5.0/6,c.Metrics.Rho!.Value,10);Assert.Equal(1.0/11,c.Metrics.P0!.Value,10);Assert.Equal(125.0/33,c.Metrics.Lq!.Value,10);
  Assert.Equal(125.0/33/(10.0/3600),c.Metrics.Wq!.Value,6);Assert.Equal("MmcErlangC",c.MethodId);Assert.Equal("Exact under assumptions",c.Accuracy);
 }
 [Fact]public void ErlangCWithOneServerIsMm1()
 {
  var s=MmcCalculator.Solve(1,.6);Assert.Equal(Mm1Calculator.Lq(.6),s.Lq,12);Assert.Equal(.4,s.P0,12);Assert.Equal(.6,s.ProbabilityWait,12);
 }
 [Fact]public void OneServerKeepsTheOriginalFormulas()
 {
  var gg1=new ResolveRequest{Model=QueueModel.GG1,Servers=1,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(10),StandardDeviation=new(2)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(6),StandardDeviation=new(1)}};
  Assert.Equal("CourseGg1Approximation",Calc(gg1).MethodId);
  Assert.Equal("Mm1Exact",Calc(CalculatorTests.Fixture()).MethodId);
 }
 [Fact]public void Mg2UsesAllenCunneenWithCaSquaredOne()
 {
  var r=new ResolveRequest{Model=QueueModel.MG1,Servers=2,Arrival=new(){Rate=new(10,TimeUnit.Hour)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(8),Maximum=new(12)}};
  var c=Calc(r);var res=c.Resolution;var mmc=MmcCalculator.Solve(2,res.Arrival.Rate!.Value/res.Service.Rate!.Value);
  Assert.Equal(mmc.Lq*(1+res.Service.CvSquared!.Value)/2,c.Metrics.Lq!.Value,10);Assert.Equal("MgcAllenCunneen",c.MethodId);Assert.Equal("Approximate",c.Accuracy);Assert.Null(c.Metrics.P0);
 }
 [Fact]public void Gg3UsesAllenCunneen()
 {
  var r=new ResolveRequest{Model=QueueModel.GG1,Servers=3,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(4),StandardDeviation=new(2)},Service=new(){Distribution=DistributionKind.Gamma,Mean=new(10),Variance=new(25)}};
  var c=Calc(r);var res=c.Resolution;var mmc=MmcCalculator.Solve(3,res.Arrival.Rate!.Value/res.Service.Rate!.Value);
  Assert.Equal(mmc.Lq*(res.Arrival.CvSquared!.Value+res.Service.CvSquared!.Value)/2,c.Metrics.Lq!.Value,10);Assert.Equal("G/G/3",ModelClassifier.Name(QueueModel.GG1,3));
 }
 [Fact]public void MoreServersAllowAHeavierLoad()
 {
  // λ = 10/h, μ = 6/h is unstable with one server (ρ = 1.67) but stable with two.
  var one=Mm2();one.Servers=1;Assert.False(Calc(one).Stable);Assert.True(Calc(Mm2()).Stable);
 }
 [Theory][InlineData(0)][InlineData(101)]public void ServerCountIsValidated(int servers)
 {
  var r=Mm2();r.Servers=servers;var res=new ConfigurationValidator().Resolve(r);Assert.False(res.CalculationReady);Assert.Contains(res.Issues,i=>i.Path=="servers");
 }
 [Fact]public void RuleMessagesNameTheServerCount()
 {
  var r=new ResolveRequest{Model=QueueModel.MG1,Servers=3,Arrival=new(){Mean=new(10)},Service=new(){Mean=new(6)}};
  Assert.Contains(new ConfigurationValidator().Resolve(r).Issues,i=>i.Message.Contains("M/G/3"));
 }
}
