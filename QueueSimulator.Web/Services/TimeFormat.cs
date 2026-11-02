using System.Globalization;
using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
/// <summary>
/// Converts canonical values (seconds, seconds², customers/second) into any time unit for display.
/// Power 1 = a duration, 2 = a variance, -1 = a rate. Power 0 = unitless (ρ, Lq, k, Ca…).
/// </summary>
public static class TimeFormat
{
 public static readonly TimeUnit[] Units=[TimeUnit.Second,TimeUnit.Minute,TimeUnit.Hour];
 public static double Factor(TimeUnit u)=>u switch{TimeUnit.Second=>1,TimeUnit.Minute=>60,_=>3600};
 public static double FromCanonical(double canonical,TimeUnit u,int power=1)=>canonical/Math.Pow(Factor(u),power);
 public static double ToCanonical(double value,TimeUnit u,int power=1)=>value*Math.Pow(Factor(u),power);
 public static string Name(TimeUnit u)=>u switch{TimeUnit.Second=>"Seconds",TimeUnit.Minute=>"Minutes",_=>"Hours"};
 public static string Symbol(TimeUnit u,int power=1)
 {
  var s=u switch{TimeUnit.Second=>"s",TimeUnit.Minute=>"min",_=>"h"};
  return power switch{2=>s+"²",-1=>"/"+s,0=>"",_=>s};
 }
 /// <summary>About 4 significant figures, no exponent for everyday sizes.</summary>
 public static string Number(double? value)
 {
  if(value is not {} v||!double.IsFinite(v))return "—";
  if(v==0)return "0";
  var a=Math.Abs(v);
  if(a<1e-4||a>=1e9)return v.ToString("0.###E+0",CultureInfo.InvariantCulture);
  var decimals=Math.Clamp(3-(int)Math.Floor(Math.Log10(a)),0,10);
  return Math.Round(v,decimals).ToString("0.##########",CultureInfo.InvariantCulture);
 }
 /// <summary>"10 min"</summary>
 public static string In(double? canonical,TimeUnit u,int power=1)=>canonical is null?"—":$"{Number(FromCanonical(canonical.Value,u,power))} {Symbol(u,power)}".TrimEnd();
 /// <summary>"600 s = 10 min = 0.1667 h"</summary>
 public static string All(double? canonical,int power=1)=>canonical is null?"—":power==0?Number(canonical):string.Join(" = ",Units.Select(u=>In(canonical,u,power)));
}
/// <summary>One row of a seconds / minutes / hours table. Canonical is in seconds-based units.</summary>
public sealed record UnitRow(string Label,double? Canonical,int Power=1,string? Note=null);
