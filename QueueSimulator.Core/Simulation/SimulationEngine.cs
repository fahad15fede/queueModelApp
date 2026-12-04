using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>Ran#: a random number between 0 and 1 with 4 decimals.</summary>
public sealed class CalculatorRandom : IRandomSource
{
    private readonly Random random;

    public CalculatorRandom(int seed)
    {
        random = new Random(seed);
    }

    /// <summary>Random numbers used so far.</summary>
    public int Count { get; private set; }

    public double NextR()
    {
        Count = Count + 1;
        double r = Math.Round(random.NextDouble(), 4);
        return Math.Min(r, 0.9999); // never exactly 1
    }
}

/// <summary>Queue simulation: c servers, one shared queue, customer by customer.</summary>
public sealed class SimulationEngine
{
    public const int MaxCustomers = 1000;
    public const int MaxServers = 20;
    public const double MaxCloseTime = 100_000;

    // Times closer than this count as equal.
    private const double Eps = 1e-9;

    /// <summary>Runs the simulation.</summary>
    public SimulationResponse Run(SimulationRequest q)
    {
        return Simulate(q);
    }

    public SimulationResponse Simulate(SimulationRequest q)
    {
        // 0. Check the inputs.
        List<ValidationIssueDto> issues = Validate(q);
        if (issues.Count > 0)
        {
            return Empty(issues);
        }

        bool randomPriority = q.Priority.Mode == PriorityMode.Random;
        bool shared = q.Streams == RandomStreamMode.Shared;

        // 1. Random number source: Ran# or LCG (separate list for arrivals, service and priority).
        IRandomSource arrivalSource;
        IRandomSource serviceSource;
        IRandomSource prioritySource;
        LcgGenerator? arrivalLcg = null;
        LcgGenerator? serviceLcg = null;
        LcgGenerator? priorityLcg = null;

        if (q.Source == RandomSourceMode.Lcg)
        {
            arrivalLcg = new LcgGenerator(q.Lcg);
            if (shared)
            {
                serviceLcg = arrivalLcg;
                priorityLcg = arrivalLcg;
            }
            else
            {
                serviceLcg = NewLcgStream(q.Lcg, q.ServiceSeed);
                priorityLcg = NewLcgStream(q.Lcg, q.Priority.Seed);
            }
            arrivalSource = arrivalLcg;
            serviceSource = serviceLcg;
            prioritySource = priorityLcg;
        }
        else
        {
            var arrivalRandom = new CalculatorRandom(q.RandomSeed);
            arrivalSource = arrivalRandom;
            if (shared)
            {
                serviceSource = arrivalRandom;
                prioritySource = arrivalRandom;
            }
            else
            {
                serviceSource = new CalculatorRandom(unchecked(q.RandomSeed * 31 + 7));
                prioritySource = new CalculatorRandom(unchecked(q.RandomSeed * 17 + 3));
            }
        }

        DistributionSpec arrivalSpec = Spec(q.Arrival);
        DistributionSpec serviceSpec = Spec(q.Service);

        IReadOnlyList<PoissonRow>? poissonTable = null;
        if (q.Arrival.Distribution == DistributionKind.Poisson)
        {
            poissonTable = PoissonTable.Build(q.Arrival.Mean!.Value);
        }

        IReadOnlyList<PriorityRow>? priorityTable = null;
        if (randomPriority)
        {
            priorityTable = PriorityTable.Build(q.Priority.Probabilities);
        }

        // 2. Number of customers.
        int target;
        if (q.CustomerMode == CustomerCountMode.PoissonTable)
        {
            target = poissonTable!.Count;   // one customer per table row
        }
        else if (q.CustomerMode == CustomerCountMode.Fixed)
        {
            target = q.Customers;
        }
        else
        {
            target = MaxCustomers;           // "until closing": stops at the closing time (below)
        }

        // 3. Random times and priorities for each customer.
        var interArrivals = new List<double>();
        var services = new List<double>();
        var arrivalNumbers = new List<IReadOnlyList<double>>();
        var serviceNumbers = new List<IReadOnlyList<double>>();
        var priorities = new List<int>();
        var priorityNumbers = new List<IReadOnlyList<double>>();
        var warnings = new List<string>();
        double lastArrival = 0;

        try
        {
            for (int i = 0; i < target; i++)
            {
                // Inter-arrival time (0 for customer 1).
                double gap;
                IReadOnlyList<double> numbersUsed;
                if (i == 0)
                {
                    gap = 0;
                    numbersUsed = new List<double>();
                }
                else
                {
                    Variate arrivalTime = VariateGenerator.Next(arrivalSpec, arrivalSource);
                    gap = RoundTime(arrivalTime.Value, q.RoundTimes);
                    numbersUsed = arrivalTime.RandomNumbers;
                }

                // Stop at the closing time.
                if (q.CustomerMode == CustomerCountMode.UntilTime && i > 0 && lastArrival + gap > q.CloseTime + Eps)
                {
                    break;
                }

                lastArrival = lastArrival + gap;
                interArrivals.Add(gap);
                arrivalNumbers.Add(numbersUsed);

                // Service time.
                Variate serviceTime = VariateGenerator.Next(serviceSpec, serviceSource);
                services.Add(RoundTime(serviceTime.Value, q.RoundTimes));
                serviceNumbers.Add(serviceTime.RandomNumbers);

                // Random priority from the priority table.
                if (randomPriority)
                {
                    double r = prioritySource.NextR();
                    priorities.Add(PriorityTable.Lookup(priorityTable!, r));
                    priorityNumbers.Add(new List<double> { r });
                }
            }
        }
        catch (InvalidOperationException e)
        {
            return Empty(new List<ValidationIssueDto> { new ValidationIssueDto("random", e.Message) });
        }

        if (q.CustomerMode == CustomerCountMode.UntilTime && interArrivals.Count == MaxCustomers)
        {
            warnings.Add($"Stopped at {MaxCustomers} customers before the closing time. Use a shorter closing time.");
        }

        if (arrivalLcg != null && serviceLcg != null && priorityLcg != null)
        {
            warnings.AddRange(LcgWarnings(q, arrivalLcg, serviceLcg, priorityLcg, randomPriority));
        }

        // Given priorities: one per customer.
        if (q.Priority.Mode == PriorityMode.Given)
        {
            int customers = interArrivals.Count;
            if (q.Priority.Given.Count < customers)
            {
                string message = $"This run has {customers} customers but only {q.Priority.Given.Count} priorities are given. Give one priority per customer.";
                return Empty(new List<ValidationIssueDto> { new ValidationIssueDto("priority.given", message) });
            }
            for (int i = 0; i < customers; i++)
            {
                priorities.Add(q.Priority.Given[i]);
            }
        }

        // 4. Run the event loop.
        List<int>? priorityList = null;
        if (q.Priority.Mode != PriorityMode.None)
        {
            priorityList = priorities;
        }

        List<IReadOnlyList<double>>? priorityNumberList = null;
        if (randomPriority)
        {
            priorityNumberList = priorityNumbers;
        }

        SimulationResponse result = FromTimes(interArrivals, services, q.Servers, arrivalNumbers, serviceNumbers, priorityList, priorityNumberList);

        // Add the warnings and lookup tables.
        return result with { Warnings = warnings, PoissonTable = poissonTable, PriorityTable = priorityTable };
    }

    /// <summary>Runs the event loop on given times. No priorities = FCFS; with priorities = preemptive.</summary>
    public static SimulationResponse FromTimes(
        IReadOnlyList<double> interArrivals,
        IReadOnlyList<double> services,
        int servers,
        IReadOnlyList<IReadOnlyList<double>>? arrivalR = null,
        IReadOnlyList<IReadOnlyList<double>>? serviceR = null,
        IReadOnlyList<int>? priorities = null,
        IReadOnlyList<IReadOnlyList<double>>? priorityR = null)
    {
        var loop = new EventLoop(interArrivals, services, servers, priorities);
        loop.Run();
        return loop.BuildResponse(arrivalR, serviceR, priorityR);
    }

    /// <summary>
    /// Handles arrivals and departures in time order (departure first on a tie).
    /// Arrival: free server (server 1 first), else preempt a lower priority, else queue.
    /// Departure: the server takes the next customer from the queue.
    /// </summary>
    private sealed class EventLoop
    {
        // Customer 1 is index 0.
        private readonly int n;
        private readonly int c;
        private readonly bool preemptive;

        private readonly double[] interArrival;
        private readonly double[] service;
        private readonly int[] priority;
        private readonly double[] arrival;

        private readonly double[] firstStart;     // first service start (−1 = not yet)
        private readonly double[] end;            // when the customer finished
        private readonly int[] finishedOnServer;  // server that finished the customer
        private readonly double[] idleBefore;     // server idle time before this customer
        private readonly double[] remaining;      // service time still needed
        private readonly int[] preemptions;       // times the customer was stopped

        private readonly int[] customerOnServer;  // customer on each server (−1 = free)
        private readonly double[] serviceEndsAt;  // when each server's service ends
        private readonly double[] pieceStart;     // start of the current service piece
        private readonly double[] serverFreeSince;

        private readonly List<int> queue = new List<int>();
        private readonly List<ServiceSegment> segments = new List<ServiceSegment>();
        private readonly List<QueueLengthPoint> queueLength = new List<QueueLengthPoint>();

        private int nextArrival = 0;
        private int inSystem = 0;

        public EventLoop(IReadOnlyList<double> interArrivals, IReadOnlyList<double> services, int servers, IReadOnlyList<int>? priorities)
        {
            n = interArrivals.Count;
            c = servers;
            preemptive = priorities != null;

            interArrival = new double[n];
            service = new double[n];
            priority = new int[n];
            arrival = new double[n];
            firstStart = new double[n];
            end = new double[n];
            finishedOnServer = new int[n];
            idleBefore = new double[n];
            remaining = new double[n];
            preemptions = new int[n];

            for (int i = 0; i < n; i++)
            {
                interArrival[i] = (i == 0) ? 0 : interArrivals[i];   // customer 1 arrives at 0
                service[i] = services[i];
                remaining[i] = services[i];
                firstStart[i] = -1;
                if (priorities != null)
                {
                    priority[i] = priorities[i];
                }
                if (i > 0)
                {
                    arrival[i] = arrival[i - 1] + interArrival[i];     // arrival = previous arrival + inter-arrival
                }
            }

            customerOnServer = new int[c];
            serviceEndsAt = new double[c];
            pieceStart = new double[c];
            serverFreeSince = new double[c];
            for (int s = 0; s < c; s++)
            {
                customerOnServer[s] = -1;
            }

            queueLength.Add(new QueueLengthPoint(0, 0, 0));
        }

        public void Run()
        {
            while (nextArrival < n || AnyServerBusy())
            {
                // Next departure (lowest server number on a tie).
                int departureServer = -1;
                double departureTime = double.PositiveInfinity;
                for (int s = 0; s < c; s++)
                {
                    if (customerOnServer[s] >= 0 && serviceEndsAt[s] < departureTime - Eps)
                    {
                        departureTime = serviceEndsAt[s];
                        departureServer = s;
                    }
                }

                double arrivalTime = double.PositiveInfinity;
                if (nextArrival < n)
                {
                    arrivalTime = arrival[nextArrival];
                }

                double time;
                if (departureServer >= 0 && departureTime <= arrivalTime + Eps)
                {
                    time = departureTime;
                    HandleDeparture(departureServer, time);
                }
                else
                {
                    time = arrivalTime;
                    HandleArrival(time);
                }

                RecordQueueLength(time);
            }
        }

        private void HandleDeparture(int s, double time)
        {
            int done = customerOnServer[s];
            end[done] = time;
            finishedOnServer[done] = s;
            remaining[done] = 0;
            inSystem = inSystem - 1;

            segments.Add(new ServiceSegment(done + 1, s + 1, pieceStart[s], time));

            customerOnServer[s] = -1;
            serverFreeSince[s] = time;

            if (queue.Count > 0)
            {
                StartService(TakeNextFromQueue(), s, time);
            }
        }

        private void HandleArrival(double time)
        {
            int customer = nextArrival;
            nextArrival = nextArrival + 1;
            inSystem = inSystem + 1;

            // 1. Free server: take the lowest-numbered one.
            int freeServer = FirstFreeServer();
            if (freeServer >= 0)
            {
                StartService(customer, freeServer, time);
                return;
            }

            // 2. Preemptive priority: stop a lower-priority customer.
            if (preemptive)
            {
                int s = FindServerToPreempt(customer);
                if (s >= 0)
                {
                    int stopped = customerOnServer[s];

                    if (time > pieceStart[s] + Eps)
                    {
                        // Save the served piece and the remaining service.
                        segments.Add(new ServiceSegment(stopped + 1, s + 1, pieceStart[s], time, true));
                        remaining[stopped] = remaining[stopped] - (time - pieceStart[s]);
                        preemptions[stopped] = preemptions[stopped] + 1;
                    }
                    else if (remaining[stopped] >= service[stopped] - Eps)
                    {
                        // Started at this same moment: not a real preemption.
                        firstStart[stopped] = -1;
                    }

                    queue.Add(stopped);
                    serverFreeSince[s] = time;
                    StartService(customer, s, time);
                    return;
                }
            }

            // 3. Otherwise join the queue.
            queue.Add(customer);
        }

        private void StartService(int customer, int s, double time)
        {
            if (firstStart[customer] < 0)
            {
                firstStart[customer] = time;
                idleBefore[customer] = time - serverFreeSince[s];
            }
            customerOnServer[s] = customer;
            pieceStart[s] = time;
            serviceEndsAt[s] = time + remaining[customer];
        }

        /// <summary>True if a goes before b: higher priority first, then earlier arrival.</summary>
        private bool ComesBefore(int a, int b)
        {
            if (priority[a] != priority[b])
            {
                return priority[a] < priority[b];
            }
            if (arrival[a] != arrival[b])
            {
                return arrival[a] < arrival[b];
            }
            return a < b;
        }

        private int TakeNextFromQueue()
        {
            int best = 0;
            for (int i = 1; i < queue.Count; i++)
            {
                if (ComesBefore(queue[i], queue[best]))
                {
                    best = i;
                }
            }
            int customer = queue[best];
            queue.RemoveAt(best);
            return customer;
        }

        /// <summary>Server whose customer can be stopped (lowest priority, latest arrival). −1 if none.</summary>
        private int FindServerToPreempt(int arrivingCustomer)
        {
            int chosen = -1;
            for (int s = 0; s < c; s++)
            {
                int current = customerOnServer[s];
                if (priority[current] <= priority[arrivingCustomer])
                {
                    continue; // cannot stop an equal or higher priority
                }
                if (chosen < 0 || ComesBefore(customerOnServer[chosen], current))
                {
                    chosen = s;
                }
            }
            return chosen;
        }

        private int FirstFreeServer()
        {
            for (int s = 0; s < c; s++)
            {
                if (customerOnServer[s] == -1)
                {
                    return s;
                }
            }
            return -1;
        }

        private bool AnyServerBusy()
        {
            for (int s = 0; s < c; s++)
            {
                if (customerOnServer[s] >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Saves the queue length after each event.</summary>
        private void RecordQueueLength(double time)
        {
            var point = new QueueLengthPoint(time, queue.Count, inSystem);
            int last = queueLength.Count - 1;
            if (queueLength[last].Time >= time - Eps)
            {
                queueLength[last] = point;
            }
            else
            {
                queueLength.Add(point);
            }
        }

        /// <summary>Time-average = area under the line ÷ end time.</summary>
        private double TimeAverage(bool waitingOnly, double endTime)
        {
            if (endTime <= 0)
            {
                return 0;
            }
            double area = 0;
            for (int i = 0; i < queueLength.Count - 1; i++)
            {
                double count = waitingOnly ? queueLength[i].Waiting : queueLength[i].InSystem;
                double duration = queueLength[i + 1].Time - queueLength[i].Time;
                area = area + count * duration;
            }
            return area / endTime;
        }

        public SimulationResponse BuildResponse(
            IReadOnlyList<IReadOnlyList<double>>? arrivalR,
            IReadOnlyList<IReadOnlyList<double>>? serviceR,
            IReadOnlyList<IReadOnlyList<double>>? priorityR)
        {
            // 1. Table rows.
            var rows = new List<SimulationRow>();
            for (int i = 0; i < n; i++)
            {
                double turnaround = end[i] - arrival[i];     // TAT = end − arrival
                double response = firstStart[i] - arrival[i]; // response = first start − arrival

                // Wait = TAT − service.
                double wait;
                if (preemptions[i] == 0)
                {
                    wait = firstStart[i] - arrival[i];
                }
                else
                {
                    wait = turnaround - service[i];
                }

                IReadOnlyList<double> arrivalNumbers = arrivalR != null ? arrivalR[i] : new List<double>();
                IReadOnlyList<double> serviceNumbers = serviceR != null ? serviceR[i] : new List<double>();
                IReadOnlyList<double>? priorityNumbers = priorityR != null ? priorityR[i] : null;

                rows.Add(new SimulationRow(
                    i + 1,
                    arrivalNumbers, interArrival[i], arrival[i],
                    serviceNumbers, service[i],
                    finishedOnServer[i] + 1, firstStart[i], end[i],
                    wait, turnaround, response, idleBefore[i],
                    priority[i], priorityNumbers, preemptions[i]));
            }

            double endTime = 0;
            if (n > 0)
            {
                endTime = end.Max();
            }
            double totalService = service.Sum();

            // 2. Per server: customers, busy time, utilization.
            var serverSummaries = new List<ServerSummary>();
            double totalBusy = 0;
            for (int s = 0; s < c; s++)
            {
                double busy = 0;
                foreach (ServiceSegment piece in segments)
                {
                    if (piece.Server == s + 1)
                    {
                        busy = busy + (piece.End - piece.Start);
                    }
                }
                totalBusy = totalBusy + busy;

                int customers = rows.Count(row => row.Server == s + 1);
                double utilization = endTime > 0 ? busy / endTime : 0;          // standard: busy ÷ end time
                double shareOfService = totalService > 0 ? busy / totalService : 0; // class: busy ÷ Σ service

                serverSummaries.Add(new ServerSummary(s + 1, customers, busy, utilization, shareOfService));
            }

            // 3. Averages.
            SimulationSummary? summary = null;
            if (n > 0)
            {
                double averageInterArrival = 0;
                if (n > 1)
                {
                    averageInterArrival = interArrival.Skip(1).Average(); // customer 1 has no gap
                }

                int waited = rows.Count(row => row.Wait > Eps);
                int longestQueue = queueLength.Max(point => point.Waiting);
                double overallUtilization = endTime > 0 ? totalBusy / (c * endTime) : 0;

                summary = new SimulationSummary(
                    averageInterArrival,
                    service.Average(),
                    rows.Average(row => row.Wait),
                    rows.Average(row => row.Turnaround),
                    rows.Average(row => row.Response),
                    TimeAverage(true, endTime),
                    TimeAverage(false, endTime),
                    longestQueue,
                    (double)waited / n,
                    overallUtilization,
                    endTime);
            }

            // 4. Averages per priority.
            List<PriorityGroup>? groups = null;
            if (preemptive)
            {
                groups = new List<PriorityGroup>();
                List<int> levels = rows.Select(row => row.Priority).Distinct().OrderBy(level => level).ToList();
                foreach (int level in levels)
                {
                    List<SimulationRow> group = rows.Where(row => row.Priority == level).ToList();
                    groups.Add(new PriorityGroup(
                        level,
                        group.Count,
                        group.Count(row => row.Preemptions > 0),
                        group.Average(row => row.Wait),
                        group.Average(row => row.Turnaround),
                        group.Average(row => row.Response)));
                }
            }

            // Gantt bars in time order.
            List<ServiceSegment> sortedSegments = segments.OrderBy(piece => piece.Start).ThenBy(piece => piece.Server).ToList();

            return new SimulationResponse(
                rows,
                sortedSegments,
                queueLength,
                serverSummaries,
                summary,
                new List<string>(),
                new List<ValidationIssueDto>(),
                null,
                totalService,
                null,
                groups);
        }
    }

    /// <summary>Distributions allowed for M (Poisson/Exponential) and G (Uniform, Gamma, Normal).</summary>
    public static IReadOnlyList<DistributionKind> Allowed(QueueModel model, bool arrival)
    {
        if (CourseDistributionPolicy.RequiredLetter(model, arrival) == 'G')
        {
            return CourseDistributionPolicy.General;
        }
        if (arrival)
        {
            return new[] { DistributionKind.Poisson, DistributionKind.Exponential };
        }
        return new[] { DistributionKind.Exponential };
    }

    /// <summary>Checks the inputs and returns error messages.</summary>
    public static List<ValidationIssueDto> Validate(SimulationRequest q)
    {
        var issues = new List<ValidationIssueDto>();

        if (q.Arrival == null || q.Service == null || q.Lcg == null || q.Priority == null)
        {
            issues.Add(new ValidationIssueDto("request", "Arrival, service, random-number and priority settings are required."));
            return issues;
        }

        // Unknown option: show only this message.
        bool known = Enum.IsDefined(q.Model) && Enum.IsDefined(q.CustomerMode) && Enum.IsDefined(q.Source)
                     && Enum.IsDefined(q.Streams) && Enum.IsDefined(q.Priority.Mode) && Enum.IsDefined(q.Unit);
        if (!known)
        {
            issues.Add(new ValidationIssueDto("request", "Unknown model or option."));
            return issues;
        }

        if (q.Servers < 1 || q.Servers > MaxServers)
        {
            issues.Add(new ValidationIssueDto("servers", $"The number of servers c must be a whole number from 1 to {MaxServers}."));
        }
        if (q.CustomerMode == CustomerCountMode.Fixed && (q.Customers < 1 || q.Customers > MaxCustomers))
        {
            issues.Add(new ValidationIssueDto("customers", $"The number of customers must be from 1 to {MaxCustomers}."));
        }
        if (q.CustomerMode == CustomerCountMode.UntilTime && !(q.CloseTime > 0 && q.CloseTime <= MaxCloseTime))
        {
            issues.Add(new ValidationIssueDto("closeTime", $"The closing time must be greater than 0 and at most {MaxCloseTime:N0}."));
        }
        if (q.CustomerMode == CustomerCountMode.PoissonTable && q.Arrival.Distribution != DistributionKind.Poisson)
        {
            issues.Add(new ValidationIssueDto("customerMode", "\"Customers from the Poisson table\" needs Poisson arrivals. Choose a fixed number or a closing time."));
        }

        ValidateProcess(issues, q, q.Arrival, true);
        ValidateProcess(issues, q, q.Service, false);

        if (q.Priority.Mode == PriorityMode.Random)
        {
            issues.AddRange(PriorityTable.Validate(q.Priority.Probabilities));
        }
        if (q.Priority.Mode == PriorityMode.Given)
        {
            if (q.Priority.Given == null || q.Priority.Given.Count == 0)
            {
                issues.Add(new ValidationIssueDto("priority.given", "Type the priority of each customer, in customer order."));
            }
            else if (q.Priority.Given.Any(p => p < 1 || p > PriorityTable.MaxLevels))
            {
                issues.Add(new ValidationIssueDto("priority.given", $"Each priority must be a whole number from 1 (highest) to {PriorityTable.MaxLevels}."));
            }
        }

        if (q.Source == RandomSourceMode.Lcg)
        {
            issues.AddRange(LcgGenerator.Validate(q.Lcg));
            if (q.Streams == RandomStreamMode.Separate && q.Lcg.M >= 2)
            {
                if (q.ServiceSeed < 0 || q.ServiceSeed >= q.Lcg.M)
                {
                    issues.Add(new ValidationIssueDto("lcg.serviceSeed", "The service seed must be at least 0 and less than m."));
                }
                if (q.Priority.Mode == PriorityMode.Random && (q.Priority.Seed < 0 || q.Priority.Seed >= q.Lcg.M))
                {
                    issues.Add(new ValidationIssueDto("priority.seed", "The priority seed must be at least 0 and less than m."));
                }
            }
        }

        return issues;
    }

    /// <summary>Checks the distribution and its values.</summary>
    private static void ValidateProcess(List<ValidationIssueDto> issues, SimulationRequest q, SimulationProcessDto process, bool arrival)
    {
        string role = arrival ? "arrival" : "service";
        string label = arrival ? "inter-arrival" : "service";
        string modelName = QueueNames.Model(q.Model, q.Servers);

        if (!Allowed(q.Model, arrival).Contains(process.Distribution))
        {
            string needed;
            if (CourseDistributionPolicy.RequiredLetter(q.Model, arrival) == 'M')
            {
                needed = arrival ? "Poisson or Exponential" : "Exponential";
            }
            else
            {
                needed = "a general (Uniform, Gamma or Normal)";
            }
            issues.Add(new ValidationIssueDto($"{role}.distribution", $"{modelName} needs {needed} {label} times."));
            return;
        }

        string prefix = arrival ? "Arrivals" : "Service";
        foreach (ValidationIssueDto issue in VariateGenerator.Validate(Spec(process)))
        {
            issues.Add(new ValidationIssueDto($"{role}.{issue.Path}", $"{prefix}: {issue.Message}", issue.Code));
        }
    }

    private static DistributionSpec Spec(SimulationProcessDto p)
    {
        double shape = p.Shape ?? 0;
        double scale = p.Scale ?? 0;
        int k = (int)shape;

        // Gamma with a decimal k: use a whole k and keep the same mean.
        if (p.Distribution == DistributionKind.Gamma && shape > 0)
        {
            var gamma = GammaForSimulation(shape, scale);
            k = gamma.K;
            scale = gamma.Theta;
        }

        return new DistributionSpec(p.Distribution, p.Mean ?? 0, p.StandardDeviation ?? 0, p.Minimum ?? 0, p.Maximum ?? 0, k, scale);
    }

    /// <summary>Rounds k to a whole number and sets θ = (k × θ) ÷ new k, so the mean stays the same.</summary>
    public static (int K, double Theta) GammaForSimulation(double k, double theta)
    {
        int wholeK = (int)Math.Round(k, MidpointRounding.AwayFromZero);
        if (wholeK < 1)
        {
            wholeK = 1;
        }
        double newTheta = k * theta / wholeK;
        return (wholeK, newTheta);
    }

    private static LcgGenerator NewLcgStream(LcgSettings settings, long seed)
    {
        return new LcgGenerator(new LcgSettings { A = settings.A, B = settings.B, M = settings.M, Seed = seed });
    }

    private static double RoundTime(double value, bool round)
    {
        if (round)
        {
            return Math.Round(value, MidpointRounding.AwayFromZero);
        }
        return value;
    }

    /// <summary>Response with errors only.</summary>
    private static SimulationResponse Empty(List<ValidationIssueDto> issues)
    {
        return new SimulationResponse(
            new List<SimulationRow>(),
            new List<ServiceSegment>(),
            new List<QueueLengthPoint>(),
            new List<ServerSummary>(),
            null,
            new List<string>(),
            issues);
    }

    /// <summary>Warns when the LCG numbers start repeating.</summary>
    private static List<string> LcgWarnings(SimulationRequest q, LcgGenerator arrival, LcgGenerator service, LcgGenerator priority, bool usesPriority)
    {
        var warnings = new List<string>();
        if (q.Streams == RandomStreamMode.Shared)
        {
            CheckRepeats(warnings, q, "shared random-number list", arrival, q.Lcg.Seed);
        }
        else
        {
            CheckRepeats(warnings, q, "arrival stream", arrival, q.Lcg.Seed);
            CheckRepeats(warnings, q, "service stream", service, q.ServiceSeed);
            if (usesPriority)
            {
                CheckRepeats(warnings, q, "priority stream", priority, q.Priority.Seed);
            }
        }
        return warnings;
    }

    private static void CheckRepeats(List<string> warnings, SimulationRequest q, string name, LcgGenerator generator, long seed)
    {
        var settings = new LcgSettings { A = q.Lcg.A, B = q.Lcg.B, M = q.Lcg.M, Seed = seed };
        long? period = LcgGenerator.Period(settings);
        if (period.HasValue && generator.Index > period.Value)
        {
            warnings.Add($"The {name} used {generator.Index} random numbers but the LCG repeats every {period.Value}, so its random numbers repeat. Use the standard LCG (m = 2³¹) for longer runs.");
        }
    }
}
