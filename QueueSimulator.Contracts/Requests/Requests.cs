namespace QueueSimulator.Contracts;
public sealed record QuantityInputDto(double Value, TimeUnit Unit = TimeUnit.Minute);
public sealed class ProcessInputDto
{
 public DistributionKind Distribution { get; set; } = DistributionKind.Exponential;
 public QuantityInputDto? Mean { get; set; }
 public QuantityInputDto? Rate { get; set; }
 public QuantityInputDto? Variance { get; set; }
 public QuantityInputDto? StandardDeviation { get; set; }
 public double? Cv { get; set; }
 public double? CvSquared { get; set; }
 public QuantityInputDto? Minimum { get; set; }
 public QuantityInputDto? Maximum { get; set; }
 public double? Shape { get; set; }
 public QuantityInputDto? Scale { get; set; }
}
public class ResolveRequest
{
 public SetupMode SetupMode { get; set; }
 public QueueModel Model { get; set; }
 /// <summary>Number of identical parallel servers c (1 = single server).</summary>
 public int Servers { get; set; } = 1;
 public ProcessInputDto Arrival { get; set; } = new();
 public ProcessInputDto Service { get; set; } = new();
 public TimeUnit OutputTimeUnit { get; set; } = TimeUnit.Minute;
}
public sealed class CalculateRequest : ResolveRequest { }
