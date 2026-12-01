namespace QueueSimulator.Contracts;
public sealed record ValidationIssueDto(string Path, string Message, string Code = "invalid");
public sealed record DerivationStep(string Path, string Formula, double Value, bool Supplied = false);
public sealed record ResolvedProcess(DistributionKind Distribution, double? Mean, double? Rate,
 double? Variance, double? StandardDeviation, double? Cv, double? CvSquared,
 double? Minimum, double? Maximum, double? Shape, double? Scale,
 IReadOnlyList<DerivationStep> Steps);
public sealed record ResolutionResponse(QueueModel Model, ResolvedProcess Arrival, ResolvedProcess Service,
 bool CalculationReady, IReadOnlyList<ValidationIssueDto> Issues,
 IReadOnlyList<string> MissingAlternatives, string CanonicalTimeUnit = "Second", int Servers = 1);
public sealed record QueueMetrics(double? Rho, double? IdleFraction, double? Lq, double? L,
 double? Wq, double? W, double? Throughput = null,
 double? P0 = null, double? ProbabilityWait = null);
public sealed record CalculationResponse(ResolutionResponse Resolution, string MethodId,
 string MethodVersion, string Accuracy, bool Stable, QueueMetrics Metrics,
 IReadOnlyList<string> Assumptions, IReadOnlyList<string> Steps,
 string CanonicalTimeUnit = "Second");
public sealed record OptionsResponse(string[] Models, string[] Distributions, string[] Units, string[] Fields);
public sealed record ValidationErrorResponse(IReadOnlyList<ValidationIssueDto> Issues,IReadOnlyList<string> MissingAlternatives);
