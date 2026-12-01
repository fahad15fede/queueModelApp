namespace QueueSimulator.Contracts;
/// <summary>
/// Linear Congruential Generator constants: xᵢ = (a·xᵢ₋₁ + b) mod m, R = xᵢ / m.
/// Defaults: m = 123, a = 5, b = 2, x₀ = 73 → 121, 115, 85, 58, …
/// </summary>
public sealed class LcgSettings
{
 public long A { get; set; } = 5;
 public long B { get; set; } = 2;
 public long M { get; set; } = 123;
 public long Seed { get; set; } = 73;
}
