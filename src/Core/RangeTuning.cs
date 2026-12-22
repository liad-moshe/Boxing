using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when the rangeBands or reach block of fight-feel.json (or the engage check against it) is invalid; the message names the bad key (for example <c>rangeBands.midMaxM</c>).</summary>
public sealed class RangeDataException : Exception
{
    public RangeDataException(string message)
        : base(message)
    {
    }
}

/// <summary>The range band of a bout (T2 of docs/specs/fight-feel-architecture.md): nearer bands have smaller values, so <c>plain &lt;= previous</c> means "not farther".</summary>
public enum RangeBand
{
    Pocket,
    Mid,
    Outside,
}

/// <summary>The range rules of a bout (slice F3): the tuning and the reach stat of each boxer. A null setup gives no band and base reach for both (the bout is exactly as before F3).</summary>
public readonly record struct RangeSetup(RangeTuning Tuning, int PlayerReach, int CpuReach);

/// <summary>The rangeBands and reach blocks of data/balance/fight-feel.json (slice F3, docs/specs/range-bands-reach.md R1, R2), parsed and validated. Every number of the mechanic comes from here.</summary>
public sealed record RangeTuning(double PocketMaxM, double MidMaxM, double HysteresisM, int NeutralStat, double PerStatPointShare, double MaxShare)
{
    private const double Epsilon = 1e-9;

    private static readonly FighterState[] Punches =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    /// <summary>The reach multiplier of a boxer with this reach stat, fixed for the bout (R2).</summary>
    public double ReachMult(int stat) => 1 + Math.Clamp((stat - NeutralStat) * PerStatPointShare, -MaxShare, MaxShare);

    /// <summary>The band of a gap with no hysteresis (R1).</summary>
    public RangeBand PlainBand(double gap) => gap <= PocketMaxM + Epsilon ? RangeBand.Pocket : gap <= MidMaxM + Epsilon ? RangeBand.Mid : RangeBand.Outside;

    /// <summary>The band after a tick with this gap (R1): a nearer band is entered at its boundary, a farther one only above the boundary plus the hysteresis.</summary>
    public RangeBand Next(RangeBand previous, double gap)
    {
        var plain = PlainBand(gap);
        if (plain <= previous)
        {
            return plain;
        }

        var boundary = previous == RangeBand.Pocket ? PocketMaxM : MidMaxM;
        return gap <= boundary + HysteresisM + Epsilon ? previous : plain;
    }

    /// <summary>E3 (R4): the CPU's Stalk zone (engageGapM + reengageMarginM) must not reach the Outside band; throws naming <c>approach.engageGapM</c> otherwise.</summary>
    public void CheckEngage(AiTuning ai)
    {
        if (ai.EngageGapM + ai.ReengageMarginM > MidMaxM + Epsilon)
        {
            throw new RangeDataException($"approach.engageGapM + approach.reengageMarginM must be at most rangeBands.midMaxM ({MidMaxM}), got {ai.EngageGapM + ai.ReengageMarginM}");
        }
    }

    /// <summary>Parses the <c>rangeBands</c> and <c>reach</c> blocks; <paramref name="moves"/> gives the minimum separation and the base reaches, <paramref name="statMax"/> is the roster's stat ceiling.</summary>
    public static RangeTuning Parse(string json, MoveSet moves, int statMax)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new RangeDataException($"fight-feel data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var bands = Get(doc.RootElement, "rangeBands", "root");
            var reach = Get(doc.RootElement, "reach", "root");
            var hysteresis = Num(bands, "hysteresisM", 0.02, 0.15, "rangeBands");
            var maxShare = Num(reach, "maxShare", 0, 0.08, "reach");
            var longest = 0.0;
            foreach (var punch in Punches)
            {
                longest = Math.Max(longest, moves.Get(punch).ReachM);
            }

            var mid = Num(bands, "midMaxM", Math.Max(1.0, longest * (1 + maxShare) - Epsilon), 1.6, "rangeBands");
            var pocket = Num(bands, "pocketMaxM", moves.MinSeparationM + 0.1, mid, "rangeBands");
            if (pocket + hysteresis >= mid)
            {
                throw new RangeDataException($"rangeBands.pocketMaxM + rangeBands.hysteresisM must be below rangeBands.midMaxM ({mid}), got {pocket + hysteresis}");
            }

            return new RangeTuning(
                pocket,
                mid,
                hysteresis,
                (int)Num(reach, "neutralStat", 1, statMax, "reach", whole: true),
                Num(reach, "perStatPointShare", 0, 0.03, "reach"),
                maxShare);
        }
    }

    private static JsonElement Get(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new RangeDataException($"missing {where}.{name}");
        }

        return value;
    }

    private static double Num(JsonElement parent, string name, double min, double max, string where, bool whole = false)
    {
        var el = Get(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new RangeDataException($"{where}.{name} must be a number");
        }

        if (whole && value != Math.Floor(value))
        {
            throw new RangeDataException($"{where}.{name} must be a whole number, got {value}");
        }

        return value >= min && value <= max ? value : throw new RangeDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }
}
