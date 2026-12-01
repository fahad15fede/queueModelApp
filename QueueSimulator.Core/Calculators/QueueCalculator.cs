using QueueSimulator.Contracts;

namespace QueueSimulator.Core;

// ---------------------------------------------------------------------------
// Queue formulas
//   λ = arrival rate, μ = service rate, c = number of servers
//   a = λ / μ        (offered load)
//   ρ = λ / (c × μ)  (utilization of each server, must be below 1)
// ---------------------------------------------------------------------------

/// <summary>M/M/1: Lq = ρ² / (1 − ρ)</summary>
public static class Mm1Calculator
{
    public static double Lq(double rho)
    {
        return (rho * rho) / (1 - rho);
    }
}

/// <summary>M/G/1 (Pollaczek–Khinchine): Lq = (ρ² + λ² × Var(S)) / (2 × (1 − ρ))</summary>
public static class Mg1Calculator
{
    public static double Lq(double rho, double lambda, double serviceVariance)
    {
        double top = (rho * rho) + (lambda * lambda * serviceVariance);
        double bottom = 2 * (1 - rho);
        return top / bottom;
    }
}

/// <summary>G/G/1 approximation: Lq = ρ²(1 + Cs²)(Ca² + ρ²Cs²) / (2(1 − ρ)(1 + ρ²Cs²))</summary>
public static class Gg1Calculator
{
    public static double Lq(double rho, double ca2, double cs2)
    {
        double rho2 = rho * rho;
        double top = rho2 * (1 + cs2) * (ca2 + rho2 * cs2);
        double bottom = 2 * (1 - rho) * (1 + rho2 * cs2);
        return top / bottom;
    }
}

/// <summary>
/// M/M/c (Erlang C).
///   P0 = 1 / [ Σ (n = 0 to c−1) aⁿ/n!  +  aᶜ / (c! × (1 − ρ)) ]
///   Pw = aᶜ / (c! × (1 − ρ)) × P0      (probability that an arriving customer has to wait)
///   Lq = Pw × ρ / (1 − ρ)
/// </summary>
public static class MmcCalculator
{
    public static (double P0, double ProbabilityWait, double Lq) Solve(int c, double a)
    {
        double rho = a / c;

        // Sum of aⁿ/n! for n = 0 … c−1. "term" holds aⁿ/n! and is updated step by step.
        double sum = 0;
        double term = 1; // a⁰/0! = 1
        for (int n = 0; n < c; n++)
        {
            sum = sum + term;
            term = term * a / (n + 1);
        }
        // After the loop, term = aᶜ/c!

        double lastPart = term / (1 - rho);       // aᶜ / (c! × (1 − ρ))
        double p0 = 1 / (sum + lastPart);
        double probabilityWait = lastPart * p0;
        double lq = probabilityWait * rho / (1 - rho);

        return (p0, probabilityWait, lq);
    }
}

/// <summary>Allen–Cunneen approximation for M/G/c and G/G/c: Lq ≈ Lq(M/M/c) × (Ca² + Cs²) / 2</summary>
public static class AllenCunneen
{
    public static double Lq(double lqMmc, double ca2, double cs2)
    {
        return lqMmc * (ca2 + cs2) / 2;
    }
}

/// <summary>Chooses the right formula for the model and number of servers, and works out ρ, Lq, L, Wq and W.</summary>
public sealed class QueueCalculator
{
    public CalculationResponse Calculate(ResolutionResponse r)
    {
        if (!r.CalculationReady)
        {
            throw new ArgumentException("Configuration is not calculation-ready.");
        }

        // 1. Basic values. All times are in seconds here.
        int c = Math.Max(r.Servers, 1);
        double lambda = r.Arrival.Rate!.Value;   // arrival rate λ
        double mu = r.Service.Rate!.Value;       // service rate μ
        double a = lambda / mu;                  // offered load
        double rho = a / c;                      // utilization of each server

        if (!double.IsFinite(rho) || rho <= 0)
        {
            throw new ArithmeticException("Utilization exceeds numerical range.");
        }

        bool stable = rho < 1;

        // Squared coefficients of variation (1 for exponential times).
        double ca2 = r.Arrival.CvSquared ?? 1;
        double cs2 = r.Service.CvSquared ?? 1;

        string method;
        string formula;
        bool exact;
        double? lq = null;
        double? p0 = null;
        double? probabilityWait = null;

        // 2. Lq from the formula of the model.
        if (c == 1)
        {
            // One server: M/M/1, M/G/1 (Pollaczek–Khinchine) or the G/G/1 approximation.
            if (r.Model == QueueModel.MM1)
            {
                method = "Mm1Exact";
                formula = "Lq = ρ²/(1−ρ)";
                exact = true;
            }
            else if (r.Model == QueueModel.MG1)
            {
                method = "Mg1PollaczekKhinchine";
                formula = "Lq = (ρ² + λ² Var(S))/(2(1−ρ))";
                exact = true;
            }
            else
            {
                method = "CourseGg1Approximation";
                formula = "Lq = ρ²(1+Cs²)(Ca²+ρ²Cs²)/[2(1−ρ)(1+ρ²Cs²)]";
                exact = false;
            }

            if (stable)
            {
                if (r.Model == QueueModel.MM1)
                {
                    lq = Mm1Calculator.Lq(rho);
                }
                else if (r.Model == QueueModel.MG1)
                {
                    lq = Mg1Calculator.Lq(rho, lambda, r.Service.Variance!.Value);
                }
                else
                {
                    lq = Gg1Calculator.Lq(rho, ca2, cs2);
                }

                p0 = 1 - rho; // with one server, the system is empty for a fraction 1 − ρ of the time

                if (r.Model != QueueModel.GG1)
                {
                    probabilityWait = rho; // with Poisson arrivals, an arrival finds the server busy with probability ρ
                }
            }
        }
        else
        {
            // Several servers: Erlang C for M/M/c, Allen–Cunneen for M/G/c and G/G/c.
            if (r.Model == QueueModel.MM1)
            {
                method = "MmcErlangC";
                formula = "Lq = C(c, a) · ρ/(1−ρ)  (Erlang C)";
                exact = true;
            }
            else if (r.Model == QueueModel.MG1)
            {
                method = "MgcAllenCunneen";
                formula = "Lq ≈ Lq(M/M/c) · (1 + Cs²)/2";
                exact = false;
            }
            else
            {
                method = "GgcAllenCunneen";
                formula = "Lq ≈ Lq(M/M/c) · (Ca² + Cs²)/2";
                exact = false;
            }

            if (stable)
            {
                var mmc = MmcCalculator.Solve(c, a);

                if (r.Model == QueueModel.MM1)
                {
                    lq = mmc.Lq;
                    p0 = mmc.P0;
                    probabilityWait = mmc.ProbabilityWait;
                }
                else if (r.Model == QueueModel.MG1)
                {
                    lq = AllenCunneen.Lq(mmc.Lq, 1, cs2); // M arrivals: Ca² = 1
                }
                else
                {
                    lq = AllenCunneen.Lq(mmc.Lq, ca2, cs2);
                }
            }
        }

        // 3. Little's law: Wq = Lq / λ, W = Wq + 1/μ, L = λ × W.
        double? wq = lq / lambda;
        double? w = wq + r.Service.Mean;
        double? l = lambda * w;

        double?[] results = { lq, wq, w, l, p0, probabilityWait };
        foreach (double? value in results)
        {
            if (value.HasValue && !double.IsFinite(value.Value))
            {
                throw new ArithmeticException("Parameters exceed the numerical range of this formula.");
            }
        }

        // 4. Working steps shown on the Working tab.
        var steps = new List<string>();
        steps.Add("λ = 1/E[A]; μ = 1/E[S]");
        if (c > 1)
        {
            steps.Add($"a = λ/μ = {a:G8}; c = {c}");
            steps.Add($"ρ = λ/(cμ) = {rho:G8}");
        }
        else
        {
            steps.Add($"ρ = λ/μ = {rho:G8}");
        }
        if (c > 1 && r.Model == QueueModel.MM1 && stable)
        {
            steps.Add($"P0 = {p0:G8}; C(c, a) = {probabilityWait:G8}");
        }
        steps.Add(formula);
        steps.Add("Wq = Lq/λ; W = Wq + E[S]; L = λW");
        if (stable)
        {
            steps.Add("Idle fraction of each server = 1 − ρ");
        }
        else
        {
            steps.Add("ρ ≥ 1: steady-state averages unavailable");
        }

        // 5. Assumptions.
        var assumptions = new List<string>();
        if (c == 1)
        {
            assumptions.Add("One FCFS server; unlimited waiting space; no abandonment.");
        }
        else
        {
            assumptions.Add($"{c} identical FCFS servers sharing one queue; unlimited waiting space; no abandonment.");
        }
        assumptions.Add("IID durations and independent arrival/service processes.");
        assumptions.Add("Steady state requires 0 < ρ < 1.");
        if (c == 1)
        {
            assumptions.Add("G/G/1 uses an approximation.");
        }
        else
        {
            assumptions.Add("M/G/c and G/G/c use the Allen–Cunneen approximation.");
        }

        double? idleFraction = null;
        double? throughput = null;
        if (stable)
        {
            idleFraction = 1 - rho;
            throughput = lambda;
        }

        var metrics = new QueueMetrics(rho, idleFraction, lq, l, wq, w, throughput, p0, probabilityWait);
        string accuracy = exact ? "Exact under assumptions" : "Approximate";

        return new CalculationResponse(r, method, "1.1", accuracy, stable, metrics, assumptions, steps);
    }
}
