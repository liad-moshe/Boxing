using System;

namespace Boxing.Core;

/// <summary>
/// One boxer's health (slice F2, docs/specs/health-ko-points.md R1, R3). Health is a real number in 0..<see cref="Max"/>; every loss also wears the max down (never below the floor).
/// Nothing in F2 raises health.
/// </summary>
public sealed class Health
{
    /// <summary>At or below this a boxer is at 0 (R7).</summary>
    public const double Epsilon = 1e-9;

    private readonly HealthTuning _tuning;

    public Health(HealthTuning tuning)
    {
        _tuning = tuning;
        Max = tuning.Max;
        Current = tuning.Max;
    }

    public double Current { get; private set; }

    /// <summary>The worn max health (R3); it only matters once something heals.</summary>
    public double Max { get; private set; }

    /// <summary>Current / <c>health.max</c> (the base max, not the worn one), 0 to 1: what the HUD bar shows (R1).</summary>
    public double Share => Current / _tuning.Max;

    public bool IsEmpty => Current <= 0;

    /// <summary>Takes <paramref name="amount"/> (R2), wears the max (R3) and returns the health actually lost. At or below <see cref="Epsilon"/> the health is set to exactly 0.</summary>
    public double Lose(double amount)
    {
        var lost = Math.Min(Current, Math.Max(0, amount));
        Current -= lost;
        if (Current <= Epsilon)
        {
            Current = 0;
        }

        Max = Math.Max(_tuning.WearFloor, Max - (_tuning.WearShare * lost));
        Current = Math.Min(Current, Max);
        return lost;
    }

    /// <summary>Test hook: sets the health directly (clamped to 0..Max), like <see cref="Stamina.Set"/>.</summary>
    public void Set(double value)
    {
        Current = Math.Min(Max, Math.Max(0, value));
        if (Current <= Epsilon)
        {
            Current = 0;
        }
    }
}
