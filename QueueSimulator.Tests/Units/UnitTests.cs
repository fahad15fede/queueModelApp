namespace QueueSimulator.Tests;
public class UnitTests
{
 [Fact]public void VarianceUsesSquaredUnits()=>Assert.Equal(10800,UnitConverter.Normalize(new(3,TimeUnit.Minute),2));
 [Theory][InlineData(60,TimeUnit.Second)][InlineData(1,TimeUnit.Minute)][InlineData(1.0/60,TimeUnit.Hour)]public void EquivalentDurations(double v,TimeUnit u)=>Assert.Equal(60,UnitConverter.Normalize(new(v,u)),8);
 [Fact]public void RateUsesReciprocalUnit()=>Assert.Equal(6.0/3600,UnitConverter.Normalize(new(6,TimeUnit.Hour),-1),12);
}
