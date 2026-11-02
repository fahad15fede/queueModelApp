namespace QueueSimulator.Tests;
public class CalculatorTests
{
 public static ResolveRequest Fixture(QueueModel model=QueueModel.MM1)=>new(){Model=model,Arrival=new(){Rate=new(6,TimeUnit.Hour)},Service=new(){Rate=new(10,TimeUnit.Hour)}};
 [Fact]public void TextbookMm1(){var c=new QueueCalculator().Calculate(new ConfigurationValidator().Resolve(Fixture()));Assert.Equal(.6,c.Metrics.Rho!.Value,8);Assert.Equal(.9,c.Metrics.Lq!.Value,8);Assert.Equal(1.5,c.Metrics.L!.Value,8);Assert.Equal(540,c.Metrics.Wq!.Value,8);Assert.Equal(900,c.Metrics.W!.Value,8);}
 [Fact]public void Mg1ExponentialMatchesMm1(){Assert.Equal(Mm1Calculator.Lq(.6),Mg1Calculator.Lq(.6,1.0/600,360*360),10);}
 [Fact]public void CourseFormulaWithPoissonMatchesMg1(){Assert.Equal(Mg1Calculator.Lq(.8,.1,16),Gg1Calculator.Lq(.8,1,.25),10);}
 [Fact]public void UnstableTheoryUnavailable(){var req=Fixture();req.Service.Rate=new(5,TimeUnit.Hour);var c=new QueueCalculator().Calculate(new ConfigurationValidator().Resolve(req));Assert.False(c.Stable);Assert.Null(c.Metrics.Lq);Assert.Null(c.Metrics.IdleFraction);}
 [Fact]public void RequestedGgFormulaRetained(){var request=Fixture(QueueModel.GG1);request.Arrival.Distribution=DistributionKind.Normal;request.Arrival.StandardDeviation=new(10);request.Service.Distribution=DistributionKind.Normal;request.Service.StandardDeviation=new(6);var r=new ConfigurationValidator().Resolve(request);Assert.Equal("CourseGg1Approximation",new QueueCalculator().Calculate(r).MethodId);}
}
