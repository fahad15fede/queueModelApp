namespace QueueSimulator.Tests;
/// <summary>Checks against the hand-solved examples from class ("DES solved for MM1 Model" and the multi-server sheet).</summary>
public class ClassMethodTests
{
 // Times from the class example: λ = 2.65 (Poisson lookup) and μ = 7.45 (−μ ln Ran#), rounded to whole minutes.
 private static readonly double[] Ia=[0,6,3,4,2,3,5,5];
 private static readonly double[] Svc=[22,8,18,5,17,3,2,3];

 [Fact]public void PoissonTableMatchesTheNotes()
 {
  var t=PoissonTable.Build(2.65);
  // Cumulative probability column from the notes: 0.0707, 0.2579, 0.5060, 0.7251, 0.8703, 0.9472, 0.98…, 0.9941
  Assert.Equal(new[]{.0707,.2579,.5060,.7251,.8703,.9472,.9812,.9940},t.Take(8).Select(r=>Math.Round(r.Cumulative,4)).ToArray());
  // Lookup column = cumulative shifted down one row.
  Assert.Equal(0,t[0].LookupFrom);Assert.Equal(t[2].Cumulative,t[3].LookupFrom,12);
  // Rows continue until the cumulative probability reaches 0.9999: x = 0 … 11.
  Assert.Equal(12,t.Count);Assert.True(t[^1].Cumulative>=.9999);Assert.True(t[^2].Cumulative<.9999);
 }
 [Theory][InlineData(.05,0)][InlineData(.0707,1)][InlineData(.62,3)][InlineData(.99999,11)]
 public void LookupFindsTheRow(double r,int x)=>Assert.Equal(x,PoissonTable.Lookup(PoissonTable.Build(2.65),r).X);

 [Fact]public void SingleServerTableMatchesTheNotes()
 {
  var r=SimulationEngine.FromTimes(Ia,Svc,1);
  Assert.Equal(new double[]{0,6,9,13,15,18,23,28},r.Rows.Select(x=>x.Arrival));
  Assert.Equal(new double[]{0,22,30,48,53,70,73,75},r.Rows.Select(x=>x.Start));
  Assert.Equal(new double[]{22,30,48,53,70,73,75,78},r.Rows.Select(x=>x.End));
  Assert.Equal(new double[]{22,24,39,40,55,55,52,50},r.Rows.Select(x=>x.Turnaround));
  Assert.Equal(new double[]{0,16,21,35,38,52,50,47},r.Rows.Select(x=>x.Wait));
  Assert.Equal(42.125,r.Summary!.AverageTurnaround,10);Assert.Equal(32.375,r.Summary.AverageWait,10); // notes: 42 and 32
  Assert.Equal(78,r.TotalService);Assert.Equal(1,r.Servers[0].ShareOfService,10);                  // notes: 78/78 = 1.0
 }
 [Fact]public void TwoServerTableMatchesTheNotes()
 {
  var r=SimulationEngine.FromTimes(Ia,Svc,2);
  Assert.Equal(new[]{1,2,2,1,1,2,2,2},r.Rows.Select(x=>x.Server));
  Assert.Equal(new double[]{0,6,14,22,27,32,35,37},r.Rows.Select(x=>x.Start));
  Assert.Equal(new double[]{22,14,32,27,44,35,37,40},r.Rows.Select(x=>x.End));
  Assert.Equal(new double[]{22,8,23,14,29,17,14,12},r.Rows.Select(x=>x.Turnaround));
  Assert.Equal(new double[]{0,0,5,9,12,14,12,9},r.Rows.Select(x=>x.Wait));
  Assert.Equal(new double[]{0,0,5,9,12,14,12,9},r.Rows.Select(x=>x.Response));
  Assert.Equal(17.375,r.Summary!.AverageTurnaround,10);Assert.Equal(7.625,r.Summary.AverageWait,10);
  Assert.Equal(6.0/8,r.Summary.ProbabilityWait,10);                                                 // notes: 6/8
  Assert.Equal(44.0/78,r.Servers[0].ShareOfService,10);Assert.Equal(34.0/78,r.Servers[1].ShareOfService,10); // notes: 0.56 and 0.43
  Assert.Equal(44.0/44,r.Servers[0].Utilization,10);Assert.Equal(34.0/44,r.Servers[1].Utilization,10);       // standard: busy ÷ end time
 }

 private static SimulationRequest ClassRun(int seed=1)=>new()
 {
  Model=QueueModel.MM1,Servers=1,CustomerMode=CustomerCountMode.PoissonTable,RoundTimes=true,
  Arrival=new(){Distribution=DistributionKind.Poisson,Mean=2.65},Service=new(){Distribution=DistributionKind.Exponential,Mean=7.45},
  Source=RandomSourceMode.Random,RandomSeed=seed
 };
 [Fact]public void PoissonTableModeGivesOneCustomerPerRow()
 {
  var r=new SimulationEngine().Run(ClassRun());Assert.Empty(r.Issues);
  Assert.Equal(12,r.Rows.Count);Assert.Equal(12,r.PoissonTable!.Count);
  Assert.All(r.Rows,x=>{Assert.Equal(Math.Round(x.Service),x.Service);Assert.Equal(Math.Round(x.InterArrival),x.InterArrival);});
  // Each inter-arrival time is the table row its R falls in.
  Assert.All(r.Rows.Skip(1),x=>Assert.Equal(PoissonTable.Lookup(r.PoissonTable,x.ArrivalR[0]).X,x.InterArrival));
 }
 [Fact]public void RandomNumbersLookLikeRanHash()
 {
  var r=new SimulationEngine().Run(ClassRun());
  Assert.All(r.Rows.SelectMany(x=>x.ArrivalR.Concat(x.ServiceR)),v=>{Assert.InRange(v,0,.9999);Assert.Equal(Math.Round(v,4),v);});
  // Service = round(−7.45 × ln R)
  Assert.All(r.Rows,x=>Assert.Equal(Math.Round(-7.45*Math.Log(x.ServiceR[0]),MidpointRounding.AwayFromZero),x.Service));
 }
 [Fact]public void SameRunNumberSameTableNewRunNumberNewTable()
 {
  var a=new SimulationEngine().Run(ClassRun(5));var b=new SimulationEngine().Run(ClassRun(5));var c=new SimulationEngine().Run(ClassRun(6));
  Assert.Equal(a.Rows.Select(x=>x.Service),b.Rows.Select(x=>x.Service));
  Assert.NotEqual(a.Rows.Select(x=>x.ArrivalR.Concat(x.ServiceR).Sum()).Sum(),c.Rows.Select(x=>x.ArrivalR.Concat(x.ServiceR).Sum()).Sum());
 }
 [Fact]public void UntilClosingTimeGivesARandomNumberOfCustomers()
 {
  SimulationRequest Gg(int seed)=>new(){Model=QueueModel.GG1,CustomerMode=CustomerCountMode.UntilTime,CloseTime=60,RandomSeed=seed,
   Arrival=new(){Distribution=DistributionKind.Uniform,Minimum=2,Maximum=10},Service=new(){Distribution=DistributionKind.Uniform,Minimum=3,Maximum=7}};
  var counts=new HashSet<int>();
  for(var seed=1;seed<=20;seed++)
  {
   var r=new SimulationEngine().Run(Gg(seed));Assert.Empty(r.Issues);counts.Add(r.Rows.Count);
   Assert.All(r.Rows,x=>Assert.True(x.Arrival<=60));
  }
  Assert.True(counts.Count>1,"The number of customers should change between runs.");
 }
 [Fact]public void PoissonTableModeNeedsPoissonArrivals()
 {
  var q=ClassRun();q.Arrival.Distribution=DistributionKind.Exponential;
  Assert.Contains(new SimulationEngine().Run(q).Issues,i=>i.Path=="customerMode");
 }
 [Fact]public void MArrivalsMayUsePoissonOrExponentialButServiceOnlyExponential()
 {
  Assert.Equal(new[]{DistributionKind.Poisson,DistributionKind.Exponential},SimulationEngine.Allowed(QueueModel.MG1,true));
  Assert.Equal(new[]{DistributionKind.Exponential},SimulationEngine.Allowed(QueueModel.MM1,false));
  Assert.Equal(CourseDistributionPolicy.General,SimulationEngine.Allowed(QueueModel.GG1,true));
 }
}
