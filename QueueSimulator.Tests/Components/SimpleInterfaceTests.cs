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
 [Fact]public void GgDropdownOffersEveryDistribution()=>Assert.Equal(CourseDistributionPolicy.All,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.GG1,true));
 [Fact]public void MgServiceDropdownOffersEveryDistribution()=>Assert.Contains(DistributionKind.Uniform,CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MG1,false));
 [Fact]public void Mm1ArrivalOffersPoissonAndExponential()=>Assert.Equal(new[]{DistributionKind.Poisson,DistributionKind.Exponential},CourseDistributionPolicy.Allowed(SetupMode.ModelWise,QueueModel.MM1,true));
 [Fact]public void SelectedGgAcceptsExponential()
 {
  var request=CalculatorTests.Fixture(QueueModel.GG1);var result=new ConfigurationValidator().Resolve(request);Assert.True(result.CalculationReady);Assert.Empty(result.Issues);
 }
 [Fact]public void NormalMeanAndSdResolveForTheoryOnly()
 {
  var result=new ConfigurationValidator().Resolve(new(){Model=QueueModel.GG1,Arrival=new(){Distribution=DistributionKind.Normal,Mean=new(10),StandardDeviation=new(2)},Service=new(){Distribution=DistributionKind.Normal,Mean=new(6),StandardDeviation=new(1)}});
  Assert.True(result.CalculationReady);Assert.Equal(14400,result.Arrival.Variance);Assert.Equal(.04,result.Arrival.CvSquared!.Value,10);
 }
 [Theory][InlineData(DistributionKind.Exponential)][InlineData(DistributionKind.Poisson)]public async Task MarkovFormHasOnlyTheMeanOrRateInput(DistributionKind kind)
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=kind}},{"Arrival",true},{"MarkovOnly",true},{"Distributions",CourseDistributionPolicy.Markovian}});
  Assert.Equal(1,html.Split("type=\"number\"").Length-1);Assert.DoesNotContain("Standard deviation",html);Assert.DoesNotContain("Optional spread inputs",html);Assert.Contains("Poisson (M)",html);Assert.Contains("Exponential (M)",html);
 }
 [Fact]public async Task QuantityFieldShowsEveryUnit()
 {
  var html=await Render<QuantityField>(new(){{"Label","Mean"},{"Value",new QuantityInputDto(10,TimeUnit.Minute)}});Assert.Contains("600 s = 10 min = 0.1667 h",html);
 }
 [Fact]public async Task ResultsShowEveryUnit()
 {
  var c=new QueueCalculator().Calculate(new ConfigurationValidator().Resolve(CalculatorTests.Fixture()));
  var html=await Render<ResultsPanel>(new(){{"Calculation",c},{"Unit",TimeUnit.Hour}});
  Assert.Contains("540 s = 9 min = 0.15 h",html);Assert.Contains("Seconds",html);Assert.Contains("Minutes",html);Assert.Contains("Hours",html);Assert.Contains("6 /h",html);Assert.Contains("0.1 /min",html);
 }
 [Theory][InlineData(true,"Ca","Cs")][InlineData(false,"Cs","Ca")]public async Task UniformLabelsUseArrivalOrServiceCoefficient(bool arrival,string expected,string absent)
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Uniform}},{"Arrival",arrival}});Assert.Contains(expected,html);Assert.DoesNotContain(absent,html);Assert.DoesNotContain("CV",html);
 }
 [Fact]public async Task GammaHasShapeScaleAndVariance()
 {
  var html=await Render<ProcessInputForm>(new(){{"Input",new ProcessInputDto{Distribution=DistributionKind.Gamma}}});Assert.Contains("Shape k",html);Assert.Contains("Scale",html);Assert.Contains("Variance",html);Assert.DoesNotContain("Standard deviation",html);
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
 [Fact]public async Task ResolvedNormalSummaryShowsDerivedSpread()
 {
  var input=new ProcessInputDto{Distribution=DistributionKind.Normal,Mean=new(10),Variance=new(4)};var issues=new List<ValidationIssueDto>();var resolved=new ParameterResolver().Resolve(input,"arrival",issues);
  var html=await Render<ProcessInputForm>(new(){{"Input",input},{"Resolved",resolved},{"Arrival",true}});Assert.Contains("Resolved values",html);Assert.Contains("2 min",html);Assert.Contains("120 s",html);
 }
}
