using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when the health, scoring or boutEnd block of fight-feel.json is invalid; the message names the bad key (for example <c>health.headDamage.hook</c>).</summary>
public sealed class HealthDataException : Exception
{
    public HealthDataException(string message)
        : base(message)
    {
    }
}

/// <summary>The health block of data/balance/fight-feel.json (slice F2, docs/specs/health-ko-points.md R1 to R3). Every number of the mechanic comes from here.</summary>
public sealed record HealthTuning(
    bool Enabled,
    double Max,
    int NeutralStat,
    double JabDamage,
    double CrossDamage,
    double HookDamage,
    double UppercutDamage,
    double PowerPerPoint,
    double ChinPerPoint,
    double BodyHealthShare,
    double WearShare,
    double WearMaxLossShare)
{
    /// <summary>The lowest max health wear can leave (R3).</summary>
    public double WearFloor => (1 - WearMaxLossShare) * Max;

    /// <summary>The attacker's power factor (R2).</summary>
    public double PowerFactor(int power) => 1 + ((power - NeutralStat) * PowerPerPoint);

    /// <summary>The defender's chin factor (R2).</summary>
    public double ChinFactor(int chin) => 1 - ((chin - NeutralStat) * ChinPerPoint);

    /// <summary>The head damage of a punch kind before any factor (the key mapping of R2).</summary>
    public double HeadDamage(ContactKind kind) => kind switch
    {
        ContactKind.Jab => JabDamage,
        ContactKind.Cross => CrossDamage,
        ContactKind.LeadHook or ContactKind.RearHook => HookDamage,
        ContactKind.LeadUppercut or ContactKind.RearUppercut => UppercutDamage,
        _ => 0,
    };

    /// <summary>R2: the health a Landed punch takes. <paramref name="counterMult"/> is counter.damageMult for a Counter (slice F4), else 1.</summary>
    public double Damage(ContactKind kind, PunchTarget target, int attackerPower, int defenderChin, double conditionMult, double counterMult = 1.0) =>
        HeadDamage(kind) * PowerFactor(attackerPower) * ChinFactor(defenderChin) * conditionMult * counterMult * (target == PunchTarget.Body ? BodyHealthShare : 1.0);
}

/// <summary>The scoring block (R6, R8): punch-point weights and the ten-point card.</summary>
public sealed record ScoringTuning(
    double JabWeight,
    double PowerWeight,
    double BodyWeight,
    double CounterBonus,
    double EvenMargin,
    int WinnerPoints,
    int LoserPoints,
    int KnockdownDeduct,
    int RoundFloorPoints)
{
    /// <summary>True when every weight is a whole number, so the HUD shows punch points without decimals.</summary>
    public bool WholeWeights =>
        JabWeight == Math.Floor(JabWeight) && PowerWeight == Math.Floor(PowerWeight) && BodyWeight == Math.Floor(BodyWeight) && CounterBonus == Math.Floor(CounterBonus);

    /// <summary>R6: the points of one Landed punch, without <see cref="CounterBonus"/>, which the bout adds for a Counter (slice F4).</summary>
    public double Weight(ContactKind kind, PunchTarget target) =>
        target == PunchTarget.Body ? BodyWeight : kind == ContactKind.Jab ? JabWeight : PowerWeight;

    /// <summary>R8: the round card for the two punch-point totals (player first). Totals within <see cref="EvenMargin"/> give both boxers the winner's points.</summary>
    public (int Player, int Cpu) Card(double player, double cpu)
    {
        if (Math.Abs(player - cpu) <= EvenMargin)
        {
            return (WinnerPoints, WinnerPoints);
        }

        return player > cpu ? (WinnerPoints, LoserPoints) : (LoserPoints, WinnerPoints);
    }
}

/// <summary>The boutEnd block (R4): the length of the one round.</summary>
public sealed record BoutEndTuning(double RoundSeconds)
{
    /// <summary>The round length in bout ticks (a whole number, checked by the parser).</summary>
    public int RoundTicks(int tickRate) => (int)Math.Round(RoundSeconds * tickRate);
}

/// <summary>The three F2 blocks of fight-feel.json, parsed and validated together.</summary>
public sealed record HealthRules(HealthTuning Health, ScoringTuning Scoring, BoutEndTuning BoutEnd)
{
    /// <summary>Parses the health, scoring and boutEnd blocks; <paramref name="statMax"/> is the roster's stat ceiling and <paramref name="tickRate"/> the bout's ticks per second.</summary>
    public static HealthRules Parse(string json, int statMax, int tickRate)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new HealthDataException($"fight-feel data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var health = Get(root, "health", "root");
            var damage = Get(health, "headDamage", "health");
            var enabled = Get(health, "enabled", "health");
            if (enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new HealthDataException("health.enabled must be true or false");
            }

            var tuning = new HealthTuning(
                enabled.GetBoolean(),
                Num(health, "max", 50, 300, "health"),
                (int)Num(health, "neutralStat", 1, statMax, "health", whole: true),
                Num(damage, "jab", 0.5, 25, "health.headDamage"),
                Num(damage, "cross", 0.5, 25, "health.headDamage"),
                Num(damage, "hook", 0.5, 25, "health.headDamage"),
                Num(damage, "uppercut", 0.5, 25, "health.headDamage"),
                Num(health, "powerPerPoint", 0, 0.1, "health"),
                Num(health, "chinPerPoint", 0, 0.1, "health"),
                Num(health, "bodyHealthShare", 0, 1, "health"),
                Num(health, "wearShare", 0, 0.3, "health"),
                Num(health, "wearMaxLossShare", 0, 0.4, "health"));
            for (var stat = 1; stat <= statMax; stat++)
            {
                if (tuning.PowerFactor(stat) is < 0.5 or > 1.5)
                {
                    throw new HealthDataException($"health.powerPerPoint: stat {stat} would give a power factor of {tuning.PowerFactor(stat)}, outside 0.5 to 1.5");
                }

                if (tuning.ChinFactor(stat) is < 0.5 or > 1.5)
                {
                    throw new HealthDataException($"health.chinPerPoint: stat {stat} would give a chin factor of {tuning.ChinFactor(stat)}, outside 0.5 to 1.5");
                }
            }

            var scoring = Get(root, "scoring", "root");
            var jab = Num(scoring, "jabWeight", 0, 5, "scoring");
            var power = Num(scoring, "powerWeight", 0, 5, "scoring");
            var body = Num(scoring, "bodyWeight", 0, 5, "scoring");
            if (jab == 0 && power == 0 && body == 0)
            {
                throw new HealthDataException("scoring.jabWeight, scoring.powerWeight and scoring.bodyWeight must not all be 0");
            }

            var winner = (int)Num(scoring, "winnerPoints", 2, 20, "scoring", whole: true);
            var loser = (int)Num(scoring, "loserPoints", 1, winner - 1, "scoring", whole: true);
            var scoringTuning = new ScoringTuning(
                jab,
                power,
                body,
                Num(scoring, "counterBonus", 0, 5, "scoring"),
                Num(scoring, "evenMargin", 0, 5, "scoring"),
                winner,
                loser,
                (int)Num(scoring, "knockdownDeduct", 0, 3, "scoring", whole: true),
                (int)Num(scoring, "roundFloorPoints", 1, loser, "scoring", whole: true));

            var end = Get(root, "boutEnd", "root");
            var seconds = Num(end, "roundSeconds", 30, 300, "boutEnd");
            var ticks = seconds * tickRate;
            if (Math.Abs(ticks - Math.Round(ticks)) > 1e-9)
            {
                throw new HealthDataException($"boutEnd.roundSeconds x tickRate must be a whole number of ticks, got {ticks}");
            }

            return new HealthRules(tuning, scoringTuning, new BoutEndTuning(seconds));
        }
    }

    private static JsonElement Get(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new HealthDataException($"missing {where}.{name}");
        }

        return value;
    }

    private static double Num(JsonElement parent, string name, double min, double max, string where, bool whole = false)
    {
        var el = Get(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new HealthDataException($"{where}.{name} must be a number");
        }

        if (whole && value != Math.Floor(value))
        {
            throw new HealthDataException($"{where}.{name} must be a whole number, got {value}");
        }

        return value >= min && value <= max ? value : throw new HealthDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }
}
