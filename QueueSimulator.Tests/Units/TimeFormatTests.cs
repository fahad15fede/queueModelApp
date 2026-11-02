using QueueSimulator.Web.Services;
namespace QueueSimulator.Tests;
public class TimeFormatTests
{
 [Fact]public void DurationInEveryUnit()=>Assert.Equal("540 s = 9 min = 0.15 h",TimeFormat.All(540));
 [Fact]public void RateInEveryUnit()=>Assert.Equal("0.001667 /s = 0.1 /min = 6 /h",TimeFormat.All(6.0/3600,-1));
 [Fact]public void VarianceInEveryUnit()=>Assert.Equal("14400 s² = 4 min² = 0.001111 h²",TimeFormat.All(14400,2));
 [Fact]public void UnitlessStaysPlain()=>Assert.Equal("0.25",TimeFormat.All(.25,0));
 [Fact]public void MissingIsDash()=>Assert.Equal("—",TimeFormat.All(null));
 [Fact]public void RoundTrip()=>Assert.Equal(6,TimeFormat.FromCanonical(TimeFormat.ToCanonical(6,TimeUnit.Hour,-1),TimeUnit.Hour,-1),12);
}
