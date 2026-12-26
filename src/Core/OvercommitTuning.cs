using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when the overcommit or counter block of fight-feel.json is invalid; the message names the bad key (for example <c>overcommit.extraRecoveryFrames.hook</c>).</summary>
public sealed class OvercommitDataException : Exception
{
    public OvercommitDataException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// The overcommit and counter blocks of data/balance/fight-feel.json (slice F4, docs/specs/overcommit-counters.md), parsed and validated. A bout without this
/// setup has no whiff extension, no extra stamina cost, no Counter and no CPU punish (R8). <c>LurchDeg</c> is parsed only: its pose comes with slice F8.
/// </summary>
public sealed record OvercommitTuning(
    int CrossExtraFrames,
    int HookExtraFrames,
    int UppercutExtraFrames,
    double LurchDeg,
    double DamageMult,
    double ReactionMult,
    double AiPunishChance,
    int AiPunishDelayFrames)
{
    /// <summary>The extra Recovery ticks of a whiffed punch (R2); 0 for the jab, which is exempt.</summary>
    public int ExtraRecoveryFrames(FighterState move) => move switch
    {
        FighterState.Cross => CrossExtraFrames,
        FighterState.LeadHook or FighterState.RearHook => HookExtraFrames,
        FighterState.LeadUppercut or FighterState.RearUppercut => UppercutExtraFrames,
        _ => 0,
    };

    public static OvercommitTuning Parse(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new OvercommitDataException($"fight-feel data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var overcommit = Get(doc.RootElement, "overcommit", "root");
            var extra = Get(overcommit, "extraRecoveryFrames", "overcommit");
            const string ExtraPath = "overcommit.extraRecoveryFrames";
            Num(extra, "jab", 0, 0, ExtraPath, whole: true);
            var counter = Get(doc.RootElement, "counter", "root");
            return new OvercommitTuning(
                (int)Num(extra, "cross", 0, 8, ExtraPath, whole: true),
                (int)Num(extra, "hook", 0, 8, ExtraPath, whole: true),
                (int)Num(extra, "uppercut", 0, 8, ExtraPath, whole: true),
                Num(overcommit, "lurchDeg", 0, 10, "overcommit"),
                Num(counter, "damageMult", 1, 2, "counter"),
                Num(counter, "reactionMult", 1, 1.5, "counter"),
                Num(counter, "aiPunishChance", 0, 1, "counter"),
                (int)Num(counter, "aiPunishDelayFrames", 0, 10, "counter", whole: true));
        }
    }

    private static JsonElement Get(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new OvercommitDataException($"missing {where}.{name}");
        }

        return value;
    }

    private static double Num(JsonElement parent, string name, double min, double max, string where, bool whole = false)
    {
        var el = Get(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new OvercommitDataException($"{where}.{name} must be a number");
        }

        if (whole && value != Math.Floor(value))
        {
            throw new OvercommitDataException($"{where}.{name} must be a whole number, got {value}");
        }

        return value >= min && value <= max ? value : throw new OvercommitDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }
}
