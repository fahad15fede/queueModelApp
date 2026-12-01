namespace QueueSimulator.Contracts;

// ---------------------------------------------------------------------------
// What the simulator needs as input.
// All times are plain numbers in the chosen time unit (for example minutes).
// ---------------------------------------------------------------------------

/// <summary>The settings of one random process: the inter-arrival times or the service times.</summary>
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

    /// <summary>Gamma: the whole-number shape k.</summary>
    public int? Shape { get; set; }

    /// <summary>Gamma: the scale θ.</summary>
    public double? Scale { get; set; }
}

/// <summary>
/// Separate: arrivals, service and priorities each use their own list of random numbers.
/// Shared: one list; each customer takes its inter-arrival R, then its service R.
/// </summary>
public enum RandomStreamMode
{
    Separate,
    Shared
}

/// <summary>
/// Random: random numbers like a calculator's Ran# (4 decimals), new for every run.
/// Lcg: numbers from the Linear Congruential Generator.
/// </summary>
public enum RandomSourceMode
{
    Random,
    Lcg
}

/// <summary>
/// PoissonTable: one customer per row of the Poisson lookup table.
/// Fixed: the number of customers typed in.
/// UntilTime: customers keep arriving until the closing time.
/// </summary>
public enum CustomerCountMode
{
    PoissonTable,
    Fixed,
    UntilTime
}

/// <summary>
/// None: first come, first served.
/// Random: preemptive priority; each customer's priority comes from a random number and the priority table.
/// Given: preemptive priority; the priorities are typed in, in customer order.
/// </summary>
public enum PriorityMode
{
    None,
    Random,
    Given
}

/// <summary>Preemptive priority settings. Priority 1 is the highest.</summary>
public sealed class PrioritySettings
{
    public PriorityMode Mode { get; set; } = PriorityMode.None;

    /// <summary>Random mode: the probability of priority 1, 2, 3, … (they must add up to 1).</summary>
    public List<double> Probabilities { get; set; } = new List<double> { 0.33, 0.33, 0.34 };

    /// <summary>Given mode: the priority of customer 1, 2, 3, …</summary>
    public List<int> Given { get; set; } = new List<int>();

    /// <summary>LCG with separate lists: the seed of the priority random numbers.</summary>
    public long Seed { get; set; } = 5;
}

/// <summary>Everything the simulator needs for one run.</summary>
public sealed class SimulationRequest
{
    public QueueModel Model { get; set; } = QueueModel.MM1;

    /// <summary>Number of servers c.</summary>
    public int Servers { get; set; } = 1;

    public CustomerCountMode CustomerMode { get; set; } = CustomerCountMode.Fixed;

    /// <summary>Used when CustomerMode is Fixed.</summary>
    public int Customers { get; set; } = 8;

    /// <summary>Used when CustomerMode is UntilTime: no customer arrives after this time.</summary>
    public double CloseTime { get; set; } = 60;

    public TimeUnit Unit { get; set; } = TimeUnit.Minute;

    /// <summary>Round every inter-arrival and service time to a whole number.</summary>
    public bool RoundTimes { get; set; } = true;

    public SimulationProcessDto Arrival { get; set; } = new SimulationProcessDto { Distribution = DistributionKind.Poisson, Mean = 2.65 };

    public SimulationProcessDto Service { get; set; } = new SimulationProcessDto { Mean = 7.45 };

    public RandomSourceMode Source { get; set; } = RandomSourceMode.Random;

    /// <summary>Ran# mode: the run number. The same number gives the same table.</summary>
    public int RandomSeed { get; set; } = 1;

    /// <summary>LCG mode: a, b, m and the arrival seed.</summary>
    public LcgSettings Lcg { get; set; } = new LcgSettings();

    /// <summary>LCG mode: the seed of the service random numbers.</summary>
    public long ServiceSeed { get; set; } = 10;

    public RandomStreamMode Streams { get; set; } = RandomStreamMode.Separate;

    public PrioritySettings Priority { get; set; } = new PrioritySettings();
}
