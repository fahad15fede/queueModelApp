using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QueueSimulator.Web.Components;
using QueueSimulator.Web.Services;
namespace QueueSimulator.Tests;
public class ChartTests
{
 private static async Task<string> Render<T>(Dictionary<string,object?> parameters) where T:IComponent
 {
  using var services=new ServiceCollection().AddLogging().BuildServiceProvider();await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
  return System.Net.WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async ()=>{var root=await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));return root.ToHtmlString();}));
 }
 [Theory][InlineData(52,4,20)][InlineData(9,4,2.5)][InlineData(1000,8,200)][InlineData(.6,4,.2)]
 public void NiceSteps(double range,int count,double step)=>Assert.Equal(step,ChartMath.NiceStep(range,count),10);
 [Fact]public void TicksReachTheTopOfTheData()
 {
  Assert.Equal(new double[]{0,20,40,60},ChartMath.Ticks(52));
  Assert.Equal(new double[]{0,2.5,5,7.5,10},ChartMath.Ticks(9));
 }
 [Fact]public void ColumnsHaveARoundedTopAndASquareBaseline()
 {
  var d=ChartMath.Column(10,20,50,100);
  Assert.StartsWith("M10 100V54Q10 50 14 50",d);Assert.EndsWith("V100Z",d);   // straight up from the baseline, 4px curve at the top
  Assert.Equal("",ChartMath.Column(10,20,100,100));                       // zero height draws nothing
 }

 private static readonly SimulationResponse ClassTwoServers=SimulationEngine.FromTimes([0,6,3,4,2,3,5,5],[22,8,18,5,17,3,2,3],2);
 [Fact]public async Task WaitColumnsOnePerCustomerWithTheAverage()
 {
  var data=ClassTwoServers.Rows.Select(x=>new ColumnDatum(x.Customer,[x.Wait])).ToList();
  var html=await Render<ColumnChart>(new(){{"Data",data},{"Series",(IReadOnlyList<ChartKey>)[new ChartKey("Waiting time","s1")]},{"Average",7.625},{"Label","waits"}});
  Assert.Equal(6,html.Split("class=\"bar s1\"").Length-1);                // customers 1 and 2 waited 0: no column drawn
  Assert.Contains("Average 7.63",html);
  Assert.DoesNotContain("chart-legend",html);                               // a single series needs no legend
  Assert.Equal(8,html.Split("class=\"hit\"").Length-1);                    // but every customer has a hover target
 }
 [Fact]public async Task TurnaroundStacksWaitingAndService()
 {
  var data=ClassTwoServers.Rows.Select(x=>new ColumnDatum(x.Customer,[x.Wait,x.Service])).ToList();
  var html=await Render<ColumnChart>(new(){{"Data",data},{"Series",(IReadOnlyList<ChartKey>)[new ChartKey("Waiting","s1"),new ChartKey("Service","s2")]},{"TotalName","Turnaround"}});
  Assert.Equal(8,html.Split("class=\"bar s2\"").Length-1);Assert.Equal(6,html.Split("class=\"bar s1\"").Length-1);
  Assert.Contains("chart-legend",html);Assert.Contains("Waiting",html);Assert.Contains("Service",html);
 }
 [Fact]public async Task QueueLengthIsAStepLineOverTime()
 {
  var r=ClassTwoServers;
  var series=(IReadOnlyList<StepSeries>)[new StepSeries("Waiting in queue","s1",r.QueueLength.Select(p=>(p.Time,(double)p.Waiting)).ToList()),new StepSeries("In system","s2",r.QueueLength.Select(p=>(p.Time,(double)p.InSystem)).ToList())];
  var html=await Render<StepChart>(new(){{"Series",series},{"XMax",r.Summary!.EndTime},{"Area",true},{"Average",r.Summary.AverageQueueLength},{"AverageLabel","Average Lq"}});
  Assert.Contains("class=\"step s1\"",html);Assert.Contains("class=\"step s2\"",html);Assert.Contains("class=\"area s1\"",html);
  Assert.Contains("Average Lq",html);Assert.Contains("In system",html);
  Assert.Equal(r.QueueLength.Select(p=>p.Time).Append(r.Summary.EndTime).Distinct().Count()-1,html.Split("class=\"hit\"").Length-1); // one hover interval per change
 }
}
