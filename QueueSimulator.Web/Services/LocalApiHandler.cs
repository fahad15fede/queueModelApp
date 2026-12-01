using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using QueueSimulator.Contracts;
using QueueSimulator.Core;
using QueueSimulator.Core.Simulation;

namespace QueueSimulator.Web.Services;

/// <summary>
/// Answers the app's "api/..." requests inside the browser, so the website needs no server
/// (this is what lets it run on GitHub Pages). It does the same as the API project:
///   GET  api/options    – models, distributions and units
///   POST api/resolve    – works out missing values
///   POST api/calculate  – applies the queue formula
///   POST api/simulate   – runs the simulation
/// </summary>
public sealed class LocalApiHandler : HttpMessageHandler
{
    private readonly ConfigurationValidator validator = new ConfigurationValidator();
    private readonly QueueCalculator calculator = new QueueCalculator();
    private readonly SimulationEngine engine = new SimulationEngine();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string path = request.RequestUri!.AbsolutePath;
        string body = "";
        if (request.Content != null)
        {
            body = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        try
        {
            if (path.EndsWith("/api/options"))
            {
                return Reply(HttpStatusCode.OK, Options());
            }
            if (path.EndsWith("/api/resolve"))
            {
                return Resolve(body);
            }
            if (path.EndsWith("/api/calculate"))
            {
                return Calculate(body);
            }
            if (path.EndsWith("/api/simulate"))
            {
                return Simulate(body);
            }
        }
        catch (JsonException)
        {
            return Reply(HttpStatusCode.BadRequest, OneIssue("The request could not be read."));
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static OptionsResponse Options()
    {
        string[] models = Enum.GetNames<QueueModel>();
        string[] distributions = CourseDistributionPolicy.All.Select(d => d.ToString()).ToArray();
        string[] units = Enum.GetNames<TimeUnit>();
        string[] fields = { "mean", "rate", "variance", "standardDeviation", "cv", "cvSquared", "minimum", "maximum", "shape", "scale" };
        return new OptionsResponse(models, distributions, units, fields);
    }

    private HttpResponseMessage Resolve(string body)
    {
        ResolveRequest? request = JsonSerializer.Deserialize<ResolveRequest>(body, QueueApiClient.Json);
        if (request == null || request.Arrival == null || request.Service == null)
        {
            return Reply(HttpStatusCode.BadRequest, OneIssue("Arrival and service are required."));
        }
        return Reply(HttpStatusCode.OK, validator.Resolve(request));
    }

    private HttpResponseMessage Calculate(string body)
    {
        CalculateRequest? request = JsonSerializer.Deserialize<CalculateRequest>(body, QueueApiClient.Json);
        if (request == null || request.Arrival == null || request.Service == null)
        {
            return Reply(HttpStatusCode.BadRequest, OneIssue("Arrival and service are required."));
        }

        ResolutionResponse resolution = validator.Resolve(request);
        if (!resolution.CalculationReady)
        {
            return Reply(HttpStatusCode.UnprocessableEntity, new ValidationErrorResponse(resolution.Issues, resolution.MissingAlternatives));
        }

        try
        {
            return Reply(HttpStatusCode.OK, calculator.Calculate(resolution));
        }
        catch (ArithmeticException e)
        {
            var issues = new List<ValidationIssueDto> { new ValidationIssueDto("request", e.Message) };
            return Reply(HttpStatusCode.UnprocessableEntity, new ValidationErrorResponse(issues, new List<string>()));
        }
    }

    private HttpResponseMessage Simulate(string body)
    {
        SimulationRequest? request = JsonSerializer.Deserialize<SimulationRequest>(body, QueueApiClient.Json);
        if (request == null)
        {
            return Reply(HttpStatusCode.BadRequest, OneIssue("A simulation request is required."));
        }
        return Reply(HttpStatusCode.OK, engine.Run(request));
    }

    private static ValidationIssueDto[] OneIssue(string message)
    {
        return new[] { new ValidationIssueDto("request", message) };
    }

    /// <summary>A response with the value written as JSON, exactly as the API would send it.</summary>
    private static HttpResponseMessage Reply(HttpStatusCode status, object value)
    {
        var response = new HttpResponseMessage(status);
        response.Content = JsonContent.Create(value, value.GetType(), options: QueueApiClient.Json);
        return response;
    }
}
