namespace QueueSimulator.Tests;
/// <summary>Simulation vs theory: the formula column must equal the calculator, and a long run must come close to it.</summary>
public class TheoryComparisonTests
{
 private static SimulationRequest Mm1(TimeUnit unit=TimeUnit.Minute)=>new()
 {
  Model=QueueModel.MM1,Servers=1,CustomerMode=CustomerCountMode.Fixed,Customers=50,RoundTimes=false,Unit=unit,RandomSeed=11,
  Arrival=new(){Distribution=DistributionKind.Exponential,Mean=10},Service=new(){Distribution=DistributionKind.Exponential,Mean=6}
 };
 // The app no longer shows the comparison, but TheoryComparer is kept (and tested) so it can be switched on again.
 private static TheoryComparison Compare(SimulationRequest q){var e=new SimulationEngine();var r=e.Run(q);Assert.Empty(r.Issues);return TheoryComparer.Compare(q,r,e.Simulate)!;}

 /// <summary>λ = 1/10, μ = 1/6 per minute: ρ = 0.6, Lq = ρ²/(1−ρ) = 0.9, Wq = Lq/λ = 9, W = 9 + 6 = 15, L = λW = 1.5, P(wait) = ρ.</summary>
 [Fact]public void Mm1TheoryMatchesTheTextbook()
 {
  var c=Compare(Mm1());
  Assert.True(c.Stable);Assert.True(c.Exact);Assert.Equal("M/M/1 formula",c.Method);Assert.Equal(.6,c.Rho,10);
  var t=c.Theory!;Assert.Equal(9,t.Wq,8);Assert.Equal(15,t.W,8);Assert.Equal(.9,t.Lq,8);Assert.Equal(1.5,t.L,8);Assert.Equal(.6,t.Utilization,10);Assert.Equal(.6,t.ProbabilityWait!.Value,10);
 }
 [Fact]public void LongRunComesCloseToTheFormula()
 {
  var c=Compare(Mm1());
  Assert.Equal(TheoryComparer.Runs,c.LongRunRuns);Assert.Equal(TheoryComparer.Runs*TheoryComparer.LongRunCustomers,c.LongRun.Customers);
  Assert.InRange(c.LongRun.Utilization,.54,.66);           // ρ = 0.6
  Assert.InRange(c.LongRun.Wq,9*.7,9*1.3);                  // Wq = 9
  Assert.InRange(c.LongRun.ProbabilityWait,.5,.7);          // P(wait) = 0.6
  Assert.Equal(50,c.ThisRun.Customers);
 }
 [Fact]public void TimesAreInTheSimulationUnit()
 {
  var c=Compare(Mm1(TimeUnit.Hour));
  Assert.Equal(9,c.Theory!.Wq,8);Assert.Equal(15,c.Theory.W,8); // means of 10 h and 6 h give Wq = 9 h, not seconds
 }
 /// <summary>Class example: mean inter-arrival 2.65, mean service 7.45 → ρ = 7.45/2.65 = 2.81 ≥ 1, so there is no formula answer.</summary>
 [Fact]public void ClassExampleIsUnstableWithOneServer()
 {
  var c=Compare(new(){Model=QueueModel.MM1,Servers=1,CustomerMode=CustomerCountMode.PoissonTable,RandomSeed=3,
   Arrival=new(){Distribution=DistributionKind.Poisson,Mean=2.65},Service=new(){Distribution=DistributionKind.Exponential,Mean=7.45}});
  Assert.False(c.Stable);Assert.Null(c.Theory);Assert.Equal(7.45/2.65,c.Rho,8);
  Assert.Contains(c.Notes,n=>n.Contains("keeps growing"));Assert.Contains(c.Notes,n=>n.Contains("only 12 customers"));Assert.Contains(c.Notes,n=>n.Contains("Poisson-table"));
  Assert.True(c.LongRun.Wq>c.ThisRun.Wq);                  // more customers → longer waits when the queue never settles
 }
 [Fact]public void ClassExampleWithThreeServersIsStable()
 {
  var c=Compare(new(){Model=QueueModel.MM1,Servers=3,CustomerMode=CustomerCountMode.PoissonTable,RandomSeed=3,
   Arrival=new(){Distribution=DistributionKind.Poisson,Mean=2.65},Service=new(){Distribution=DistributionKind.Exponential,Mean=7.45}});
  Assert.True(c.Stable);Assert.Equal(7.45/(3*2.65),c.Rho,8);Assert.Equal("Erlang C (M/M/3)",c.Method);Assert.True(c.Exact);
  var mmc=MmcCalculator.Solve(3,7.45/2.65);
  Assert.Equal(mmc.Lq,c.Theory!.Lq,8);Assert.Equal(mmc.Lq*2.65,c.Theory.Wq,8);Assert.Equal(mmc.ProbabilityWait,c.Theory.ProbabilityWait!.Value,8);
 }
 /// <summary>
 /// Poisson-table gaps have variance λ, so Ca² = 1/λ (= 0.286 for λ = 3.5), not 1. Allen–Cunneen with that Ca²:
 /// Wq ≈ Wq(M/M/3) × (Ca² + Cs²)/2, and the long run of the table method lands close to it (not to the M formula).
 /// </summary>
 [Fact]public void PoissonTableIsComparedWithItsRealSpread()
 {
  var c=Compare(new(){Model=QueueModel.MM1,Servers=3,CustomerMode=CustomerCountMode.PoissonTable,RandomSeed=5,
   Arrival=new(){Distribution=DistributionKind.Poisson,Mean=3.5},Service=new(){Distribution=DistributionKind.Exponential,Mean=7.45}});
  Assert.Equal(1/3.5,c.TableCa2!.Value,10);
  var factor=(1/3.5+1)/2;
  Assert.Equal(c.Theory!.Wq*factor,c.TableSpreadTheory!.Wq,8);Assert.Equal(c.Theory.Lq*factor,c.TableSpreadTheory.Lq,8);
  Assert.Equal(c.TableSpreadTheory.Wq+7.45,c.TableSpreadTheory.W,8);
  Assert.InRange(c.LongRun.Wq,c.TableSpreadTheory.Wq*.8,c.TableSpreadTheory.Wq*1.2);   // close to the table-spread formula …
  Assert.True(c.LongRun.Wq<c.Theory.Wq*.8);                                              // … and clearly below the M formula
  Assert.DoesNotContain(c.Notes,n=>n.Contains("close to 1"));                             // ρ = 0.71
 }
 [Fact]public void ExponentialArrivalsHaveNoTableColumn()
 {
  var c=Compare(Mm1());Assert.Null(c.TableCa2);Assert.Null(c.TableSpreadTheory);
 }
 [Fact]public void HeavyTrafficIsExplained()
 {
  var c=Compare(new(){Model=QueueModel.MM1,Servers=3,CustomerMode=CustomerCountMode.PoissonTable,RandomSeed=3,
   Arrival=new(){Distribution=DistributionKind.Poisson,Mean=2.65},Service=new(){Distribution=DistributionKind.Exponential,Mean=7.45}});
  Assert.Contains(c.Notes,n=>n.Contains("close to 1"));                                   // ρ = 0.937
 }
 [Fact]public void GeneralModelsSayTheFormulaIsAnApproximation()
 {
  var c=Compare(new(){Model=QueueModel.GG1,CustomerMode=CustomerCountMode.UntilTime,CloseTime=60,RandomSeed=2,
   Arrival=new(){Distribution=DistributionKind.Uniform,Minimum=2,Maximum=10},Service=new(){Distribution=DistributionKind.Uniform,Minimum=3,Maximum=7}});
  Assert.False(c.Exact);Assert.Equal("G/G/1 approximation",c.Method);Assert.Equal(5.0/6,c.Rho,8);   // ρ = 5 / 6
  Assert.Equal(5,c.Theory!.W-c.Theory.Wq,8);                                                            // W − Wq = mean service (3+7)/2
  Assert.Null(c.Theory.ProbabilityWait);Assert.Contains(c.Notes,n=>n.Contains("approximation"));
 }
 [Fact]public void PriorityRunsWarnThatTheFormulaIsFirstComeFirstServed()
 {
  var q=Mm1();q.Priority=new(){Mode=PriorityMode.Random};
  Assert.Contains(Compare(q).Notes,n=>n.Contains("first come, first served"));
  Assert.DoesNotContain(Compare(Mm1()).Notes,n=>n.Contains("Priority"));
 }
}
