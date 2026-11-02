using QueueSimulator.Contracts;
using QueueSimulator.Core;
namespace QueueSimulator.Api;
public static class QueueEndpoints
{
 private static IResult? Boundary(ResolveRequest r)=>r.Arrival==null||r.Service==null?Results.BadRequest(new[]{new ValidationIssueDto("request","Arrival and service are required.")}):null;
 public static void MapQueueEndpoints(this WebApplication app)
 {
  app.MapGet("/api/options",()=>new OptionsResponse(Enum.GetNames<QueueModel>(),CourseDistributionPolicy.All.Select(d=>d.ToString()).ToArray(),Enum.GetNames<TimeUnit>(),["mean","rate","variance","standardDeviation","cv","cvSquared","minimum","maximum","shape","scale"]));
  // Resolve: fill in every value that can be derived from the inputs (rate ↔ mean, SD ↔ variance, bounds, k/θ…).
  app.MapPost("/api/resolve",(ResolveRequest r,ConfigurationValidator v)=>Boundary(r)??Results.Ok(v.Resolve(r)));
  // Calculate: apply the M/M/1, M/G/1 or G/G/1 formula to the resolved values.
  app.MapPost("/api/calculate",(CalculateRequest r,ConfigurationValidator v,QueueCalculator calc)=>
  {
   if(Boundary(r) is { } boundary)return boundary;var resolution=v.Resolve(r);
   if(!resolution.CalculationReady)return Results.UnprocessableEntity(new ValidationErrorResponse(resolution.Issues,resolution.MissingAlternatives));
   try{return Results.Ok(calc.Calculate(resolution));}catch(ArithmeticException e){return Results.UnprocessableEntity(new ValidationErrorResponse([new("request",e.Message)],[]));}
  });
 }
}
