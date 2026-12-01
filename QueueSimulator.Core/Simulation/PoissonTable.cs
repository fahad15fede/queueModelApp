using QueueSimulator.Contracts;

namespace QueueSimulator.Core.Simulation;

/// <summary>
/// Poisson inter-arrival times by table lookup.
///     P(x)          = e^(−λ) × λˣ / x!        for x = 0, 1, 2, …
///     Cumulative(x) = P(0) + P(1) + … + P(x)
///     Lookup(x)     = Cumulative(x − 1)        (Lookup(0) = 0)
/// Rows are added until the cumulative probability reaches 0.9999.
/// A random number R gives the row where Lookup(x) ≤ R &lt; Cumulative(x); that x is the inter-arrival time.
/// </summary>
public static class PoissonTable
{
    public const double Threshold = 0.9999;
    public const double MaxLambda = 100;

    // A table is built once per λ and then reused.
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
                // P(x) = P(x − 1) × λ / x   (the same as e^(−λ) λˣ / x!, without large factorials)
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

    /// <summary>Finds the row whose range [Lookup, Cumulative) contains R. Uses the last row if R is beyond the table.</summary>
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
