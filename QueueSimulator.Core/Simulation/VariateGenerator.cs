using System.Globalization;
using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>One random time: its value, the random numbers R it used, and the worked formula.</summary>
public sealed record Variate(double Value, IReadOnlyList<double> RandomNumbers, string Working);

/// <summary>The settings of one distribution (mean, σ, a, b, k, θ), in the simulation's time unit.</summary>
public sealed record DistributionSpec(
    DistributionKind Kind,
    double Mean = 0,
    double StandardDeviation = 0,
    double Minimum = 0,
    double Maximum = 0,
    int Shape = 1,
    double Scale = 0)
{
    public static DistributionSpec Exponential(double mean)
    {
        return new DistributionSpec(DistributionKind.Exponential, Mean: mean);
    }

    public static DistributionSpec Uniform(double a, double b)
    {
        return new DistributionSpec(DistributionKind.Uniform, Minimum: a, Maximum: b);
    }

    public static DistributionSpec Normal(double mean, double sd)
    {
        return new DistributionSpec(DistributionKind.Normal, Mean: mean, StandardDeviation: sd);
    }

    public static DistributionSpec Gamma(int k, double theta)
    {
        return new DistributionSpec(DistributionKind.Gamma, Shape: k, Scale: theta);
    }
}

/// <summary>
/// Turns random numbers R into random times. The formula depends on the distribution:
///     Poisson (λ):     table lookup, x where Lookup(x) ≤ R &lt; Cumulative(x)
///     Exponential (μ): X = −μ × ln(R)
///     Uniform (a, b):  X = a + (b − a) × R
///     Normal (μ, σ):   X = μ + σ × √(−2 ln R₁) × cos(2π R₂)   (Box–Muller; a negative time is drawn again)
///     Gamma (k, θ):    X = −θ × ln(R₁ × R₂ × … × Rₖ)
/// ln(0) is undefined, so an R of 0 is skipped and the next R is used.
/// </summary>
public static class VariateGenerator
{
    public const int MaxGammaShape = 50;

    /// <summary>The largest mean, b, σ or θ the simulator accepts.</summary>
    public const double MaxTime = 1_000_000;

    private const int MaxRedraws = 1000;

    public static readonly DistributionKind[] Supported =
    {
        DistributionKind.Poisson,
        DistributionKind.Exponential,
        DistributionKind.Uniform,
        DistributionKind.Normal,
        DistributionKind.Gamma
    };

    public static string Formula(DistributionKind kind)
    {
        switch (kind)
        {
            case DistributionKind.Exponential: return "X = −μ · ln(R)";
            case DistributionKind.Poisson: return "X = x where Lookup(x) ≤ R < Cumulative(x)  (Poisson table, λ)";
            case DistributionKind.Uniform: return "X = a + (b − a) · R";
            case DistributionKind.Normal: return "X = μ + σ · √(−2 ln R₁) · cos(2π R₂)";
            case DistributionKind.Gamma: return "X = −θ · ln(R₁ · R₂ · … · Rₖ)";
            default: throw new NotSupportedException($"{kind} cannot be simulated.");
        }
    }

    /// <summary>Checks the settings of a distribution and returns a message for every wrong value.</summary>
    public static List<ValidationIssueDto> Validate(DistributionSpec d)
    {
        var issues = new List<ValidationIssueDto>();

        if (d.Kind == DistributionKind.Exponential)
        {
            if (!(d.Mean > 0))
            {
                issues.Add(new ValidationIssueDto("mean", "The mean μ must be greater than 0."));
            }
            if (d.Mean > MaxTime)
            {
                issues.Add(new ValidationIssueDto("mean", $"The mean μ must be at most {MaxTime:N0}."));
            }
        }
        else if (d.Kind == DistributionKind.Poisson)
        {
            if (!(d.Mean > 0) || d.Mean > PoissonTable.MaxLambda)
            {
                issues.Add(new ValidationIssueDto("mean", $"λ must be greater than 0 and at most {PoissonTable.MaxLambda}."));
            }
        }
        else if (d.Kind == DistributionKind.Uniform)
        {
            if (!(d.Minimum >= 0))
            {
                issues.Add(new ValidationIssueDto("minimum", "a must be 0 or more."));
            }
            if (!(d.Maximum > d.Minimum))
            {
                issues.Add(new ValidationIssueDto("maximum", "b must be greater than a."));
            }
            if (d.Maximum > MaxTime)
            {
                issues.Add(new ValidationIssueDto("maximum", $"b must be at most {MaxTime:N0}."));
            }
        }
        else if (d.Kind == DistributionKind.Normal)
        {
            if (!(d.Mean > 0))
            {
                issues.Add(new ValidationIssueDto("mean", "The mean μ must be greater than 0."));
            }
            if (!(d.StandardDeviation > 0))
            {
                issues.Add(new ValidationIssueDto("standardDeviation", "σ must be greater than 0."));
            }
            if (d.Mean > MaxTime)
            {
                issues.Add(new ValidationIssueDto("mean", $"The mean μ must be at most {MaxTime:N0}."));
            }
            if (d.StandardDeviation > MaxTime)
            {
                issues.Add(new ValidationIssueDto("standardDeviation", $"σ must be at most {MaxTime:N0}."));
            }
        }
        else if (d.Kind == DistributionKind.Gamma)
        {
            if (d.Shape < 1 || d.Shape > MaxGammaShape)
            {
                issues.Add(new ValidationIssueDto("shape", $"Shape k must be a whole number from 1 to {MaxGammaShape}."));
            }
            if (!(d.Scale > 0))
            {
                issues.Add(new ValidationIssueDto("scale", "Scale θ must be greater than 0."));
            }
            if (d.Scale > MaxTime)
            {
                issues.Add(new ValidationIssueDto("scale", $"Scale θ must be at most {MaxTime:N0}."));
            }
        }
        else
        {
            issues.Add(new ValidationIssueDto("distribution", $"{d.Kind} cannot be simulated. Use Exponential, Uniform, Normal or Gamma."));
        }

        return issues;
    }

    /// <summary>Generates the next random time from the distribution.</summary>
    public static Variate Next(DistributionSpec d, IRandomSource random)
    {
        List<ValidationIssueDto> issues = Validate(d);
        if (issues.Count > 0)
        {
            string message = string.Join(" ", issues.Select(issue => issue.Message));
            throw new ArgumentException(message);
        }

        switch (d.Kind)
        {
            case DistributionKind.Exponential: return Exponential(d.Mean, random);
            case DistributionKind.Poisson: return Poisson(d.Mean, random);
            case DistributionKind.Uniform: return Uniform(d.Minimum, d.Maximum, random);
            case DistributionKind.Normal: return Normal(d.Mean, d.StandardDeviation, random);
            default: return Gamma(d.Shape, d.Scale, random);
        }
    }

    /// <summary>X = −μ × ln(R)</summary>
    private static Variate Exponential(double mean, IRandomSource random)
    {
        double r = NonZero(random);
        double x = -mean * Math.Log(r);

        string working = $"−{N(mean)} × ln({N(r)}) = {N(x)}";
        return new Variate(x, new List<double> { r }, working);
    }

    /// <summary>x = the row of the Poisson table where Lookup ≤ R &lt; Cumulative.</summary>
    private static Variate Poisson(double lambda, IRandomSource random)
    {
        double r = random.NextR();
        IReadOnlyList<PoissonRow> table = PoissonTable.Build(lambda);
        PoissonRow row = PoissonTable.Lookup(table, r);

        string working = $"{N(r)} lies in [{N(row.LookupFrom)}, {N(row.Cumulative)}) → x = {row.X}";
        return new Variate(row.X, new List<double> { r }, working);
    }

    /// <summary>X = a + (b − a) × R</summary>
    private static Variate Uniform(double a, double b, IRandomSource random)
    {
        double r = random.NextR();
        double x = a + (b - a) * r;

        string working = $"{N(a)} + ({N(b)} − {N(a)}) × {N(r)} = {N(x)}";
        return new Variate(x, new List<double> { r }, working);
    }

    /// <summary>X = μ + σ × √(−2 ln R₁) × cos(2π R₂). A negative time is not possible, so it is drawn again.</summary>
    private static Variate Normal(double mean, double sd, IRandomSource random)
    {
        var usedNumbers = new List<double>();

        for (int attempt = 0; attempt < MaxRedraws; attempt++)
        {
            double r1 = NonZero(random);
            double r2 = random.NextR();
            usedNumbers.Add(r1);
            usedNumbers.Add(r2);

            double z = Math.Sqrt(-2 * Math.Log(r1)) * Math.Cos(2 * Math.PI * r2);
            double x = mean + sd * z;

            if (x >= 0)
            {
                string working = $"{N(mean)} + {N(sd)} × √(−2 ln {N(r1)}) × cos(2π × {N(r2)}) = {N(x)}";
                if (attempt == 1)
                {
                    working = working + " (after 1 negative draw)";
                }
                else if (attempt > 1)
                {
                    working = working + $" (after {attempt} negative draws)";
                }
                return new Variate(x, usedNumbers, working);
            }
        }
        throw new InvalidOperationException("Could not draw a non-negative Normal time. The mean is too small compared with σ.");
    }

    /// <summary>X = −θ × ln(R₁ × R₂ × … × Rₖ)   (the sum of k exponential times)</summary>
    private static Variate Gamma(int k, double theta, IRandomSource random)
    {
        var usedNumbers = new List<double>();
        double product = 1;

        for (int i = 0; i < k; i++)
        {
            double r = NonZero(random);
            usedNumbers.Add(r);
            product = product * r;
        }

        double x = -theta * Math.Log(product);

        string numbers = string.Join(" × ", usedNumbers.Select(N));
        string working = $"−{N(theta)} × ln({numbers}) = {N(x)}";
        return new Variate(x, usedNumbers, working);
    }

    /// <summary>Returns the next R that is not 0, because ln(0) is undefined.</summary>
    private static double NonZero(IRandomSource random)
    {
        for (int i = 0; i < MaxRedraws; i++)
        {
            double r = random.NextR();
            if (r > 0)
            {
                return r;
            }
        }
        throw new InvalidOperationException("The generator keeps producing 0. Choose different LCG constants.");
    }

    /// <summary>A number with up to 4 decimals, for the worked formula.</summary>
    private static string N(double value)
    {
        return Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);
    }
}
