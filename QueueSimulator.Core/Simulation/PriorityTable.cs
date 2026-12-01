using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>
/// Random priorities by Ran# ranges (the same idea as the Poisson lookup table).
/// The cumulative probabilities split 0 … 1 into one range per priority:
/// a random number R in [Lookup, Cumulative) gives that priority.
/// Example with 0.33 / 0.33 / 0.34:  R &lt; 0.33 → 1,  R &lt; 0.66 → 2,  otherwise → 3.
/// </summary>
public static class PriorityTable
{
    public const int MaxLevels = 9;

    // The probabilities may add up to 1 ± 0.001 (for example 0.33 + 0.33 + 0.34).
    private const double Tolerance = 1e-3;

    public static IReadOnlyList<PriorityRow> Build(IReadOnlyList<double> probabilities)
    {
        var rows = new List<PriorityRow>();
        double cumulative = 0;

        for (int i = 0; i < probabilities.Count; i++)
        {
            double from = cumulative;
            cumulative = cumulative + probabilities[i];

            // The last range always ends at 1, so every R gets a priority even with rounded inputs.
            bool isLast = i == probabilities.Count - 1;
            double to = isLast ? 1 : cumulative;

            int priority = i + 1;
            rows.Add(new PriorityRow(priority, probabilities[i], to, from));
        }
        return rows;
    }

    /// <summary>The priority whose range contains R.</summary>
    public static int Lookup(IReadOnlyList<PriorityRow> table, double r)
    {
        foreach (PriorityRow row in table)
        {
            if (r < row.Cumulative)
            {
                return row.Priority;
            }
        }
        return table[table.Count - 1].Priority;
    }

    /// <summary>2 to 9 levels, each probability between 0 and 1, adding up to 1.</summary>
    public static List<ValidationIssueDto> Validate(IReadOnlyList<double>? probabilities)
    {
        var issues = new List<ValidationIssueDto>();

        if (probabilities == null || probabilities.Count < 2 || probabilities.Count > MaxLevels)
        {
            issues.Add(new ValidationIssueDto("priority.probabilities", $"Give a probability for 2 to {MaxLevels} priority levels."));
            return issues;
        }

        foreach (double p in probabilities)
        {
            if (!double.IsFinite(p) || p < 0 || p > 1)
            {
                issues.Add(new ValidationIssueDto("priority.probabilities", "Each priority probability must be between 0 and 1."));
                return issues;
            }
        }

        double sum = probabilities.Sum();
        if (Math.Abs(sum - 1) > Tolerance)
        {
            issues.Add(new ValidationIssueDto("priority.probabilities", $"The priority probabilities must add up to 1 (now {Math.Round(sum, 4)})."));
        }
        return issues;
    }
}
