namespace QueueSimulator.Tests;
public class RandomNumberTests
{
 /// <summary>A fixed list of random numbers, so formula results can be checked by hand.</summary>
 private sealed class FixedR(params double[] values) : IRandomSource
 {
  private int i;
  public double NextR()=>values[i++];
 }
 private static LcgSettings ClassExample=>new(){M=123,A=5,B=2,Seed=73};

 [Fact]public void LcgMatchesTheClassExample()
 {
  // From the class notes: m = 123, a = 5, b = 2, x0 = 73 gives 121, 115, 85, 58.
  var lcg=new LcgGenerator(ClassExample);
  var rows=Enumerable.Range(0,4).Select(_=>lcg.Next()).ToList();
  Assert.Equal(new long[]{121,115,85,58},rows.Select(r=>r.X));
  Assert.Equal(new long[]{367,607,577,427},rows.Select(r=>r.Product)); // a·x(i−1) + b before mod m
  Assert.Equal(new long[]{73,121,115,85},rows.Select(r=>r.Previous));
 }
 [Fact]public void RandomNumberIsXDividedByM()
 {
  var row=new LcgGenerator(ClassExample).Next();
  Assert.Equal(121.0/123,row.R,12);Assert.Equal(1,row.Index);
 }
 [Theory]
 [InlineData(1,5,2,73,"lcg.m")]
 [InlineData(123,0,2,73,"lcg.a")]
 [InlineData(123,123,2,73,"lcg.a")]
 [InlineData(123,5,-1,73,"lcg.b")]
 [InlineData(123,5,2,123,"lcg.seed")]
 public void InvalidConstantsAreRejected(long m,long a,long b,long seed,string path)
 {
  Assert.Contains(LcgGenerator.Validate(new(){M=m,A=a,B=b,Seed=seed}),i=>i.Path==path);
 }
 [Fact]public void PeriodIsTheCycleLength()
 {
  // x = (x + 1) mod 10 visits all 10 values: a full period.
  Assert.Equal(10,LcgGenerator.Period(new(){M=10,A=1,B=1,Seed=3}));
  // x = 5x mod 8 from 1: 1, 5, 1, ... has period 2.
  Assert.Equal(2,LcgGenerator.Period(new(){M=8,A=5,B=0,Seed=1}));
 }

 [Fact]public void ExponentialUsesMinusMeanLnR()
 {
  var v=VariateGenerator.Next(DistributionSpec.Exponential(10),new FixedR(.5));
  Assert.Equal(-10*Math.Log(.5),v.Value,12);Assert.Equal(new[]{.5},v.RandomNumbers);
 }
 [Fact]public void UniformUsesAPlusBMinusATimesR()
 {
  var v=VariateGenerator.Next(DistributionSpec.Uniform(4,8),new FixedR(.25));
  Assert.Equal(5,v.Value,12);Assert.Contains("4 + (8 − 4) × 0.25 = 5",v.Working);
 }
 [Fact]public void TheFormulaFollowsTheDistributionNotTheRole()
 {
  // The same Exponential formula is used whether the time is an inter-arrival or a service time.
  var arrival=VariateGenerator.Next(DistributionSpec.Exponential(6),new FixedR(.3));
  var service=VariateGenerator.Next(DistributionSpec.Exponential(6),new FixedR(.3));
  Assert.Equal(arrival.Value,service.Value);Assert.Equal(-6*Math.Log(.3),service.Value,12);
 }
 [Fact]public void NormalUsesBoxMuller()
 {
  var v=VariateGenerator.Next(DistributionSpec.Normal(10,2),new FixedR(.5,.125));
  Assert.Equal(10+2*Math.Sqrt(-2*Math.Log(.5))*Math.Cos(2*Math.PI*.125),v.Value,12);Assert.Equal(2,v.RandomNumbers.Count);
 }
 [Fact]public void NegativeNormalTimeIsDrawnAgain()
 {
  // R2 = 0.5 gives cos(π) = −1 → 1 − 2·1.177 < 0, so the next pair (0.5, 0) is used: 1 + 2·1.177 > 0.
  var v=VariateGenerator.Next(DistributionSpec.Normal(1,2),new FixedR(.5,.5,.5,0));
  Assert.True(v.Value>0);Assert.Equal(4,v.RandomNumbers.Count);Assert.Contains("negative",v.Working);
 }
 [Fact]public void GammaSumsKExponentials()
 {
  var v=VariateGenerator.Next(DistributionSpec.Gamma(3,2),new FixedR(.5,.4,.8));
  Assert.Equal(-2*Math.Log(.5*.4*.8),v.Value,12);Assert.Equal(3,v.RandomNumbers.Count);
 }
 [Fact]public void ZeroRandomNumberIsSkippedForLogarithms()
 {
  var v=VariateGenerator.Next(DistributionSpec.Exponential(10),new FixedR(0,.5));
  Assert.Equal(-10*Math.Log(.5),v.Value,12);
 }
 [Theory]
 [InlineData(DistributionKind.Exponential,0,0,0,0,0,0)]
 [InlineData(DistributionKind.Uniform,0,0,8,4,0,0)]
 [InlineData(DistributionKind.Normal,10,0,0,0,0,0)]
 [InlineData(DistributionKind.Gamma,0,0,0,0,0,2)]
 [InlineData(DistributionKind.Moments,10,0,0,0,0,0)]
 public void InvalidDistributionParametersAreRejected(DistributionKind kind,double mean,double sd,double min,double max,int k,double theta)
 {
  Assert.NotEmpty(VariateGenerator.Validate(new(kind,mean,sd,min,max,k,theta)));
 }

}
