namespace QueueSimulator.Contracts;

// Simulator inputs. Times are in the chosen unit (e.g. minutes).

/// <summary>Inter-arrival or service time settings.</summary>
public sealed class SimulationProcessDto
{
    /// <summary>Poisson (table lookup), Exponential, Uniform, Normal or Gamma.</summary>
    public DistributionKind Distribution { get; set; } = DistributionKind.Exponential;

    /// <summary>Poisson: λ. Exponential and Normal: the mean μ.</summary>
    public double? Mean { get; set; }

    /// <summary>Normal: σ.</summary>
    public double? StandardDeviation { get; set; }

    /// <summary>Uniform: a.</summary>
    public double? Minimum { get; set; }

    /// <summary>Uniform: b.</summary>
    public double? Maximum { get; set; }

    /// <summary>Gamma: shape k (a decimal k is rounded, keeping the same mean).</summary>
    public double? Shape { get; set; }

    /// <summary>Gamma: scale θ.</summary>
    public double? Scale { get; set; }
}

/// <summary>Separate or shared list of random numbers.</summary>
public enum RandomStreamMode
{
    Separate,
    Shared
}

/// <summary>Random = Ran# (4 decimals). Lcg = LCG numbers.</summary>
public enum RandomSourceMode
{
    Random,
    Lcg
}

/// <summary>Customers: one per Poisson table row, a fixed number, or until closing time.</summary>
public enum CustomerCountMode
{
    PoissonTable,
    Fixed,
    UntilTime
}

/// <summary>None = FCFS. Random or Given = preemptive priority.</summary>
public enum PriorityMode
{
    None,
    Random,
    Given
}

/// <summary>Priority settings (1 = highest).</summary>
public sealed class PrioritySettings
{
    public PriorityMode Mode { get; set; } = PriorityMode.None;

    /// <summary>Probability of each priority (sum = 1).</summary>
    public List<double> Probabilities { get; set; } = new List<double> { 0.33, 0.33, 0.34 };

    /// <summary>Typed priority of each customer.</summary>
    public List<int> Given { get; set; } = new List<int>();

    /// <summary>LCG seed for priorities.</summary>
    public long Seed { get; set; } = 5;
}

/// <summary>Everything needed for one run.</summary>
public sealed class SimulationRequest
{
    public QueueModel Model { get; set; } = QueueModel.MM1;

    /// <summary>Number of servers c.</summary>
    public int Servers { get; set; } = 1;

    public CustomerCountMode CustomerMode { get; set; } = CustomerCountMode.Fixed;

    /// <summary>Fixed number of customers.</summary>
    public int Customers { get; set; } = 8;

    /// <summary>Closing time.</summary>
    public double CloseTime { get; set; } = 60;

    public TimeUnit Unit { get; set; } = TimeUnit.Minute;

    /// <summary>Round times to whole numbers.</summary>
    public bool RoundTimes { get; set; } = true;

    public SimulationProcessDto Arrival { get; set; } = new SimulationProcessDto { Distribution = DistributionKind.Poisson, Mean = 2.65 };

    public SimulationProcessDto Service { get; set; } = new SimulationProcessDto { Mean = 7.45 };

    public RandomSourceMode Source { get; set; } = RandomSourceMode.Random;

    /// <summary>Run number (same number = same table).</summary>
    public int RandomSeed { get; set; } = 1;

    /// <summary>LCG a, b, m and arrival seed.</summary>
    public LcgSettings Lcg { get; set; } = new LcgSettings();

    /// <summary>LCG seed for service.</summary>
    public long ServiceSeed { get; set; } = 10;

    public RandomStreamMode Streams { get; set; } = RandomStreamMode.Separate;

    public PrioritySettings Priority { get; set; } = new PrioritySettings();
}
