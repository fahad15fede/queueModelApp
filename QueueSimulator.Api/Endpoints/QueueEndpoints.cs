using QueueSimulator.Contracts;
using QueueSimulator.Core;
using QueueSimulator.Core.Simulation;

namespace QueueSimulator.Api;

/// <summary>API endpoints: options, resolve (missing values), calculate (formulas), simulate.</summary>
public static class QueueEndpoints
{
    public static void MapQueueEndpoints(this WebApplication app)
    {
        app.MapGet("/api/options", GetOptions);
        app.MapPost("/api/resolve", Resolve);
        app.MapPost("/api/calculate", Calculate);
        app.MapPost("/api/simulate", Simulate);
    }

    private static OptionsResponse GetOptions()
    {
        string[] models = Enum.GetNames<QueueModel>();
        string[] distributions = CourseDistributionPolicy.All.Select(d => d.ToString()).ToArray();
        string[] units = Enum.GetNames<TimeUnit>();
        string[] fields = { "mean", "rate", "variance", "standardDeviation", "cv", "cvSquared", "minimum", "maximum", "shape", "scale" };
        return new OptionsResponse(models, distributions, units, fields);
    }

    private static IResult Resolve(ResolveRequest request, ConfigurationValidator validator)
    {
        if (request.Arrival == null || request.Service == null)
        {
            return MissingProcesses();
        }
        return Results.Ok(validator.Resolve(request));
    }

    private static IResult Calculate(CalculateRequest request, ConfigurationValidator validator, QueueCalculator calculator)
    {
        if (request.Arrival == null || request.Service == null)
        {
            return MissingProcesses();
        }

        ResolutionResponse resolution = validator.Resolve(request);
        if (!resolution.CalculationReady)
        {
            return Results.UnprocessableEntity(new ValidationErrorResponse(resolution.Issues, resolution.MissingAlternatives));
        }

        try
        {
            return Results.Ok(calculator.Calculate(resolution));
        }
        catch (ArithmeticException e)
        {
            var issues = new List<ValidationIssueDto> { new ValidationIssueDto("request", e.Message) };
            return Results.UnprocessableEntity(new ValidationErrorResponse(issues, new List<string>()));
        }
    }

    private static IResult Simulate(SimulationRequest request, SimulationEngine engine)
    {
        if (request == null)
        {
            var issues = new[] { new ValidationIssueDto("request", "A simulation request is required.") };
            return Results.BadRequest(issues);
        }
        return Results.Ok(engine.Run(request));
    }

    private static IResult MissingProcesses()
    {
        var issues = new[] { new ValidationIssueDto("request", "Arrival and service are required.") };
        return Results.BadRequest(issues);
    }
}
