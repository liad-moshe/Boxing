using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when the stamina block of fight-feel.json is invalid; the message names the bad key (for example <c>stamina.costs.slip</c>).</summary>
public sealed class StaminaDataException : Exception
{
    public StaminaDataException(string message)
        : base(message)
    {
    }
}

/// <summary>Stamina spent when an action starts (docs/specs/stamina-condition.md R2). One cost per kind of hook and of uppercut; <c>WhiffExtra</c> is read here and first spent by slice F4.</summary>
public sealed record StaminaCosts(double Jab, double Cross, double Hook, double Uppercut, double Slip, double BlockedHit, double WhiffExtra)
{
    /// <summary>The cost of starting <paramref name="move"/>; 0 for Idle and the guard states.</summary>
    public double Of(FighterState move) => move switch
    {
        FighterState.Jab => Jab,
        FighterState.Cross => Cross,
        FighterState.LeadHook or FighterState.RearHook => Hook,
        FighterState.LeadUppercut or FighterState.RearUppercut => Uppercut,
        FighterState.SlipLeft or FighterState.SlipRight => Slip,
        _ => 0,
    };
}

/// <summary>The stamina block of data/balance/fight-feel.json (slice F1), parsed and validated. Every number of the mechanic comes from here.</summary>
public sealed record StaminaTuning(
    bool Enabled,
    double BaseMax,
    int NeutralStat,
    double PerStatPointShare,
    StaminaCosts Costs,
    double RegenPerSecond,
    int RegenDelayFrames,
    double RestRegenMult,
    double GuardRegenMult,
    double TiredShare,
    double ExhaustedShare,
    double ConditionHysteresis,
    int TiredStartupExtraFrames,
    int ExhaustedStartupExtraFrames,
    double TiredDamageMult,
    double ExhaustedDamageMult)
{
    /// <summary>Max stamina of a boxer with this stamina stat (R1).</summary>
    public double MaxFor(int stat) => BaseMax * (1 + (stat - NeutralStat) * PerStatPointShare);

    /// <summary>Parses the <c>stamina</c> block of the fight-feel.json text; <paramref name="statMax"/> is the roster's stat ceiling (fighters.json).</summary>
    public static StaminaTuning Parse(string json, int statMax)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new StaminaDataException($"fight-feel data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var block = Get(doc.RootElement, "stamina", "root");
            var costs = Get(block, "costs", "stamina");
            var enabled = Get(block, "enabled", "stamina");
            if (enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new StaminaDataException("stamina.enabled must be true or false");
            }

            var tired = Num(block, "tiredShare", 0.1, 0.6);
            var hysteresis = Num(block, "conditionHysteresis", 0, 0.15);
            var exhausted = Num(block, "exhaustedShare", 0.02, 1);
            if (exhausted + hysteresis > tired)
            {
                throw new StaminaDataException($"stamina.exhaustedShare + stamina.conditionHysteresis must be at most stamina.tiredShare ({tired}), got {exhausted + hysteresis}");
            }

            var tiredFrames = Whole(block, "tiredStartupExtraFrames", 0, 4);
            var exhaustedFrames = Whole(block, "exhaustedStartupExtraFrames", 0, 6);
            if (exhaustedFrames < tiredFrames)
            {
                throw new StaminaDataException($"stamina.exhaustedStartupExtraFrames ({exhaustedFrames}) must not be below stamina.tiredStartupExtraFrames ({tiredFrames})");
            }

            var tiredMult = Num(block, "tiredDamageMult", 0.3, 1);
            var exhaustedMult = Num(block, "exhaustedDamageMult", 0.3, 1);
            if (exhaustedMult > tiredMult)
            {
                throw new StaminaDataException($"stamina.exhaustedDamageMult ({exhaustedMult}) must not be above stamina.tiredDamageMult ({tiredMult})");
            }

            var tuning = new StaminaTuning(
                enabled.GetBoolean(),
                Num(block, "baseMax", 50, 200),
                (int)Num(block, "neutralStat", 1, statMax, whole: true),
                Num(block, "perStatPointShare", 0, 0.08),
                new StaminaCosts(
                    Num(costs, "jab", 0, 30, where: "stamina.costs"),
                    Num(costs, "cross", 0, 30, where: "stamina.costs"),
                    Num(costs, "hook", 0, 30, where: "stamina.costs"),
                    Num(costs, "uppercut", 0, 30, where: "stamina.costs"),
                    Num(costs, "slip", 0, 30, where: "stamina.costs"),
                    Num(costs, "blockedHit", 0, 30, where: "stamina.costs"),
                    Num(costs, "whiffExtra", 0, 30, where: "stamina.costs")),
                Num(block, "regenPerSecond", 1, 40),
                (int)Num(block, "regenDelayFrames", 0, 180, whole: true),
                Num(block, "restRegenMult", 1, 4),
                Num(block, "guardRegenMult", 0, 1),
                tired,
                exhausted,
                hysteresis,
                tiredFrames,
                exhaustedFrames,
                tiredMult,
                exhaustedMult);
            for (var stat = 1; stat <= statMax; stat++)
            {
                if (tuning.MaxFor(stat) < 0.5 * tuning.BaseMax)
                {
                    throw new StaminaDataException($"stamina.perStatPointShare: stat {stat} would give max {tuning.MaxFor(stat)}, below 0.5 x baseMax");
                }
            }

            return tuning;
        }
    }

    private static JsonElement Get(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new StaminaDataException($"missing {where}.{name}");
        }

        return value;
    }

    private static double Num(JsonElement parent, string name, double min, double max, bool whole = false, string where = "stamina")
    {
        var el = Get(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new StaminaDataException($"{where}.{name} must be a number");
        }

        if (whole && value != Math.Floor(value))
        {
            throw new StaminaDataException($"{where}.{name} must be a whole number, got {value}");
        }

        return value >= min && value <= max ? value : throw new StaminaDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }

    private static int Whole(JsonElement parent, string name, int min, int max) => (int)Num(parent, name, min, max, whole: true);
}
