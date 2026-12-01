namespace QueueSimulator.Tests;
public class SimulationEngineTests
{
 // Class LCG: m = 123, a = 5, b = 2.
 //   Arrival seed 73 → x = 121, 115, 85, 58, …  → R = 121/123, 115/123, 85/123, …
 //   Service seed 10 → x = 52, 16, 82, 43, …    → R = 52/123, 16/123, 82/123, 43/123, …
 private static SimulationRequest Mg(int servers,int customers=4)=>new()
 {
  Model=QueueModel.MG1,Servers=servers,Customers=customers,
  Arrival=new(){Distribution=DistributionKind.Exponential,Mean=10},
  Service=new(){Distribution=DistributionKind.Uniform,Minimum=4,Maximum=8},
  Lcg=new(){M=123,A=5,B=2,Seed=73},ServiceSeed=10,Streams=RandomStreamMode.Separate,
  Source=RandomSourceMode.Lcg,RoundTimes=false,CustomerMode=CustomerCountMode.Fixed
 };
 private static double Ia(long x)=>-10*Math.Log(x/123.0);
 private static double Svc(long x)=>4+4*(x/123.0);
 private static SimulationResponse Run(SimulationRequest r){var s=new SimulationEngine().Run(r);Assert.Empty(s.Issues);return s;}

 [Fact]public void RandomTimesFollowTheCourseMethod()
 {
  var rows=Run(Mg(1)).Rows;
  // Customer 1 arrives at 0; customer n uses the next arrival R: inter-arrival = −μ ln R, arrival = previous + inter-arrival.
  Assert.Equal(0,rows[0].InterArrival);Assert.Equal(0,rows[0].Arrival);Assert.Empty(rows[0].ArrivalR);
  Assert.Equal(Ia(121),rows[1].InterArrival,10);Assert.Equal(Ia(115),rows[2].InterArrival,10);Assert.Equal(Ia(85),rows[3].InterArrival,10);
  Assert.Equal(Ia(121)+Ia(115)+Ia(85),rows[3].Arrival,10);
  Assert.Equal(121/123.0,rows[1].ArrivalR[0],12);
  // Service: a + (b − a) R with its own stream.
  Assert.Equal(new[]{Svc(52),Svc(16),Svc(82),Svc(43)},rows.Select(r=>r.Service).ToArray());
 }
 [Fact]public void SingleServerTableMatchesTheHandCalculation()
 {
  var r=Run(Mg(1));var rows=r.Rows;
  double a2=Ia(121),a3=a2+Ia(115),a4=a3+Ia(85);
  double e1=Svc(52),e2=e1+Svc(16),e3=e2+Svc(82),e4=e3+Svc(43);
  Assert.Equal(new[]{0,e1,e2,e3},rows.Select(x=>x.Start).ToArray());
  Assert.Equal(new[]{e1,e2,e3,e4},rows.Select(x=>x.End).ToArray());
  Assert.Equal(new[]{0,e1-a2,e2-a3,e3-a4},rows.Select(x=>x.Wait).ToArray());
  Assert.Equal(new[]{e1,e2-a2,e3-a3,e4-a4},rows.Select(x=>x.Turnaround).ToArray());
  Assert.All(rows,x=>Assert.Equal(1,x.Server));
  Assert.Equal(e4,r.Summary!.EndTime,10);Assert.Equal(1,r.Summary.Utilization,10); // never idle after time 0
  Assert.Equal(rows.Sum(x=>x.Wait)/e4,r.Summary.AverageQueueLength,10);         // time-average Lq = total waiting / T
  Assert.Equal(3,r.Summary.MaxQueueLength);Assert.Equal(.75,r.Summary.ProbabilityWait,10);
 }
 [Fact]public void TwoServersShareOneQueue()
 {
  var rows=Run(Mg(2)).Rows;
  double a2=Ia(121),a3=a2+Ia(115),a4=a3+Ia(85);
  double s1=Svc(52),s2=Svc(16),s3=Svc(82),s4=Svc(43);
  // C1 → S1 at 0; C2 → idle S2 at its arrival; C3 waits for the first free server (S2 at a2 + s2); C4 waits for S1 (free at s1).
  Assert.Equal(new[]{1,2,2,1},rows.Select(x=>x.Server).ToArray());
  Assert.Equal(a2,rows[1].Start,10);Assert.Equal(0,rows[1].Wait,10);
  Assert.Equal(a2+s2,rows[2].Start,10);Assert.Equal(a2+s2-a3,rows[2].Wait,10);
  Assert.Equal(s1,rows[3].Start,10);Assert.Equal(s1-a4,rows[3].Wait,10);
  Assert.Equal(a2,rows[1].ServerIdle,10); // server 2 was idle from 0 until customer 2
 }
 [Fact]public void SharedStreamTakesArrivalThenServiceForEachCustomer()
 {
  var q=Mg(1);q.Streams=RandomStreamMode.Shared;var rows=Run(q).Rows;
  // One list 121, 115, 85, 58, 46: C1 service ← 121; C2 inter-arrival ← 115, service ← 85; C3 inter-arrival ← 58, …
  Assert.Equal(Svc(121),rows[0].Service,10);Assert.Equal(Ia(115),rows[1].InterArrival,10);Assert.Equal(Svc(85),rows[1].Service,10);Assert.Equal(Ia(58),rows[2].InterArrival,10);
 }
 [Fact]public void QueueLengthStepsAreRecorded()
 {
  var r=Run(Mg(1));
  Assert.Equal(0,r.QueueLength[0].Time);Assert.Equal(0,r.QueueLength[^1].Waiting);Assert.Equal(0,r.QueueLength[^1].InSystem);
  Assert.Equal(r.Summary!.EndTime,r.QueueLength[^1].Time,10);Assert.Equal(4,r.Segments.Count);
 }
 [Fact]public void ServerUtilizationsAddUp()
 {
  var r=Run(Mg(2,20));var total=r.Servers.Sum(s=>s.BusyTime);
  Assert.Equal(r.Rows.Sum(x=>x.Service),total,8);Assert.Equal(20,r.Servers.Sum(s=>s.Customers));
  Assert.Equal(total/(2*r.Summary!.EndTime),r.Summary.Utilization,10);
 }
 [Fact]public void RepeatingRandomNumbersAreReported()
 {
  Assert.Empty(Run(Mg(1,10)).Warnings);
  Assert.Contains(Run(Mg(1,30)).Warnings,w=>w.Contains("repeats every 20"));
 }
 [Fact]public void CourseRulesAreChecked()
 {
  var q=Mg(1);q.Service=new(){Distribution=DistributionKind.Exponential,Mean=6};
  Assert.Contains(new SimulationEngine().Run(q).Issues,i=>i.Path=="service.distribution");
  var bad=Mg(1);bad.Service.Maximum=2;
  Assert.Contains(new SimulationEngine().Run(bad).Issues,i=>i.Path=="service.maximum");
 }
 [Theory][InlineData(0,10)][InlineData(1,0)][InlineData(21,10)][InlineData(1,1001)]
 public void LimitsAreChecked(int servers,int customers)
 {
  Assert.NotEmpty(new SimulationEngine().Run(Mg(servers,customers)).Issues);
 }
}
