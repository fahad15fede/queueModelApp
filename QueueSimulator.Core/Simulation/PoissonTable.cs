using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>
/// Poisson lookup table: P(x) = e^(−λ) λˣ / x!, Cumulative = P(0) + … + P(x), Lookup = previous Cumulative.
/// Rows until Cumulative ≥ 0.9999. R in [Lookup, Cumulative) gives the inter-arrival time x.
/// </summary>
public static class PoissonTable
{
    public const double Threshold = 0.9999;
    public const double MaxLambda = 100;

    // Built once per λ, then reused.
    private static readonly Dictionary<double, List<PoissonRow>> SavedTables = new();
    private static readonly object SaveLock = new();

    public static IReadOnlyList<PoissonRow> Build(double lambda)
    {
        if (!(lambda > 0) || lambda > MaxLambda)
        {
            throw new ArgumentOutOfRangeException(nameof(lambda), $"λ must be greater than 0 and at most {MaxLambda}.");
        }

        lock (SaveLock)
        {
            if (SavedTables.ContainsKey(lambda))
            {
                return SavedTables[lambda];
            }

            var rows = new List<PoissonRow>();
            double probability = Math.Exp(-lambda);   // P(0) = e^(−λ)
            double cumulative = 0;
            int x = 0;

            while (true)
            {
                // P(x) = P(x − 1) × λ / x
                if (x > 0)
                {
                    probability = probability * lambda / x;
                }

                double lookup = cumulative;            // previous row's cumulative
                cumulative = cumulative + probability;
                rows.Add(new PoissonRow(x, probability, cumulative, lookup));

                if (cumulative >= Threshold)
                {
                    break;
                }
                x = x + 1;
            }

            SavedTables[lambda] = rows;
            return rows;
        }
    }

    /// <summary>The row where Lookup ≤ R &lt; Cumulative.</summary>
    public static PoissonRow Lookup(IReadOnlyList<PoissonRow> table, double r)
    {
        foreach (PoissonRow row in table)
        {
            if (r < row.Cumulative)
            {
                return row;
            }
        }
        return table[table.Count - 1];
    }
}
