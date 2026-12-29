using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when ai-opponent data is invalid; the message names the bad key or plan.</summary>
public sealed class AiDataException : Exception
{
    public AiDataException(string message)
        : base(message)
    {
    }
}

/// <summary>One attack plan: one or two punches of the chain and a relative weight (used from step 1b).</summary>
public sealed record AiPlan(string Name, IReadOnlyList<ChainPunch> Punches, double Weight);

/// <summary>The AI opponent's tuning, parsed from ai-opponent.json (issue #35, docs/specs/ai-opponent.md). The whole file is validated from step 1a on.</summary>
public sealed record AiTuning(
    int RandomSeed,
    int StartDelayFrames,
    double EngageGapM,
    double ReengageMarginM,
    int ThinkIntervalFrames,
    double AttackChance,
    int TellFrames,
    int FollowUpDelayFrames,
    IReadOnlyList<AiPlan> Plans,
    int BackOffFrames,
    int CooldownFrames,
    int ReactDelayFrames,
    double GuardChance,
    double SlipChance,
    int GuardHoldFrames,
    double CounterChance,
    FighterState CounterPunch,
    int DefenceCooldownFrames,
    double CoreBudgetMs,
    double MaxTickMs)
{
    /// <summary>The active frame count of the jab and the cross from the move data, so a follow-up delay of 0 can be pressed on the last Active tick before Recovery (set by <see cref="Parse"/>).</summary>
    public IReadOnlyDictionary<FighterState, int> PunchActiveFrames { get; init; } = new Dictionary<FighterState, int>();

    /// <summary>The reach of every punch from the move data, so the brain can compare the one gap with the reach of the punch it reads (set by <see cref="Parse"/>).</summary>
    public IReadOnlyDictionary<FighterState, double> PunchReachM { get; init; } = new Dictionary<FighterState, double>();

    /// <summary>
    /// For each slip: the number of ticks after the slip's press tick on which a punch pressed is the first the slip's counter window allows (startup + punchCancelFromActiveFrame - 1;
    /// the press tick is the slip's startup frame 1), from the move data (set by <see cref="Parse"/>).
    /// </summary>
    public IReadOnlyDictionary<FighterState, int> SlipCounterPressTicks { get; init; } = new Dictionary<FighterState, int>();

    /// <summary>
    /// Slice F4 R6, the CPU's minimal whiff punish: counter.aiPunishChance and counter.aiPunishDelayFrames of fight-feel.json and the CPU's effective reach of
    /// <see cref="CounterPunch"/>. Set by the <see cref="Bout"/> (not part of ai-opponent.json); a chance of 0 (the default) means the CPU never punishes and draws nothing.
    /// </summary>
    public double PunishChance { get; init; }

    public int PunishDelayFrames { get; init; }

    public double PunishReachM { get; init; }

    /// <summary>Parses and validates;<paramref name="moves"/> supplies the reach values and the combo table the plans are checked against.</summary>
    public static AiTuning Parse(string json, MoveSet moves)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new AiDataException($"ai-opponent data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var r = doc.RootElement;
            var start = Req(r, "start", "root");
            var approach = Req(r, "approach", "root");
            var stalk = Req(r, "stalk", "root");
            var attack = Req(r, "attack", "root");
            var recover = Req(r, "recover", "root");
            var defence = Req(r, "defence", "root");
            var checks = Req(r, "checks", "root");

            var plans = ParsePlans(Req(attack, "plans", "attack"), moves);
            var smallestReach = double.MaxValue;
            foreach (var plan in plans)
            {
                smallestReach = Math.Min(smallestReach, moves.Get(plan.Punches[0].Move).ReachM);
            }

            var engage = Num(approach, "engageGapM", "approach", moves.MinSeparationM, smallestReach);
            if (engage <= moves.MinSeparationM)
            {
                throw new AiDataException($"approach.engageGapM must be above movement.minSeparationM ({moves.MinSeparationM}), got {engage}");
            }

            var guardChance = Num(defence, "guardChance", "defence", 0, 1);
            var slipChance = Num(defence, "slipChance", "defence", 0, 1);
            if (guardChance + slipChance > 1)
            {
                throw new AiDataException($"defence.guardChance + defence.slipChance must be at most 1, got {guardChance + slipChance}");
            }

            var counterEl = Req(defence, "counterPunch", "defence");
            var counter = counterEl.ValueKind == JsonValueKind.String ? counterEl.GetString() : null;
            var counterState = counter switch
            {
                "jab" => FighterState.Jab,
                "cross" => FighterState.Cross,
                _ => throw new AiDataException($"defence.counterPunch must be \"jab\" or \"cross\", got '{counter}'"),
            };

            return new AiTuning(
                Whole(r, "randomSeed", "root", 0, int.MaxValue),
                Whole(start, "delayFrames", "start", 0, 180),
                engage,
                Num(approach, "reengageMarginM", "approach", 0.02, 0.30),
                Whole(stalk, "thinkIntervalFrames", "stalk", 5, 120),
                Num(stalk, "attackChance", "stalk", 0, 1),
                Whole(attack, "tellFrames", "attack", 6, 40),
                Whole(attack, "followUpDelayFrames", "attack", 0, 6),
                plans,
                Whole(recover, "backOffFrames", "recover", 0, 60),
                Whole(recover, "cooldownFrames", "recover", 20, 180),
                Whole(defence, "reactDelayFrames", "defence", 0, 10),
                guardChance,
                slipChance,
                Whole(defence, "guardHoldFrames", "defence", 10, 90),
                Num(defence, "counterChance", "defence", 0, 1),
                counterState,
                Whole(defence, "cooldownFrames", "defence", 0, 120),
                Num(checks, "coreBudgetMs", "checks", double.Epsilon, double.MaxValue),
                Num(checks, "maxTickMs", "checks", double.Epsilon, double.MaxValue))
            {
                PunchActiveFrames = new Dictionary<FighterState, int>
                {
                    [FighterState.Jab] = moves.Get(FighterState.Jab).ActiveFrames,
                    [FighterState.Cross] = moves.Get(FighterState.Cross).ActiveFrames,
                },
                PunchReachM = new Dictionary<FighterState, double>
                {
                    [FighterState.Jab] = moves.Get(FighterState.Jab).ReachM,
                    [FighterState.Cross] = moves.Get(FighterState.Cross).ReachM,
                    [FighterState.LeadHook] = moves.Get(FighterState.LeadHook).ReachM,
                    [FighterState.RearHook] = moves.Get(FighterState.RearHook).ReachM,
                    [FighterState.LeadUppercut] = moves.Get(FighterState.LeadUppercut).ReachM,
                    [FighterState.RearUppercut] = moves.Get(FighterState.RearUppercut).ReachM,
                },
                SlipCounterPressTicks = new Dictionary<FighterState, int>
                {
                    [FighterState.SlipLeft] = SlipCounterTicks(moves.Get(FighterState.SlipLeft)),
                    [FighterState.SlipRight] = SlipCounterTicks(moves.Get(FighterState.SlipRight)),
                },
            };
        }
    }

    private static int SlipCounterTicks(MoveDef slip) => slip.StartupFrames + slip.PunchCancelFromActiveFrame - 1;

    private static IReadOnlyList<AiPlan> ParsePlans(JsonElement list, MoveSet moves)
    {
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            throw new AiDataException("attack.plans must be a non-empty list");
        }

        var plans = new List<AiPlan>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in list.EnumerateArray())
        {
            var name = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new AiDataException($"attack.plans entry {plans.Count + 1} has no 'name'");
            }

            var where = $"attack.plans '{name}'";
            if (!names.Add(name))
            {
                throw new AiDataException($"{where} has the same name as an earlier plan");
            }

            var weight = Num(item, "weight", where, double.Epsilon, double.MaxValue);
            var punches = Req(item, "punches", where);
            if (punches.ValueKind != JsonValueKind.Array || punches.GetArrayLength() is < 1 or > 2)
            {
                throw new AiDataException($"{where}: punches must be a list of 1 or 2 punches");
            }

            var chain = new List<ChainPunch>();
            foreach (var p in punches.EnumerateArray())
            {
                var parts = (p.ValueKind == JsonValueKind.String ? p.GetString()! : string.Empty).Split(':');
                var move = parts[0] switch
                {
                    "jab" => FighterState.Jab,
                    "cross" => FighterState.Cross,
                    _ => throw new AiDataException($"{where}: punch '{p}' must be jab or cross"),
                };
                var target = parts.Length == 1 || parts[1] == "head" ? PunchTarget.Head : parts[1] == "body" ? PunchTarget.Body : (PunchTarget?)null;
                if (parts.Length > 2 || target is null)
                {
                    throw new AiDataException($"{where}: unknown suffix in '{p}' (use :head or :body)");
                }

                chain.Add(new ChainPunch(move, target.Value));
            }

            if (chain.Count == 2 && !moves.Combos.IsPrefix(chain))
            {
                throw new AiDataException($"{where}: a 2-punch plan must be the start of a combos.list entry of player-moves.json");
            }

            plans.Add(new AiPlan(name, chain, weight));
        }

        return plans;
    }

    private static JsonElement Req(JsonElement parent, string name, string where) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) ? value : throw new AiDataException($"missing '{name}' in {where}");

    private static double Num(JsonElement parent, string name, string where, double min, double max)
    {
        var el = Req(parent, name, where);
        return el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var value) && value >= min && value <= max
            ? value
            : throw new AiDataException($"{where}.{name} must be a number from {min} to {max}, got {el}");
    }

    private static int Whole(JsonElement parent, string name, string where, int min, int max)
    {
        var el = Req(parent, name, where);
        return el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var value) && value >= min && value <= max
            ? value
            : throw new AiDataException($"{where}.{name} must be a whole number from {min} to {max}, got {el}");
    }
}
