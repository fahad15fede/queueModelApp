using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QueueSimulator.Web.Components;
using QueueSimulator.Web.Services;
namespace QueueSimulator.Tests;
public class SimpleInterfaceTests
{
 private static async Task<string> Render<T>(Dictionary<string,object?> parameters) where T:IComponent
 {
  using var services=new ServiceCollection().AddLogging().BuildServiceProvider();await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
  return await renderer.Dispatcher.InvokeAsync(async ()=>{var root=await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));return root.ToHtmlString();});
 }
 [Fact]public async Task GanttChartShowsEveryServiceBoxAndTheIdleGaps()
 {
  // Class two-server example: S1 serves C1, C4, C5 (0–22, 22–27, 27–44); S2 is idle 0–6, then C2, C3, C6, C7, C8 until 40.
  var r=SimulationEngine.FromTimes([0,6,3,4,2,3,5,5],[22,8,18,5,17,3,2,3],2);
  var html=System.Net.WebUtility.HtmlDecode(await Render<GanttChart>(new(){{"Segments",r.Segments},{"Servers",2},{"EndTime",r.Summary!.EndTime}}));
  for(var c=1;c<=8;c++)Assert.Contains($">C{c}<",html);
  Assert.Contains("Server 1",html);Assert.Contains("Server 2",html);
  Assert.Contains("Idle 0 – 6",html);Assert.Contains("Idle 40 – 44",html);   // S2 waits for C2, and is idle after C8
  Assert.DoesNotContain(">Preempted<",html);
  var stopped=SimulationEngine.FromTimes([0,2,1],[5,3,2],1,priorities:[3,1,2]);
  var pre=System.Net.WebUtility.HtmlDecode(await Render<GanttChart>(new(){{"Segments",stopped.Segments},{"EndTime",10.0},{"Priorities",(IReadOnlyDictionary<int,int>)stopped.Rows.ToDictionary(x=>x.Customer,x=>x.Priority)}}));
  Assert.Contains("stopped by a higher priority",pre);Assert.Contains("Priority 1",pre);Assert.Contains(">Preempted<",pre);
  Assert.Equal(2,pre.Split(">C1<").Length-1);                                  // C1 is drawn twice: 0–2 and 7–10
 }
 [Theory][InlineData(true)][InlineData(false)]public void GgDropdownsOfferOnlyGeneralDistributions(bool arrival)=>Assert.Equal(CourseDistributionPolicy.General,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.GG1,arrival));
 [Fact]public void MgServiceDropdownExcludesExponential(){var choices=CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MG1,false);Assert.Contains(DistributionKind.Uniform,choices);Assert.DoesNotContain(DistributionKind.Exponential,choices);}
 [Theory][InlineData(true)][InlineData(false)]public void Mm1OffersOnlyExponential(bool arrival)=>Assert.Equal(new[]{DistributionKind.Exponential},CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MM1,arrival));
 [Fact]public void SelectedGgRejectsExponential()
 {
  var request=CalculatorTests.Fixture(QueueModel.GG1);var result=new ConfigurationValidator().Resolve(request);Assert.False(result.CalculationReady);
  Assert.Contains(result.Issues,i=>i.Path=="arrival.distribution");Assert.Contains(result.Issues,i=>i.Path=="service.distribution");
 }
 [Fact]public void NormalMeanAndSdResolveForTheoryOnly()
 {
  var result=new ConfigurationValidator().Resolve(new(){Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(10),StandardDeviation=new(2)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(6),StandardDeviation=new(1)}});
  Assert.True(result.CalculationReady);Assert.Equal(14400,result.Arrival.Variance);Assert.Equal(.04,result.Arrival.CvSquared!.Value,10);
 }
 [Theory][InlineData(DistributionKind.Exponential)][InlineData(DistributionKind.Poisson)]public async Task MarkovFormHasOnlyTheMeanOrRateInput(DistributionKind kind)
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=kind}},{"Arrival",true},{"Distributions",CourseDistributionPolicy.Markovian}});
  Assert.Equal(1,html.Split("type=\"number\"").Length-1);Assert.DoesNotContain("Standard deviation",html);Assert.DoesNotContain("Optional spread inputs",html);Assert.Contains("Exponential (M)",html);Assert.DoesNotContain("Poisson (M)",html);
 }
 // A clean input: the number and its unit, without a conversion line underneath.
 [Fact]public async Task QuantityFieldIsJustTheNumberAndUnit()
 {
  var html=await Render<QuantityField>(new(){{"Label","Mean"},{"Value",new QuantityInputDto(10,TimeUnit.Minute)}});
  Assert.Contains("value=\"10\"",html);Assert.Contains(">minutes<",html);Assert.DoesNotContain("600 s",html);
 }
 // Results use the chosen unit only (here hours): Wq = 9 min = 0.15 h, W = 15 min = 0.25 h.
 [Fact]public async Task ResultsShowTheChosenUnit()
 {
  var c=new QueueCalculator().Calculate(new ConfigurationValidator().Resolve(CalculatorTests.Fixture()));
  var html=await Render<ResultsPanel>(new(){{"Calculation",c},{"Unit",TimeUnit.Hour}});
  Assert.Contains(">0.15<",html);Assert.Contains(">0.25<",html);Assert.Contains("hours",html);Assert.DoesNotContain("540 s",html);Assert.DoesNotContain(">Idle<",html);
 }
 [Theory][InlineData(true,"Ca","Cs")][InlineData(false,"Cs","Ca")]public async Task UniformLabelsUseArrivalOrServiceCoefficient(bool arrival,string expected,string absent)
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Uniform}},{"Arrival",arrival},{"Entry",ParameterEntry.MeanAndSpread}});Assert.Contains(expected,html);Assert.DoesNotContain(absent,html);Assert.DoesNotContain("CV",html);
 }
 // Uniform and Gamma are usually given as a and b / k and θ: then there is no mean field, the mean is worked out.
 [Fact]public async Task UniformGivenAsAAndBHasNoMeanField()
 {
  var html=System.Net.WebUtility.HtmlDecode(await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Uniform}}}));
  Assert.Contains("Minimum a",html);Assert.Contains("Maximum b",html);Assert.Contains("Mean = …",html);Assert.DoesNotContain("Mean inter-arrival time",html);Assert.DoesNotContain("Mean service time",html);
  var byMean=System.Net.WebUtility.HtmlDecode(await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Uniform}},{"Entry",ParameterEntry.MeanAndSpread}}));
  Assert.Contains("Mean service time",byMean);Assert.Contains("Standard deviation",byMean);Assert.DoesNotContain("Minimum a",byMean);
 }
 [Fact]public async Task GammaGivenAsKAndThetaOrMeanAndSpread()
 {
  var html=System.Net.WebUtility.HtmlDecode(await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Gamma}}}));
  Assert.Contains("Shape k",html);Assert.Contains("Scale θ",html);Assert.Contains("Mean = …",html);Assert.DoesNotContain("Mean service time",html);Assert.DoesNotContain("Variance",html);
  var byMean=System.Net.WebUtility.HtmlDecode(await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Gamma}},{"Entry",ParameterEntry.MeanAndSpread}}));
  Assert.Contains("Mean service time",byMean);Assert.Contains("Shape k",byMean);Assert.Contains("Variance",byMean);Assert.DoesNotContain("Scale θ",byMean);
 }
 [Fact]public async Task NormalHasVarianceAndSdWithoutCoefficientClutter()
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Normal}}});Assert.Contains("Standard deviation",html);Assert.Contains("Variance",html);Assert.DoesNotContain("Minimum",html);Assert.DoesNotContain("Maximum",html);Assert.DoesNotContain("CV",html);Assert.DoesNotContain("Optional spread inputs",html);
 }
 [Fact]public void DistributionChangeClearsDisabledSpreadFields()
 {
  var p=new ProcessInputDto{Distribution=DistributionKind.Uniform,Variance=new(3),StandardDeviation=new(2),Cv=.2,CvSquared=.04};QueueState.ChangeDistribution(p,DistributionKind.Exponential);Assert.Null(p.Variance);Assert.Null(p.StandardDeviation);Assert.Null(p.Cv);Assert.Null(p.CvSquared);
 }
 [Fact]public void NormalMeanAndVarianceCalculateWithoutExplicitSd()
 {
  var request=new ResolveRequest{Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(10),Variance=new(4)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(6),Variance=new(1)}};
  var result=new ConfigurationValidator().Resolve(request);Assert.True(result.CalculationReady);Assert.Equal(120,result.Arrival.StandardDeviation);Assert.Equal(60,result.Service.StandardDeviation);
 }
 [Fact]public void ConflictingNormalVarianceAndSdAreRejectedWithInputUnits()
 {
  var issues=new List<ValidationIssueDto>();new ParameterResolver().Resolve(new(){Distribution=DistributionKind.Normal,Mean=new(10),Variance=new(4),StandardDeviation=new(3)},"arrival",issues);
  Assert.Contains(issues,i=>i.Path=="arrival.variance"&&i.Message.Contains("Minute²"));
 }
 [Fact]public void GammaMeanAndVarianceDetermineShapeAndScale()
 {
  var request=new ResolveRequest{Model=QueueModel.MG1,Arrival=new(){Mean=new(10)},Service=new(){Distribution=DistributionKind.Gamma,Mean=new(8),Variance=new(16)}};
  var result=new ConfigurationValidator().Resolve(request);Assert.True(result.CalculationReady);Assert.Equal(4,result.Service.Shape);Assert.Equal(120,result.Service.Scale);
 }
 [Fact]public void NormalMissingSpreadMessageMatchesVisibleFields()
 {
  var result=new ConfigurationValidator().Resolve(new(){Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(10)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(6),Variance=new(1)}});
  Assert.Contains(result.MissingAlternatives,m=>m.Contains("Normal")&&m.Contains("variance")&&m.Contains("standard deviation"));Assert.False(result.CalculationReady);
 }
 // a = 3, b = 9: the mean (a + b)/2 = 6 min and σ = (b − a)/√12 = 1.732 min appear under the fields, with no extra tables.
 [Fact]public async Task UniformShowsTheWorkedOutMean()
 {
  var input=new ProcessInputDto{Distribution=DistributionKind.Uniform,Minimum=new(3),Maximum=new(9)};var resolved=new ParameterResolver().Resolve(input,"service",[]);
  var html=System.Net.WebUtility.HtmlDecode(await Render<ProcessInputForm>(new(){{"Input",input},{"Resolved",resolved}}));
  Assert.Contains("Mean = 6 min · σ = 1.732 min",html);Assert.DoesNotContain("Resolved values",html);
 }
}
