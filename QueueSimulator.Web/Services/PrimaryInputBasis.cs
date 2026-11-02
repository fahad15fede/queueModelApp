using QueueSimulator.Contracts;
namespace QueueSimulator.Web.Services;
public enum PrimaryInputBasis { MeanTimes, Rates }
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
