using QueueSimulator.Contracts;
namespace QueueSimulator.Core;
public static class Mm1Calculator { public static double Lq(double rho)=>rho*rho/(1-rho); }
public static class Mg1Calculator { public static double Lq(double rho,double lambda,double variance)=>(rho*rho+lambda*lambda*variance)/(2*(1-rho)); }
public static class Gg1Calculator { public static double Lq(double rho,double ca2,double cs2)=>rho*rho*(1+cs2)*(ca2+rho*rho*cs2)/(2*(1-rho)*(1+rho*rho*cs2)); }
public sealed class QueueCalculator
{
 public CalculationResponse Calculate(ResolutionResponse r)
 {
  if(!r.CalculationReady)throw new ArgumentException("Configuration is not calculation-ready.");
  var lambda=r.Arrival.Rate!.Value;var mu=r.Service.Rate!.Value;var rho=lambda/mu;
  if(!double.IsFinite(rho)||rho<=0)throw new ArithmeticException("Utilization exceeds numerical range.");
  var stable=rho<1;
  var method=r.Model switch { QueueModel.MM1=>"Mm1Exact",QueueModel.MG1=>"Mg1PollaczekKhinchine",_=>"CourseGg1Approximation" };
  var formula=r.Model switch { QueueModel.MM1=>"Lq = ρ²/(1−ρ)",QueueModel.MG1=>"Lq = (ρ² + λ² Var(S))/(2(1−ρ))",_=>"Lq = ρ²(1+Cs²)(Ca²+ρ²Cs²)/[2(1−ρ)(1+ρ²Cs²)]" };
  double? lq=stable?r.Model switch { QueueModel.MM1=>Mm1Calculator.Lq(rho),QueueModel.MG1=>Mg1Calculator.Lq(rho,lambda,r.Service.Variance!.Value),_=>Gg1Calculator.Lq(rho,r.Arrival.CvSquared!.Value,r.Service.CvSquared!.Value) }:null;
  var wq=lq/lambda;var w=wq+r.Service.Mean;var l=lambda*w;
  if(new[]{lq,wq,w,l}.Any(x=>x.HasValue&&!double.IsFinite(x.Value)))throw new ArithmeticException("Parameters exceed the numerical range of this formula.");
  return new(r,method,"1.0",r.Model==QueueModel.GG1?"Approximate":"Exact under assumptions",stable,
   new(rho,stable?1-rho:null,lq,l,wq,w,stable?lambda:null),
   ["One FCFS server; unlimited waiting space; no abandonment.","IID durations and independent arrival/service processes.","Steady state requires 0 < ρ < 1.","G/G/1 uses the supplied course approximation."],
   ["λ = 1/E[A]; μ = 1/E[S]",$"ρ = λ/μ = {rho:G8}",formula,"Wq = Lq/λ; W = Wq + E[S]; L = λW",stable?"Idle fraction = 1−ρ":"ρ ≥ 1: steady-state averages unavailable"]);
 }
}
