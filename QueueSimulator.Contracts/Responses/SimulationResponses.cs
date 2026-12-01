namespace QueueSimulator.Contracts;

// ---------------------------------------------------------------------------
// What the simulator gives back.
// All times are in the chosen time unit.
// ---------------------------------------------------------------------------

/// <summary>
/// One row of the simulation table (one customer).
///   Turnaround = End − Arrival
///   Wait       = Turnaround − Service   (also counts the time spent stopped by a higher priority)
///   Response   = first Start − Arrival
///   ServerIdle = how long the server was idle just before this customer started
/// Server is the server that finished the customer. Priority is 0 when the run has no priorities.
/// </summary>
public sealed record SimulationRow(
    int Customer,
    IReadOnlyList<double> ArrivalR,   // random number(s) used for the inter-arrival time
    double InterArrival,
    double Arrival,
    IReadOnlyList<double> ServiceR,   // random number(s) used for the service time
    double Service,
    int Server,
    double Start,
    double End,
    double Wait,
    double Turnaround,
    double Response,
    double ServerIdle,
    int Priority = 0,
    IReadOnlyList<double>? PriorityR = null,
    int Preemptions = 0);

/// <summary>One continuous piece of service on one server (one box of the Gantt chart). Preempted = it ended because a higher priority arrived.</summary>
public sealed record ServiceSegment(
    int Customer,
    int Server,
    double Start,
    double End,
    bool Preempted = false);

/// <summary>The number of customers waiting, and in the whole system, from Time until the next point.</summary>
public sealed record QueueLengthPoint(
    double Time,
    int Waiting,
    int InSystem);

/// <summary>
/// One server's results.
///   Utilization    = busy time ÷ end time       (standard)
///   ShareOfService = busy time ÷ Σ service time (class version)
/// </summary>
public sealed record ServerSummary(
    int Server,
    int Customers,
    double BusyTime,
    double Utilization,
    double ShareOfService);

/// <summary>The averages of the whole run.</summary>
public sealed record SimulationSummary(
    double AverageInterArrival,
    double AverageService,
    double AverageWait,
    double AverageTurnaround,
    double AverageResponse,
    double AverageQueueLength,   // time-average number waiting (Lq)
    double AverageInSystem,      // time-average number in the system (L)
    int MaxQueueLength,
    double ProbabilityWait,      // share of customers who had to wait
    double Utilization,          // busy time of all servers ÷ (c × end time)
    double EndTime);

/// <summary>A row of the priority table: a random number in [LookupFrom, Cumulative) gives this priority.</summary>
public sealed record PriorityRow(
    int Priority,
    double Probability,
    double Cumulative,
    double LookupFrom);

/// <summary>The averages for the customers of one priority level.</summary>
public sealed record PriorityGroup(
    int Priority,
    int Customers,
    int Preempted,
    double AverageWait,
    double AverageTurnaround,
    double AverageResponse);

/// <summary>Averages measured from a simulation (used by TheoryComparer, which the app does not show).</summary>
public sealed record SimulatedAverages(
    int Customers,
    double Wq,
    double W,
    double Lq,
    double L,
    double Utilization,
    double ProbabilityWait);

/// <summary>The formula answers for the same inputs (used by TheoryComparer).</summary>
public sealed record TheoryAverages(
    double Wq,
    double W,
    double Lq,
    double L,
    double Utilization,
    double? ProbabilityWait);

/// <summary>Simulation vs theory (used by TheoryComparer, which the app does not show).</summary>
public sealed record TheoryComparison(
    double Rho,
    bool Stable,
    string Method,
    bool Exact,
    SimulatedAverages ThisRun,
    SimulatedAverages LongRun,
    int LongRunRuns,
    TheoryAverages? Theory,
    IReadOnlyList<string> Notes,
    double? TableCa2 = null,
    TheoryAverages? TableSpreadTheory = null);

/// <summary>Everything the simulator sends back for one run.</summary>
public sealed record SimulationResponse(
    IReadOnlyList<SimulationRow> Rows,                // the simulation table
    IReadOnlyList<ServiceSegment> Segments,           // the Gantt chart boxes
    IReadOnlyList<QueueLengthPoint> QueueLength,      // the queue length graph
    IReadOnlyList<ServerSummary> Servers,             // utilization of each server
    SimulationSummary? Summary,                       // the averages (null when there are errors)
    IReadOnlyList<string> Warnings,
    IReadOnlyList<ValidationIssueDto> Issues,         // input errors
    IReadOnlyList<PoissonRow>? PoissonTable = null,
    double TotalService = 0,
    IReadOnlyList<PriorityRow>? PriorityTable = null,
    IReadOnlyList<PriorityGroup>? PriorityGroups = null,
    TheoryComparison? Comparison = null);
