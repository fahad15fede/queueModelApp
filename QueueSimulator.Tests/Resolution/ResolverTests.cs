namespace QueueSimulator.Tests;
public class ResolverTests
{
 private static ResolvedProcess Resolve(ProcessInputDto p){var issues=new List<ValidationIssueDto>();var r=new ParameterResolver().Resolve(p,"p",issues);Assert.Empty(issues);return r;}
 [Fact]public void UniformBounds(){var r=Resolve(new(){Distribution=DistributionKind.Uniform,Minimum=new(2),Maximum=new(8)});Assert.Equal(300,r.Mean);Assert.Equal(10800,r.Variance);}
 [Fact]public void GammaShapeScale(){var r=Resolve(new(){Distribution=DistributionKind.Gamma,Shape=4,Scale=new(2)});Assert.Equal(480,r.Mean);Assert.Equal(57600,r.Variance);Assert.Equal(.25,r.CvSquared);}
 [Fact]public void GammaInverseMatches(){var r=Resolve(new(){Distribution=DistributionKind.Gamma,Mean=new(8),CvSquared=.25});Assert.Equal(4,r.Shape);Assert.Equal(120,r.Scale);}
 [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)]public void GammaSufficientPairs(int pair)
 {
  var p=new ProcessInputDto{Distribution=DistributionKind.Gamma};
  if(pair==0){p.Shape=4;p.Mean=new(8);}if(pair==1){p.Shape=4;p.Variance=new(16);}if(pair==2){p.Scale=new(2);p.Mean=new(8);}if(pair==3){p.Scale=new(2);p.Variance=new(16);}
  var r=Resolve(p);Assert.Equal(480,r.Mean!.Value,6);Assert.Equal(57600,r.Variance!.Value,6);
 }
 [Fact]public void ExponentialVarianceAlone(){var r=Resolve(new(){Variance=new(4)});Assert.Equal(120,r.Mean);}
 [Fact]public void UniformOneBoundAndVariance(){var r=Resolve(new(){Distribution=DistributionKind.Uniform,Minimum=new(2),Variance=new(3)});Assert.Equal(480,r.Maximum);}
 [Fact]public void ZeroSpreadDoesNotDetermineMean(){var r=Resolve(new(){Distribution=DistributionKind.Deterministic});Assert.Null(r.Mean);Assert.Equal(0,r.Variance);}
 [Fact]public void ConflictDoesNotOverwriteInput(){var issues=new List<ValidationIssueDto>();var r=new ParameterResolver().Resolve(new(){Distribution=DistributionKind.Uniform,Minimum=new(2),Maximum=new(8),Variance=new(5)},"service",issues);Assert.NotEmpty(issues);Assert.Equal(18000,r.Variance);Assert.Contains(issues,i=>i.Path.StartsWith("service."));}
 [Fact]public void NegativeInferredBoundIsRejected(){var issues=new List<ValidationIssueDto>();new ParameterResolver().Resolve(new(){Distribution=DistributionKind.Uniform,Mean=new(1),Variance=new(4)},"p",issues);Assert.Contains(issues,x=>x.Path=="p.min");}
 [Fact]public void ZeroGammaSpreadRejected(){var issues=new List<ValidationIssueDto>();new ParameterResolver().Resolve(new(){Distribution=DistributionKind.Gamma,Mean=new(3),Variance=new(0)},"p",issues);Assert.NotEmpty(issues);}
 [Fact]public void TinyDifferentValuesConflict(){var issues=new List<ValidationIssueDto>();new ParameterResolver().Resolve(new(){Mean=new(1e-7,TimeUnit.Second),StandardDeviation=new(2e-7,TimeUnit.Second)},"p",issues);Assert.NotEmpty(issues);}
 [Fact]public void MomentsCalculate(){var r=new ConfigurationValidator().Resolve(new(){SetupMode=SetupMode.DistributionWise,Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Moments,Mean=new(10),CvSquared=.2},Service=new(){Distribution=DistributionKind.Moments,Mean=new(6),CvSquared=.5}});Assert.True(r.CalculationReady);}
 [Fact]public void DistributionModeClassifiesMg1(){var r=new ConfigurationValidator().Resolve(new(){SetupMode=SetupMode.DistributionWise,Arrival=new(){Mean=new(10)},Service=new(){Distribution=DistributionKind.Deterministic,Mean=new(6)}});Assert.Equal(QueueModel.MG1,r.Model);}
 [Fact]public void ModelConstraintsEnforced(){var r=new ConfigurationValidator().Resolve(new(){Model=QueueModel.MM1,Arrival=new(){Distribution=DistributionKind.Deterministic,Mean=new(10)},Service=new(){Mean=new(6)}});Assert.False(r.CalculationReady);}
}
