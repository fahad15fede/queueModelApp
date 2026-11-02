using QueueSimulator.Contracts;
namespace QueueSimulator.Core;
public static class UnitConverter
{
 public static double Seconds(TimeUnit u)=>u switch {TimeUnit.Second=>1,TimeUnit.Minute=>60,TimeUnit.Hour=>3600,_=>throw new ArgumentOutOfRangeException(nameof(u))};
 public static double Normalize(QuantityInputDto q,int power=1)=>q.Value*Math.Pow(Seconds(q.Unit),power);
 public static double Display(double value,TimeUnit u,int power=1)=>value/Math.Pow(Seconds(u),power);
}
