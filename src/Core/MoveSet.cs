using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>What the player's fighter is doing. Jab, Cross, SlipLeft and SlipRight are the timed moves.</summary>
public enum FighterState
{
    Idle,
    GuardRaising,
    Guarding,
    Jab,
    Cross,
    SlipLeft,
    SlipRight,
    LeadHook,
    RearHook,
    LeadUppercut,
    RearUppercut,
}

/// <summary>Where a timed move is in its timeline. None for Idle and the guard states.</summary>
public enum MovePhase
{
    None,
    Startup,
    Active,
    Recovery,
}

/// <summary>Which side the head moved to during a slip (the boxer's own left or right).</summary>
public enum EvadeSide
{
    None,
    Left,
    Right,
}

/// <summary>A punch that reached the idle opponent on this tick.</summary>
public enum ContactKind
{
    None,
    Jab,
    Cross,
    LeadHook,
    RearHook,
    LeadUppercut,
    RearUppercut,
}

/// <summary>
/// One timed move from the data file. All durations are whole ticks. <paramref name="PunchCancelFromActiveFrame"/> is the Active frame (1-based) from which a
/// slip can already be cancelled into a punch (issue #27); 0 for the punches, which have no such window.
/// </summary>
public sealed record MoveDef(
    int StartupFrames,
    int ActiveFrames,
    int RecoveryFrames,
    double ReachM,
    IReadOnlyList<FighterState> CancelInto,
    int PunchCancelFromActiveFrame = 0)
{
    public int TotalFrames => StartupFrames + ActiveFrames + RecoveryFrames;
}

/// <summary>Pose offsets for the code-driven animation (fractions of fighter height H or width W, and degrees).</summary>
public sealed record VisualTuning(
    double PunchExtendH,
    double CrossTorsoTurnDeg,
    double GuardGloveRaiseH,
    double GuardGloveInwardW,
    double GuardGloveBackH,
    double GuardElbowRaiseShare,
    double GuardElbowInwardShare,
    double SlipHeadDropH,
    double SlipLeanDeg,
    double SlipTurnDeg,
    double LeadHookTorsoTurnDeg = 0,
    double RearHookTorsoTurnDeg = 0,
    double HookArcW = 0,
    double HookElbowLiftH = 0,
    double BentArmMinElbowDeg = 35,
    double LeadUppercutTorsoTurnDeg = 0,
    double RearUppercutTorsoTurnDeg = 0,
    double UppercutDipH = 0,
    double UppercutDipShare = 0.4)
{
    // The punches that turn the torso the way the cross does (rear hand) and the other way (lead hand), see PoseBlend.FullTurnDeg.
    private double SameWayTurnDeg => Math.Max(Math.Max(CrossTorsoTurnDeg, RearHookTorsoTurnDeg), RearUppercutTorsoTurnDeg);

    private double OtherWayTurnDeg => Math.Max(LeadHookTorsoTurnDeg, LeadUppercutTorsoTurnDeg);

    /// <summary>
    /// The full-scale upper-body turn (degrees): the largest turn in one direction plus the largest in the other over every punch turn and the slip
    /// turn (shipped: rear hook 30 + lead hook 20 = 50; the uppercut turns are smaller). The per-tick smoothing limit is a share of it (issue #27).
    /// </summary>
    public double UpperYawRangeDeg => Math.Max(SameWayTurnDeg, SlipTurnDeg) + Math.Max(OtherWayTurnDeg, SlipTurnDeg);

    /// <summary>The same for the pelvis, which follows punch turns only (no slip turn): the largest turn one way plus the largest the other way.</summary>
    public double PunchTurnRangeDeg => SameWayTurnDeg + OtherWayTurnDeg;
}

/// <summary>Thrown when player-moves data is invalid; the message names the bad key.</summary>
public sealed class MoveDataException : Exception
{
    public MoveDataException(string message)
        : base(message)
    {
    }
}

/// <summary>The player's move timings, guard, movement and feedback values, parsed from player-moves.json text.</summary>
public sealed class MoveSet
{
    private static readonly FighterState[] MoveStates =
    {
        FighterState.Jab, FighterState.Cross, FighterState.SlipLeft, FighterState.SlipRight, FighterState.LeadHook, FighterState.RearHook,
        FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    /// <summary>Smallest guard glove raise (fraction of height) that still reads as a guard.</summary>
    public const double MinGuardGloveRaiseH = 0.08;

    /// <summary>Largest allowed combo.unnamedResetFrames (half a second).</summary>
    public const int MaxUnnamedResetFrames = 30;

    private readonly Dictionary<FighterState, MoveDef> _moves;

    private MoveSet(
        int tickRate,
        Dictionary<FighterState, MoveDef> moves,
        int guardRaiseFrames,
        double guardMoveSpeedMultiplier,
        double walkSpeedMps,
        double minX,
        double minSeparationM,
        int contactTextFrames,
        VisualTuning visual,
        Stance defaultStance,
        int inputBufferFrames,
        int maxChainLength,
        int flowSkipFrames,
        int comboLabelFrames,
        bool punchFromGuard,
        bool namedCancelsOnly,
        int unnamedResetFrames,
        ComboTable combos)
    {
        TickRate = tickRate;
        _moves = moves;
        GuardRaiseFrames = guardRaiseFrames;
        GuardMoveSpeedMultiplier = guardMoveSpeedMultiplier;
        WalkSpeedMps = walkSpeedMps;
        MinX = minX;
        MinSeparationM = minSeparationM;
        ContactTextFrames = contactTextFrames;
        Visual = visual;
        DefaultStance = defaultStance;
        InputBufferFrames = inputBufferFrames;
        MaxChainLength = maxChainLength;
        FlowSkipFrames = flowSkipFrames;
        ComboLabelFrames = comboLabelFrames;
        PunchFromGuard = punchFromGuard;
        NamedCancelsOnly = namedCancelsOnly;
        UnnamedResetFrames = unnamedResetFrames;
        Combos = combos;
    }

    public int TickRate { get; }

    public int GuardRaiseFrames { get; }

    public double GuardMoveSpeedMultiplier { get; }

    public double WalkSpeedMps { get; }

    public double MinX { get; }

    public double MinSeparationM { get; }

    public int ContactTextFrames { get; }

    public VisualTuning Visual { get; }

    /// <summary>The stance each Character Select step starts on, and both fighters' stance on a direct ring launch (stance.default).</summary>
    public Stance DefaultStance { get; }

    /// <summary>input.bufferFrames: how long a press that cannot start yet is remembered (one slot).</summary>
    public int InputBufferFrames { get; }

    /// <summary>combo.maxChainLength: the most punches one chain may hold.</summary>
    public int MaxChainLength { get; }

    /// <summary>combo.flowSkipFrames: startup frames skipped by a chained punch that follows a named combination.</summary>
    public int FlowSkipFrames { get; }

    /// <summary>combo.labelFrames: how long the combo name stays on screen.</summary>
    public int ComboLabelFrames { get; }

    /// <summary>guard.punchFromGuard: true lets a punch start out of GuardRaising or Guarding.</summary>
    public bool PunchFromGuard { get; }

    /// <summary>
    /// combo.namedCancelsOnly (playtest fix 1, rule C7): true = a punch cancels a punch's Recovery only when the chain with the new punch starts a combo entry;
    /// false = every cancelInto target cancels (the pre-fix rule, for tests).
    /// </summary>
    public bool NamedCancelsOnly { get; }

    /// <summary>
    /// combo.unnamedResetFrames (rule C7): after a punch plays through its last tick uncancelled, this many ticks accept only a named follow-up of it;
    /// any other punch press waits until they are over. 0 = no reset.
    /// </summary>
    public int UnnamedResetFrames { get; }

    /// <summary>combos.list: the named combinations.</summary>
    public ComboTable Combos { get; }

    /// <summary>True for every punch (Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut).</summary>
    public static bool IsPunch(FighterState state) =>
        state is FighterState.Jab or FighterState.Cross or FighterState.LeadHook or FighterState.RearHook or FighterState.LeadUppercut or FighterState.RearUppercut;

    /// <summary>True for every punch and for SlipLeft and SlipRight.</summary>
    public static bool IsTimedMove(FighterState state) =>
        IsPunch(state) || state is FighterState.SlipLeft or FighterState.SlipRight;

    /// <summary>The timed move for a punch, SlipLeft or SlipRight.</summary>
    public MoveDef Get(FighterState state) =>
        _moves.TryGetValue(state, out var def) ? def : throw new ArgumentException($"{state} is not a timed move", nameof(state));

    /// <summary>Parses and validates the data. <paramref name="playerX"/> and <paramref name="opponentX"/> come from fighters.json (ring).</summary>
    public static MoveSet Parse(string json, double playerX, double opponentX)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new MoveDataException($"player-moves data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var tickRate = WholeNumber(root, "tickRate", "root", 1);

            var stanceText = Require(Require(root, "stance", "root"), "default", "stance");
            var defaultStance = (stanceText.ValueKind == JsonValueKind.String ? StanceRules.Parse(stanceText.GetString()) : null)
                ?? throw new MoveDataException($"stance.default must be \"orthodox\" or \"southpaw\", got {stanceText}");

            var movesEl = Require(root, "moves", "root");
            var moves = new Dictionary<FighterState, MoveDef>();
            foreach (var state in MoveStates)
            {
                moves[state] = ParseMove(movesEl, state);
            }

            var guard = Require(root, "guard", "root");
            var raise = WholeNumber(guard, "raiseFrames", "guard", 1);
            var multiplier = Positive(guard, "moveSpeedMultiplier", "guard");
            var punchFromGuardEl = Require(guard, "punchFromGuard", "guard");
            if (punchFromGuardEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new MoveDataException($"guard.punchFromGuard must be true or false, got {punchFromGuardEl}");
            }

            var inputBuffer = WholeNumber(Require(root, "input", "root"), "bufferFrames", "input", 1);
            var comboEl = Require(root, "combo", "root");
            var maxChain = WholeNumber(comboEl, "maxChainLength", "combo", 2);
            var flowSkip = WholeNumber(comboEl, "flowSkipFrames", "combo", 0);
            var labelFrames = WholeNumber(comboEl, "labelFrames", "combo", 1);
            var namedCancelsOnlyEl = Require(comboEl, "namedCancelsOnly", "combo");
            if (namedCancelsOnlyEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new MoveDataException($"combo.namedCancelsOnly must be true or false, got {namedCancelsOnlyEl}");
            }

            var resetFrames = WholeNumber(comboEl, "unnamedResetFrames", "combo", 0);
            if (resetFrames > MaxUnnamedResetFrames)
            {
                throw new MoveDataException($"combo.unnamedResetFrames must be a whole number of 0 to {MaxUnnamedResetFrames}, got {resetFrames}");
            }

            var smallestStartup = int.MaxValue;
            foreach (var (state, def) in moves)
            {
                if (IsPunch(state))
                {
                    smallestStartup = Math.Min(smallestStartup, def.StartupFrames);
                }
            }

            if (flowSkip >= smallestStartup)
            {
                throw new MoveDataException($"combo.flowSkipFrames must be less than the smallest punch startupFrames ({smallestStartup}), got {flowSkip}");
            }

            var combos = ComboTable.Parse(Require(root, "combos", "root"), maxChain);

            var movement = Require(root, "movement", "root");
            var walk = Positive(movement, "walkSpeedMps", "movement");
            var minSeparation = Positive(movement, "minSeparationM", "movement");
            var minX = Number(movement, "minX", "movement");

            var feedback = Require(root, "feedback", "root");
            var textFrames = WholeNumber(feedback, "contactTextFrames", "feedback", 1);

            var visualEl = Require(root, "visual", "root");
            var visual = new VisualTuning(
                NonNegative(visualEl, "punchExtendH", "visual"),
                NonNegative(visualEl, "crossTorsoTurnDeg", "visual"),
                AtLeast(visualEl, "guardGloveRaiseH", "visual", MinGuardGloveRaiseH),
                NonNegative(visualEl, "guardGloveInwardW", "visual"),
                NonNegative(visualEl, "guardGloveBackH", "visual"),
                NonNegative(visualEl, "guardElbowRaiseShare", "visual"),
                NonNegative(visualEl, "guardElbowInwardShare", "visual"),
                NonNegative(visualEl, "slipHeadDropH", "visual"),
                NonNegative(visualEl, "slipLeanDeg", "visual"),
                NonNegative(visualEl, "slipTurnDeg", "visual"),
                Range(visualEl, "leadHookTorsoTurnDeg", "visual", 5, 35),
                Range(visualEl, "rearHookTorsoTurnDeg", "visual", 5, 35),
                Range(visualEl, "hookArcW", "visual", 0.2, 0.5),
                Range(visualEl, "hookElbowLiftH", "visual", 0.05, 0.15),
                Range(visualEl, "bentArmMinElbowDeg", "visual", 25, 50),
                Range(visualEl, "leadUppercutTorsoTurnDeg", "visual", 5, 35),
                Range(visualEl, "rearUppercutTorsoTurnDeg", "visual", 5, 35),
                Range(visualEl, "uppercutDipH", "visual", 0.03, 0.08),
                Range(visualEl, "uppercutDipShare", "visual", 0.3, 0.5));

            if (minX > playerX)
            {
                throw new MoveDataException($"movement.minX ({minX}) is above ring.playerX ({playerX}); the player must start inside the bounds");
            }

            if (playerX > opponentX - minSeparation)
            {
                throw new MoveDataException(
                    $"ring.playerX ({playerX}) is closer than movement.minSeparationM ({minSeparation}) to ring.opponentX ({opponentX})");
            }

            return new MoveSet(
                tickRate, moves, raise, multiplier, walk, minX, minSeparation, textFrames, visual, defaultStance,
                inputBuffer, maxChain, flowSkip, labelFrames, punchFromGuardEl.GetBoolean(), namedCancelsOnlyEl.GetBoolean(), resetFrames, combos);
        }
    }

    private static MoveDef ParseMove(JsonElement movesEl, FighterState state)
    {
        var text = state.ToString();
        var name = char.ToLowerInvariant(text[0]) + text[1..];
        var where = "moves." + name;
        var el = Require(movesEl, name, "moves");
        var startup = WholeNumber(el, "startupFrames", where, 1);
        var active = WholeNumber(el, "activeFrames", where, 1);
        var recovery = WholeNumber(el, "recoveryFrames", where, 1);
        var isPunch = IsPunch(state);
        var reach = isPunch ? Positive(el, "reachM", where) : 0.0;

        var cancels = new List<FighterState>();
        if (el.TryGetProperty("cancelInto", out var list))
        {
            if (list.ValueKind != JsonValueKind.Array)
            {
                throw new MoveDataException($"{where}.cancelInto must be a list of move names");
            }

            foreach (var item in list.EnumerateArray())
            {
                var target = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                var found = false;
                foreach (var candidate in MoveStates)
                {
                    if (string.Equals(candidate.ToString(), target, StringComparison.OrdinalIgnoreCase))
                    {
                        cancels.Add(candidate);
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    throw new MoveDataException($"{where}.cancelInto has an unknown move name '{target ?? item.ToString()}'");
                }
            }
        }

        var counterFrom = 0;
        if (state is FighterState.SlipLeft or FighterState.SlipRight)
        {
            counterFrom = WholeNumber(el, "punchCancelFromActiveFrame", where, 1);
            if (counterFrom > active)
            {
                throw new MoveDataException($"{where}.punchCancelFromActiveFrame must be 1 to activeFrames ({active}), got {counterFrom}");
            }
        }

        return new MoveDef(startup, active, recovery, reach, cancels, counterFrom);
    }

    private static JsonElement Require(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new MoveDataException($"missing '{name}' in {where}");
        }

        return value;
    }

    private static double Number(JsonElement parent, string name, string where)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new MoveDataException($"{where}.{name} must be a number");
        }

        return value;
    }

    private static double Positive(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value > 0 ? value : throw new MoveDataException($"{where}.{name} must be greater than 0, got {value}");
    }

    private static double Range(JsonElement parent, string name, string where, double min, double max)
    {
        var value = Number(parent, name, where);
        return value >= min && value <= max ? value : throw new MoveDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }

    private static double AtLeast(JsonElement parent, string name, string where, double min)
    {
        var value = Number(parent, name, where);
        return value >= min ? value : throw new MoveDataException($"{where}.{name} must be at least {min} so the guard is visible, got {value}");
    }

    private static double NonNegative(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value >= 0 ? value : throw new MoveDataException($"{where}.{name} must be 0 or more, got {value}");
    }

    private static int WholeNumber(JsonElement parent, string name, string where, int min)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out var value) || value < min)
        {
            throw new MoveDataException($"{where}.{name} must be a whole number of at least {min}, got {el}");
        }

        return value;
    }
}
