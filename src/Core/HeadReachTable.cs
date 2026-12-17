using System;
using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>
/// The CPU's head-reach table (docs/specs/ai-opponent.md Part X4): for each Head punch kind the CPU throws, the root gap up to which its glove can still
/// touch the player's head. Built once per ring with one limit call per kind (<see cref="Build"/>), so the CPU's <see cref="PlayerFighter.HeadReach"/> check is a
/// plain lookup (<see cref="CanReach"/>) and no geometry is solved in a tick (rule P1). Plain data: it holds no fighter, surface or delegate.
/// </summary>
public sealed class HeadReachTable
{
    /// <summary>The kinds the CPU throws to the head (AC1: jab and cross only), so the only kinds the table needs.</summary>
    public static readonly IReadOnlyList<FighterState> CpuHeadKinds = new[] { FighterState.Jab, FighterState.Cross };

    private readonly Dictionary<FighterState, double> _limits;

    private HeadReachTable(Dictionary<FighterState, double> limits)
    {
        _limits = limits;
    }

    /// <summary>The number of kinds in the table.</summary>
    public int Count => _limits.Count;

    /// <summary>Builds a table calling <paramref name="limitOf"/> exactly once for each kind in <paramref name="kinds"/> (the geometry scan of the adapter).</summary>
    public static HeadReachTable Build(IEnumerable<FighterState> kinds, Func<FighterState, double> limitOf)
    {
        var limits = new Dictionary<FighterState, double>();
        foreach (var kind in kinds)
        {
            limits[kind] = limitOf(kind);
        }

        return new HeadReachTable(limits);
    }

    /// <summary>The root gap up to which a Head punch of this kind reaches the head; NaN for a kind not in the table.</summary>
    public double LimitOf(FighterState move) => _limits.TryGetValue(move, out var limit) ? limit : double.NaN;

    /// <summary>
    /// The lookup for <see cref="PlayerFighter.HeadReach"/>: the same rule as the player's check (<c>gap &lt;= limit + 1e-9</c>). A kind that is not in the table always reaches
    /// (the CPU throws none).
    /// </summary>
    public bool CanReach(FighterState move, double gap) => !_limits.TryGetValue(move, out var limit) || gap <= limit + 1e-9;
}
