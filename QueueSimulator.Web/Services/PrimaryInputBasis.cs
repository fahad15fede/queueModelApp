using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
public enum PrimaryInputBasis { MeanTimes, Rates }
/// <summary>
/// How a Uniform or Gamma process is given in the question.
/// Parameters: a and b (Uniform) or k and θ (Gamma); the mean is calculated from them.
/// MeanAndSpread: the mean (or rate) with a spread value (σ, σ², k, Ca…).
/// </summary>
public enum ParameterEntry { Parameters, MeanAndSpread }
public static class PrimaryInputSelection
{
 public static void Switch(ProcessInputDto input,PrimaryInputBasis basis)
 {
  if(basis==PrimaryInputBasis.Rates)
  {
   if(input.Mean is {Value: >0} mean)input.Rate=new(1/mean.Value,mean.Unit);
   input.Mean=null;
  }
  else
  {
   if(input.Rate is {Value: >0} rate)input.Mean=new(1/rate.Value,rate.Unit);
   input.Rate=null;
  }
 }
 public static void KeepSelected(ProcessInputDto input,PrimaryInputBasis basis)
 {
  if(basis==PrimaryInputBasis.MeanTimes)input.Rate=null;else input.Mean=null;
 }
}
