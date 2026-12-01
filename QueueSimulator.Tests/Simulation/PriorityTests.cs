namespace QueueSimulator.Tests;
/// <summary>Preemptive priority (1 = highest, preemptive resume), checked against hand-worked tables.</summary>
public class PriorityTests
{
 /// <summary>
 /// One server. C1 (priority 3, service 5) starts at 0. C2 (priority 1) arrives at 2 and stops C1, who has 3 left.
 /// C3 (priority 2) arrives at 3 and waits. C2 ends at 5; C3 (higher than C1) runs 5–7; C1 resumes 7–10.
 /// </summary>
 [Fact]public void SingleServerPreemptionByHand()
 {
  var r=SimulationEngine.FromTimes([0,2,1],[5,3,2],1,priorities:[3,1,2]);
  Assert.Equal(new double[]{0,2,5},r.Rows.Select(x=>x.Start));      // first start
  Assert.Equal(new double[]{10,5,7},r.Rows.Select(x=>x.End));
  Assert.Equal(new double[]{10,3,4},r.Rows.Select(x=>x.Turnaround));
  Assert.Equal(new double[]{5,0,2},r.Rows.Select(x=>x.Wait));         // wait = turnaround − service
  Assert.Equal(new double[]{0,0,2},r.Rows.Select(x=>x.Response));     // response = first start − arrival
  Assert.Equal(new[]{1,0,0},r.Rows.Select(x=>x.Preemptions));
  Assert.Equal(new[]{(1,0.0,2.0,true),(2,2,5,false),(3,5,7,false),(1,7,10,false)},r.Segments.Select(s=>(s.Customer,s.Start,s.End,s.Preempted)));
  Assert.Equal(10,r.Servers[0].BusyTime);Assert.Equal(3,r.Servers[0].Customers);
  // One customer of each priority.
  Assert.Equal(new[]{(1,0.0),(2,2.0),(3,5.0)},r.PriorityGroups!.Select(g=>(g.Priority,g.AverageWait)));
  Assert.Equal(1,r.PriorityGroups![2].Preempted);
 }
 [Fact]public void WithoutPrioritiesTheSameCustomersAreServedInOrder()
 {
  var r=SimulationEngine.FromTimes([0,2,1],[5,3,2],1);
  Assert.Equal(new double[]{0,5,8},r.Rows.Select(x=>x.Start));Assert.Equal(new double[]{5,8,10},r.Rows.Select(x=>x.End));
  Assert.Null(r.PriorityGroups);Assert.All(r.Rows,x=>Assert.Equal(0,x.Priority));
 }
 [Fact]public void EqualPrioritiesNeverPreempt()
 {
  var fcfs=SimulationEngine.FromTimes([0,2,1],[5,3,2],1);var same=SimulationEngine.FromTimes([0,2,1],[5,3,2],1,priorities:[2,2,2]);
  Assert.Equal(fcfs.Rows.Select(x=>x.End),same.Rows.Select(x=>x.End));Assert.All(same.Rows,x=>Assert.Equal(0,x.Preemptions));
 }
 /// <summary>
 /// Two servers. C1 (p2) → S1 at 0, C2 (p3) → S2 at 1. C3 (p1) arrives at 2: both busy, so the lowest priority (C2 on S2)
 /// is stopped with 9 left. C4 (p3) arrives at 3 and cannot preempt anyone. At 6 S2 frees: C2 and C4 are both p3,
 /// C2 arrived first and resumes 6–15. At 10 S1 frees and C4 runs 10–11.
 /// </summary>
 [Fact]public void TwoServersStopTheLowestPriority()
 {
  var r=SimulationEngine.FromTimes([0,1,1,1],[10,10,4,1],2,priorities:[2,3,1,3]);
  Assert.Equal(new double[]{0,1,2,10},r.Rows.Select(x=>x.Start));
  Assert.Equal(new double[]{10,15,6,11},r.Rows.Select(x=>x.End));
  Assert.Equal(new[]{1,2,2,1},r.Rows.Select(x=>x.Server));
  Assert.Equal(new double[]{0,4,0,7},r.Rows.Select(x=>x.Wait));
  Assert.Equal(new[]{0,1,0,0},r.Rows.Select(x=>x.Preemptions));
  Assert.Equal(new double[]{11,14},r.Servers.Select(s=>s.BusyTime)); // S1: C1 (10) + C4 (1); S2: C2 (1 + 9) + C3 (4)
 }
 /// <summary>
 /// At 4 C1 leaves and C3 (priority 1) arrives at the same moment. C2 (waiting since 1) must not count as started and
 /// stopped: C3 runs 4–5 and C2 runs 5–8 with no preemption.
 /// </summary>
 [Fact]public void ArrivalAtTheSameMomentAsADepartureIsNotAFakePreemption()
 {
  var r=SimulationEngine.FromTimes([0,1,3],[4,3,1],1,priorities:[2,3,1]);
  Assert.Equal(new double[]{0,5,4},r.Rows.Select(x=>x.Start));Assert.Equal(new double[]{4,8,5},r.Rows.Select(x=>x.End));
  Assert.Equal(new[]{0,0,0},r.Rows.Select(x=>x.Preemptions));Assert.Equal(new double[]{0,4,0},r.Rows.Select(x=>x.Response));
  Assert.Equal(3,r.Segments.Count);Assert.DoesNotContain(r.Segments,s=>s.End-s.Start<1e-9);
 }
 [Fact]public void AmongEqualLowPrioritiesTheLatestArrivalIsStopped()
 {
  var r=SimulationEngine.FromTimes([0,1,1],[10,10,2],2,priorities:[3,3,1]);
  Assert.Equal(new[]{0,1,0},r.Rows.Select(x=>x.Preemptions));Assert.Equal(2,r.Rows[2].Server);
 }

 [Theory][InlineData(.0,1)][InlineData(.3299,1)][InlineData(.3301,2)][InlineData(.6599,2)][InlineData(.6601,3)][InlineData(.9999,3)]
 public void RanRangesGiveThePriority(double r,int priority)=>Assert.Equal(priority,PriorityTable.Lookup(PriorityTable.Build([.33,.33,.34]),r));
 [Fact]public void PriorityTableShowsTheRanges()
 {
  var t=PriorityTable.Build([.2,.3,.5]);
  Assert.Equal(new[]{0,.2,.5},t.Select(x=>Math.Round(x.LookupFrom,10)));Assert.Equal(new[]{.2,.5,1},t.Select(x=>Math.Round(x.Cumulative,10)));
 }

 private static SimulationRequest Run(PriorityMode mode,int seed=3)=>new()
 {
  Model=QueueModel.MM1,Servers=1,CustomerMode=CustomerCountMode.Fixed,Customers=40,RoundTimes=true,RandomSeed=seed,
  Arrival=new(){Distribution=DistributionKind.Exponential,Mean=4},Service=new(){Distribution=DistributionKind.Exponential,Mean=3.5},
  Priority=new(){Mode=mode}
 };
 [Fact]public void RandomPrioritiesComeFromTheirOwnRanHash()
 {
  var r=new SimulationEngine().Run(Run(PriorityMode.Random));Assert.Empty(r.Issues);
  Assert.Equal(3,r.PriorityTable!.Count);
  Assert.All(r.Rows,x=>{Assert.Single(x.PriorityR!);Assert.Equal(PriorityTable.Lookup(r.PriorityTable,x.PriorityR![0]),x.Priority);});
  Assert.True(r.Rows.Select(x=>x.Priority).Distinct().Count()>1);
  Assert.Equal(r.Rows.Count,r.PriorityGroups!.Sum(g=>g.Customers));
  // Separate streams: the arrival and service times are the same as the run without priority, only the order of service changes.
  var plain=new SimulationEngine().Run(Run(PriorityMode.None));
  Assert.Equal(plain.Rows.Select(x=>x.Service),r.Rows.Select(x=>x.Service));Assert.Equal(plain.Rows.Select(x=>x.Arrival),r.Rows.Select(x=>x.Arrival));
  Assert.Equal(plain.Rows.Sum(x=>x.Service),r.Servers[0].BusyTime,8);
 }
 [Fact]public void GivenPrioritiesAreUsedInCustomerOrder()
 {
  var q=Run(PriorityMode.Given);q.Customers=4;q.Priority.Given=[3,1,2,1,2];
  var r=new SimulationEngine().Run(q);Assert.Empty(r.Issues);
  Assert.Equal(new[]{3,1,2,1},r.Rows.Select(x=>x.Priority));Assert.Null(r.PriorityTable);Assert.All(r.Rows,x=>Assert.Null(x.PriorityR));
  q.Priority.Given=[1,2];
  Assert.Contains(new SimulationEngine().Run(q).Issues,i=>i.Path=="priority.given");
 }
 [Theory][InlineData(new[]{.5,.4})][InlineData(new[]{1.0})][InlineData(new[]{-.1,1.1})]
 public void BadProbabilitiesAreReported(double[] p)
 {
  var q=Run(PriorityMode.Random);q.Priority.Probabilities=[..p];
  Assert.Contains(new SimulationEngine().Run(q).Issues,i=>i.Path=="priority.probabilities");
 }
 [Fact]public void BadGivenPrioritiesAreReported()
 {
  var q=Run(PriorityMode.Given);q.Priority.Given=[1,0,2];
  Assert.Contains(new SimulationEngine().Run(q).Issues,i=>i.Path=="priority.given");
 }
}
