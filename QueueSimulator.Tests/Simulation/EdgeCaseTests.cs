namespace QueueSimulator.Tests;
/// <summary>Unusual inputs: each one gives a clear message or a sensible table, never a crash.</summary>
public class EdgeCaseTests
{
 private static SimulationRequest Basic()=>new()
 {
  Model=QueueModel.MM1,CustomerMode=CustomerCountMode.Fixed,Customers=8,RandomSeed=1,
  Arrival=new(){Distribution=DistributionKind.Exponential,Mean=4},Service=new(){Distribution=DistributionKind.Exponential,Mean=3}
 };
 private static SimulationResponse Run(SimulationRequest q)=>new SimulationEngine().Run(q);

 [Fact]public void HugeTimesAreRejected()
 {
  var q=Basic();q.Service.Mean=1e300;
  Assert.Contains(Run(q).Issues,i=>i.Path=="service.mean"&&i.Message.Contains("at most 1,000,000"));
  var g=new SimulationRequest{Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Uniform,Minimum=1,Maximum=2e6},Service=new(){Distribution=DistributionKind.Gamma,Shape=2,Scale=5e6}};
  var issues=Run(g).Issues;Assert.Contains(issues,i=>i.Path=="arrival.maximum");Assert.Contains(issues,i=>i.Path=="service.scale");
 }
 [Fact]public void UnknownOptionsGiveOneMessage()
 {
  var q=Basic();q.Model=(QueueModel)7;Assert.Single(Run(q).Issues);
  var u=Basic();u.Unit=(TimeUnit)9;Assert.Single(Run(u).Issues);
 }
 [Fact]public void OneCustomerWorks()
 {
  var q=Basic();q.Customers=1;var r=Run(q);
  Assert.Empty(r.Issues);Assert.Single(r.Rows);Assert.Equal(0,r.Rows[0].Wait);Assert.Null(r.Comparison); // the comparison is switched off in the app
 }
 [Fact]public void ClosingBeforeTheSecondArrivalLeavesOneCustomer()
 {
  var q=Basic();q.CustomerMode=CustomerCountMode.UntilTime;q.CloseTime=.01;q.RoundTimes=false;
  var r=Run(q);Assert.Empty(r.Issues);Assert.Single(r.Rows);
 }
 [Fact]public void ZeroLengthServicesAndGapsAreHandled()
 {
  // Rounding a mean of 0.1 gives mostly 0-minute services and gaps: nobody gets stuck and the table still balances.
  var q=Basic();q.Arrival.Mean=.1;q.Service.Mean=.1;q.Customers=50;var r=Run(q);
  Assert.Empty(r.Issues);Assert.Equal(50,r.Rows.Count);
  Assert.All(r.Rows,x=>{Assert.True(x.End>=x.Start);Assert.Equal(x.Turnaround,x.Wait+x.Service,9);});
 }
 [Fact]public void LargestRunWithPriorityAndManyServersWorks()
 {
  var q=Basic();q.Servers=SimulationEngine.MaxServers;q.Customers=SimulationEngine.MaxCustomers;q.Priority=new(){Mode=PriorityMode.Random};
  var r=Run(q);Assert.Empty(r.Issues);Assert.Equal(1000,r.Rows.Count);Assert.Equal(1000,r.PriorityGroups!.Sum(g=>g.Customers));
 }
 [Fact]public void UnstableLongRunStillFinishes()
 {
  var q=Basic();q.Arrival.Mean=1;q.Service.Mean=10;q.Customers=1000;var r=Run(q);
  Assert.Empty(r.Issues);var c=TheoryComparer.Compare(q,r,new SimulationEngine().Simulate)!;Assert.False(c.Stable);Assert.Null(c.Theory);Assert.Equal(10,c.Rho,8);
 }
 [Fact]public void CalculatorReportsSwappedUniformBoundsOnce()
 {
  var res=new ConfigurationValidator().Resolve(new ResolveRequest{Model=QueueModel.MG1,Arrival=new(){Mean=new(10)},Service=new(){Distribution=DistributionKind.Uniform,Minimum=new(9),Maximum=new(3)}});
  Assert.Equal("Service: minimum a must be less than maximum b.",Assert.Single(res.Issues).Message);Assert.False(res.CalculationReady);
 }
 [Fact]public void CalculatorExplainsAZeroMeanInPlainWords()
 {
  var res=new ConfigurationValidator().Resolve(new ResolveRequest{Model=QueueModel.MM1,Arrival=new(){Mean=new(0)},Service=new(){Mean=new(5)}});
  Assert.Contains(res.Issues,i=>i.Message=="Arrivals: the mean time must be greater than 0.");
  var neg=new ConfigurationValidator().Resolve(new ResolveRequest{Model=QueueModel.MG1,Arrival=new(){Mean=new(5)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(3),Variance=new(-1)}});
  Assert.Contains(neg.Issues,i=>i.Message.StartsWith("Service: the variance σ² must be 0 or more"));
 }
}
