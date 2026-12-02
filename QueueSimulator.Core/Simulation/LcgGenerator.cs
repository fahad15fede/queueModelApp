using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>Gives random numbers R between 0 and 1.</summary>
public interface IRandomSource
{
    double NextR();
}

/// <summary>LCG: xᵢ = (a × xᵢ₋₁ + b) mod m, R = xᵢ / m. The first R comes from x₁.</summary>
public sealed class LcgGenerator : IRandomSource
{
    // m ≤ 2³¹ so a × x + b fits in a long.
    public const long MaxModulus = 2_147_483_648;

    public long A { get; }
    public long B { get; }
    public long M { get; }

    /// <summary>The last x (starts at the seed x₀).</summary>
    public long Current { get; private set; }

    /// <summary>Numbers produced so far.</summary>
    public int Index { get; private set; }

    public LcgGenerator(LcgSettings settings)
    {
        List<ValidationIssueDto> issues = Validate(settings);
        if (issues.Count > 0)
        {
            string message = string.Join(" ", issues.Select(issue => issue.Message));
            throw new ArgumentException(message);
        }

        A = settings.A;
        B = settings.B;
        M = settings.M;
        Current = settings.Seed;
    }

    /// <summary>Works out the next x and R.</summary>
    public LcgRow Next()
    {
        long previous = Current;
        long product = A * previous + B;   // a × xᵢ₋₁ + b
        Current = product % M;             // xᵢ = (a × xᵢ₋₁ + b) mod m
        Index = Index + 1;

        double r = (double)Current / M;    // R = xᵢ / m
        return new LcgRow(Index, previous, product, Current, r);
    }

    public double NextR()
    {
        return Next().R;
    }

    /// <summary>Checks m, a, b and the seed.</summary>
    public static List<ValidationIssueDto> Validate(LcgSettings s)
    {
        var issues = new List<ValidationIssueDto>();

        if (s.M < 2 || s.M > MaxModulus)
        {
            issues.Add(new ValidationIssueDto("lcg.m", $"m must be between 2 and {MaxModulus:N0}."));
            return issues;
        }
        if (s.A < 1 || s.A >= s.M)
        {
            issues.Add(new ValidationIssueDto("lcg.a", "a must be at least 1 and less than m."));
        }
        if (s.B < 0 || s.B >= s.M)
        {
            issues.Add(new ValidationIssueDto("lcg.b", "b must be at least 0 and less than m."));
        }
        if (s.Seed < 0 || s.Seed >= s.M)
        {
            issues.Add(new ValidationIssueDto("lcg.seed", "The seed x₀ must be at least 0 and less than m."));
        }
        return issues;
    }

    /// <summary>Period: after how many numbers the sequence repeats (null if not found).</summary>
    public static long? Period(LcgSettings s, int limit = 200_000)
    {
        // Remember each x; when one comes back, the sequence repeats.
        var firstSeenAt = new Dictionary<long, int>();
        long x = s.Seed;

        for (int step = 0; step <= limit; step++)
        {
            if (firstSeenAt.ContainsKey(x))
            {
                return step - firstSeenAt[x];
            }
            firstSeenAt[x] = step;
            x = (s.A * x + s.B) % s.M;
        }
        return null;
    }
}
