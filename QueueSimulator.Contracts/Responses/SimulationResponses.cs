namespace QueueSimulator.Contracts;

// Simulator results. Times are in the chosen unit.

/// <summary>
/// One table row. TAT = End − Arrival, Wait = TAT − Service,
/// Response = Start − Arrival, ServerIdle = idle time before this customer.
/// </summary>
public sealed record SimulationRow(
    int Customer,
    IReadOnlyList<double> ArrivalR,   // R for the inter-arrival time
    double InterArrival,
    double Arrival,
    IReadOnlyList<double> ServiceR,   // R for the service time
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

/// <summary>One Gantt chart box. Preempted = stopped by a higher priority.</summary>
public sealed record ServiceSegment(
    int Customer,
    int Server,
    double Start,
    double End,
    bool Preempted = false);

/// <summary>Customers waiting and in the system from this time.</summary>
public sealed record QueueLengthPoint(
    double Time,
    int Waiting,
    int InSystem);

/// <summary>One server's results. ShareOfService = busy ÷ Σ service (utilization shown in the app).</summary>
public sealed record ServerSummary(
    int Server,
    int Customers,
    double BusyTime,
    double Utilization,
    double ShareOfService);

/// <summary>Averages of the run.</summary>
public sealed record SimulationSummary(
    double AverageInterArrival,
    double AverageService,
    double AverageWait,
    double AverageTurnaround,
    double AverageResponse,
    double AverageQueueLength,   // time-average number waiting (Lq)
    double AverageInSystem,      // L
    int MaxQueueLength,
    double ProbabilityWait,      // share of customers who had to wait
    double Utilization,          // busy ÷ (c × end time)
    double EndTime);

/// <summary>Priority table row: R in [LookupFrom, Cumulative) gives this priority.</summary>
public sealed record PriorityRow(
    int Priority,
    double Probability,
    double Cumulative,
    double LookupFrom);

/// <summary>Averages for one priority level.</summary>
public sealed record PriorityGroup(
    int Priority,
    int Customers,
    int Preempted,
    double AverageWait,
    double AverageTurnaround,
    double AverageResponse);

/// <summary>Used by TheoryComparer (not shown in the app).</summary>
public sealed record SimulatedAverages(
    int Customers,
    double Wq,
    double W,
    double Lq,
    double L,
    double Utilization,
    double ProbabilityWait);

/// <summary>Used by TheoryComparer.</summary>
public sealed record TheoryAverages(
    double Wq,
    double W,
    double Lq,
    double L,
    double Utilization,
    double? ProbabilityWait);

/// <summary>Simulation vs theory (not shown in the app).</summary>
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

/// <summary>Everything returned for one run.</summary>
public sealed record SimulationResponse(
    IReadOnlyList<SimulationRow> Rows,                // the simulation table
    IReadOnlyList<ServiceSegment> Segments,           // the Gantt chart boxes
    IReadOnlyList<QueueLengthPoint> QueueLength,      // the queue length graph
    IReadOnlyList<ServerSummary> Servers,             // utilization of each server
    SimulationSummary? Summary,                       // the averages (null on errors)
    IReadOnlyList<string> Warnings,
    IReadOnlyList<ValidationIssueDto> Issues,         // input errors
    IReadOnlyList<PoissonRow>? PoissonTable = null,
    double TotalService = 0,
    IReadOnlyList<PriorityRow>? PriorityTable = null,
    IReadOnlyList<PriorityGroup>? PriorityGroups = null,
    TheoryComparison? Comparison = null);
