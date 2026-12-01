namespace QueueSimulator.Contracts;
/// <summary>One LCG step: xᵢ = (a·xᵢ₋₁ + b) mod m, with the intermediate a·xᵢ₋₁ + b shown for hand checking.</summary>
public sealed record LcgRow(int Index, long Previous, long Product, long X, double R);
/// <summary>One row of the Poisson cumulative-probability lookup table: R in [LookupFrom, Cumulative) gives X.</summary>
public sealed record PoissonRow(int X, double Probability, double Cumulative, double LookupFrom);
