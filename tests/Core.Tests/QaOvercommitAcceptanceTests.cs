using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for slice F4 (issue #55, docs/specs/overcommit-counters.md), written from the spec without the developer's test helpers.
/// Frame counts and tuning values come from the shipped data files; the only literals are the validation ranges, which the data file states as text.
/// </summary>
public class QaOvercommitAcceptanceTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly StaminaTuning StaminaData = TestData.Stamina();
    private static readonly HealthRules HealthData = TestData.Health();
    private static readonly OvercommitTuning Rules = TestData.Overcommit();
    private static readonly OvercommitTuning NoPunish = Rules with { AiPunishChance = 0 };
    private static readonly AiTuning Still = TestData.Ai() with { AttackChance = 0, GuardChance = 0, SlipChance = 0 };

    private const double Near = 0.8;
    private const double Far = 2.0;
    private const int P = 20; // the tick the boxer under test presses

    private static readonly FighterState[] Power =
    {
        FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private static readonly FighterState[] All = new[] { FighterState.Jab }.Concat(Power).ToArray();

    private readonly ITestOutputHelper _output;

    public QaOvercommitAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // ---- helpers

    private static Bout Make(double gap, OvercommitTuning? rules, AiTuning? ai = null)
    {
        var bout = new Bout(
            Moves,
            ai ?? Still,
            -gap / 2,
            gap / 2,
            null,
            new StaminaSetup(StaminaData, 5, 5),
            new HealthSetup(HealthData, 5, 5, 5, 5),
            null,
            rules);
        bout.CpuInputOverride = _ => default;
        return bout;
    }

    private static void Tick(Bout bout, bool firstIsPlayer, FighterInput first, FighterInput second)
    {
        var cpu = firstIsPlayer ? second : first;
        bout.CpuInputOverride = _ => cpu;
        bout.Tick(firstIsPlayer ? first : second);
    }

    private static PlayerFighter Of(Bout bout, bool player) => player ? bout.Player : bout.Cpu;

    private static Strike? StrikeBy(Bout bout, bool player) => player ? bout.PlayerStrike : bout.CpuStrike;

    private static FighterInput Press(FighterState move, bool body = false, bool guard = false) => Sim.Press(move, body, guard);

    private static int Extra(FighterState move) => move switch
    {
        FighterState.Cross => Rules.CrossExtraFrames,
        FighterState.LeadHook or FighterState.RearHook => Rules.HookExtraFrames,
        FighterState.LeadUppercut or FighterState.RearUppercut => Rules.UppercutExtraFrames,
        _ => 0,
    };

    private static double CostOf(FighterState move) => StaminaData.Costs.Of(move);

    // ---- AC1

    private static readonly (string Block, string? Sub, string Key, double Min, double Max, bool Whole)[] Keys =
    {
        ("overcommit", "extraRecoveryFrames", "jab", 0, 0, true),
        ("overcommit", "extraRecoveryFrames", "cross", 0, 8, true),
        ("overcommit", "extraRecoveryFrames", "hook", 0, 8, true),
        ("overcommit", "extraRecoveryFrames", "uppercut", 0, 8, true),
        ("overcommit", null, "lurchDeg", 0, 10, false),
        ("counter", null, "damageMult", 1, 2, false),
        ("counter", null, "reactionMult", 1, 1.5, false),
        ("counter", null, "aiPunishChance", 0, 1, false),
        ("counter", null, "aiPunishDelayFrames", 0, 10, true),
    };

    private static JsonObject Parent(JsonNode root, string block, string? sub) => (sub is null ? root[block]! : root[block]![sub]!).AsObject();

    [Fact]
    public void Qa_AC1_EveryKeyIsReadWithItsShippedValue()
    {
        var root = JsonNode.Parse(TestData.FightFeelText())!;
        double Read(string block, string? sub, string key) => Parent(root, block, sub)[key]!.GetValue<double>();

        var expected = new OvercommitTuning(
            (int)Read("overcommit", "extraRecoveryFrames", "cross"),
            (int)Read("overcommit", "extraRecoveryFrames", "hook"),
            (int)Read("overcommit", "extraRecoveryFrames", "uppercut"),
            Read("overcommit", null, "lurchDeg"),
            Read("counter", null, "damageMult"),
            Read("counter", null, "reactionMult"),
            Read("counter", null, "aiPunishChance"),
            (int)Read("counter", null, "aiPunishDelayFrames"));

        Assert.Equal(expected, Rules);
    }

    [Fact]
    public void Qa_AC1_AMissingWrongTypedOrOutOfRangeKeyThrowsNamingIt()
    {
        var cases = 0;
        foreach (var (block, sub, key, min, max, whole) in Keys)
        {
            var path = sub is null ? $"{block}.{key}" : $"{block}.{sub}.{key}";
            var bad = new List<(string What, Action<JsonObject> Edit)>
            {
                ("missing", o => o.Remove(key)),
                ("string", o => o[key] = "1"),
                ("bool", o => o[key] = true),
                ("null", o => o[key] = null),
                ("object", o => o[key] = new JsonObject()),
                ("array", o => o[key] = new JsonArray()),
                ("below", o => o[key] = min - 1),
                ("above", o => o[key] = max + 1),
            };
            if (whole && max > min)
            {
                bad.Add(("fraction", o => o[key] = min + 0.5));
            }

            foreach (var (what, edit) in bad)
            {
                var text = TestData.FightFeelEdited(r => edit(Parent(r, block, sub)));
                var error = Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse(text));
                Assert.True(error.Message.Contains(path, StringComparison.Ordinal), $"{path} {what}: message '{error.Message}'");
                cases++;
            }

            foreach (var edge in new[] { min, max })
            {
                OvercommitTuning.Parse(TestData.FightFeelEdited(r => Parent(r, block, sub)[key] = edge));
            }
        }

        foreach (var (name, edit) in new (string, Action<JsonNode>)[]
        {
            ("overcommit", r => r.AsObject().Remove("overcommit")),
            ("counter", r => r.AsObject().Remove("counter")),
            ("overcommit.extraRecoveryFrames", r => r["overcommit"]!.AsObject().Remove("extraRecoveryFrames")),
        })
        {
            var error = Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse(TestData.FightFeelEdited(edit)));
            Assert.Contains(name.Split('.')[^1], error.Message);
        }

        _output.WriteLine($"{cases} damaged copies rejected");
    }

    // ---- AC21.1

    private enum Miss
    {
        OutOfReach,
        ShortHeadMiss,
        Slipped,
    }

    public static IEnumerable<object[]> Whiffs()
    {
        foreach (var kind in Power)
        {
            foreach (var player in new[] { true, false })
            {
                yield return new object[] { kind, false, player, "OutOfReach" };
                yield return new object[] { kind, true, player, "OutOfReach" };
                yield return new object[] { kind, false, player, "ShortHeadMiss" };
                if (kind == FighterState.Cross)
                {
                    yield return new object[] { kind, false, player, "Slipped" };
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Whiffs))]
    public void Qa_AC21_1_AWhiffedPowerPunchHasTheLongerRecoveryAndIsInWhiffRecoveryOnExactlyThoseTicks(FighterState kind, bool body, bool player, string reason)
    {
        var miss = Enum.Parse<Miss>(reason);
        var bout = Make(miss == Miss.OutOfReach ? Far : Near, NoPunish);
        var boxer = Of(bout, player);
        if (miss == Miss.ShortHeadMiss)
        {
            boxer.HeadReach = (_, _) => false;
        }

        var def = Moves.Get(kind);
        var startup = 0;
        var active = 0;
        var recovery = 0;
        var whiff = 0;
        var slipped = 0;
        for (var tick = 1; tick <= P + 60; tick++)
        {
            var other = miss == Miss.Slipped && tick == P + def.StartupFrames - 5 ? Press(FighterState.SlipLeft) : default;
            Tick(bout, player, tick == P ? Press(kind, body) : default, other);
            slipped += StrikeBy(bout, player) is { Outcome: HitOutcome.Slipped } ? 1 : 0;
            if (boxer.State == kind)
            {
                startup += boxer.Phase == MovePhase.Startup ? 1 : 0;
                active += boxer.Phase == MovePhase.Active ? 1 : 0;
                recovery += boxer.Phase == MovePhase.Recovery ? 1 : 0;
            }

            whiff += boxer.InWhiffRecovery ? 1 : 0;
            Assert.Equal(boxer.State == kind && boxer.Phase == MovePhase.Recovery, boxer.InWhiffRecovery);
        }

        Assert.Equal(miss == Miss.Slipped ? 1 : 0, slipped);
        Assert.Equal(def.StartupFrames, startup);
        Assert.Equal(def.ActiveFrames, active);
        Assert.Equal(def.RecoveryFrames + Extra(kind), recovery);
        Assert.Equal(recovery, whiff);
    }

    /// <summary>R1: a Contact on any Active tick counts, not only the first; and a punch that once touched is no whiff when the gap opens again.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Qa_R1_ContactOnAnyActiveTickIsNotAWhiff(bool player, bool lateContact)
    {
        foreach (var kind in Power)
        {
            var def = Moves.Get(kind);
            var bout = Make(lateContact ? Far : Near, NoPunish);
            var boxer = Of(bout, player);
            var secondActive = P + def.StartupFrames + 1;
            var contacts = 0;
            var recovery = 0;
            for (var tick = 1; tick <= P + 60; tick++)
            {
                if (tick == secondActive)
                {
                    bout.PlacePlayerAtGap(lateContact ? Near : Far);
                }

                Tick(bout, player, tick == P ? Press(kind) : default, default);
                contacts += boxer.Contact != ContactKind.None ? 1 : 0;
                recovery += boxer.State == kind && boxer.Phase == MovePhase.Recovery ? 1 : 0;
                Assert.False(boxer.InWhiffRecovery);
            }

            Assert.Equal(1, contacts);
            Assert.Equal(def.RecoveryFrames, recovery);
        }
    }

    // ---- AC21.2

    /// <summary>With the setup on and off the same input gives the same states and stamina on every tick: nothing is extended or charged.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC21_2_AJabWithAnyResultAndALandedOrBlockedPowerPunchAreNeitherExtendedNorCharged(bool player)
    {
        var cases = new List<(FighterState Kind, bool Body, double Gap, bool ShortMiss, FighterState? Defence, HitOutcome? Expected)>
        {
            (FighterState.Jab, false, Far, false, null, null),
            (FighterState.Jab, true, Far, false, null, null),
            (FighterState.Jab, false, Near, true, null, null),
            (FighterState.Jab, false, Near, false, FighterState.SlipLeft, HitOutcome.Slipped),
            (FighterState.Jab, false, Near, false, FighterState.Guarding, HitOutcome.Blocked),
            (FighterState.Jab, false, Near, false, null, HitOutcome.Landed),
        };
        foreach (var kind in Power)
        {
            cases.Add((kind, false, Near, false, FighterState.Guarding, HitOutcome.Blocked));
            cases.Add((kind, false, Near, false, null, HitOutcome.Landed));
            cases.Add((kind, true, Near, false, null, HitOutcome.Landed));
            cases.Add((kind, true, Near, false, FighterState.Guarding, HitOutcome.Landed));
        }

        foreach (var (kind, body, gap, shortMiss, defence, expected) in cases)
        {
            var on = Make(gap, NoPunish);
            var off = Make(gap, null);
            if (shortMiss)
            {
                Of(on, player).HeadReach = (_, _) => false;
                Of(off, player).HeadReach = (_, _) => false;
            }

            var def = Moves.Get(kind);
            HitOutcome? seen = null;
            var length = 0;
            for (var tick = 1; tick <= P + 60; tick++)
            {
                var mine = tick == P ? Press(kind, body) : default;
                var other = defence == FighterState.Guarding ? new FighterInput(GuardHeld: true)
                    : defence == FighterState.SlipLeft && tick == P + def.StartupFrames - 5 ? Press(FighterState.SlipLeft)
                    : default;
                Tick(on, player, mine, other);
                Tick(off, player, mine, other);
                var a = Of(on, player);
                var b = Of(off, player);
                Assert.Equal((b.State, b.Phase, b.PhaseFrame, b.Stamina!.Current), (a.State, a.Phase, a.PhaseFrame, a.Stamina!.Current));
                Assert.False(a.InWhiffRecovery);
                seen = StrikeBy(on, player)?.Outcome ?? seen;
                length += a.State == kind ? 1 : 0;
            }

            Assert.Equal(expected, seen);
            Assert.Equal(def.TotalFrames, length);
        }
    }

    // ---- AC21.3

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC21_3_WhiffExtraIsPaidOnceOnTheFirstRecoveryTickAndRestartsTheRegenDelay(bool player)
    {
        foreach (var kind in Power)
        {
            var def = Moves.Get(kind);
            var w = P + def.StartupFrames + def.ActiveFrames;
            var on = Make(Far, NoPunish);
            var off = Make(Far, null);
            var onRegen = 0;
            var offRegen = 0;
            double onLast = 0, offLast = 0;
            for (var tick = 1; tick <= w + StaminaData.RegenDelayFrames + 10; tick++)
            {
                var input = tick == P ? Press(kind) : default;
                Tick(on, player, input, default);
                Tick(off, player, input, default);
                var a = Of(on, player).Stamina!.Current;
                var b = Of(off, player).Stamina!.Current;
                if (tick < w)
                {
                    Assert.Equal(b, a);
                }
                else if (tick == w)
                {
                    Assert.Equal(b - StaminaData.Costs.WhiffExtra, a, 9);
                }

                if (tick > w)
                {
                    onRegen = onRegen == 0 && a > onLast ? tick : onRegen;
                    offRegen = offRegen == 0 && b > offLast ? tick : offRegen;
                    Assert.True(a >= onLast, "stamina fell again after the whiff cost");
                }

                onLast = a;
                offLast = b;
            }

            Assert.Equal(w - P, onRegen - offRegen);
        }
    }

    public static IEnumerable<object[]> Cancels()
    {
        foreach (var kind in Power)
        {
            yield return new object[] { "", kind.ToString(), false, FighterState.SlipLeft.ToString(), false };
            yield return new object[] { "", kind.ToString(), false, FighterState.SlipRight.ToString(), false };
        }

        yield return new object[] { "", "LeadHook", false, "Cross", false };
        yield return new object[] { "", "LeadHook", true, "LeadHook", false };
        yield return new object[] { "", "RearUppercut", true, "LeadHook", false };
        yield return new object[] { "Jab", "Cross", false, "Jab", false };
        yield return new object[] { "Jab", "Cross", false, "LeadHook", true };
    }

    /// <summary>
    /// Every Recovery tick of the longer Recovery: a slip or a named follow-up starts on that very tick (as it did before F4 on the same tick),
    /// WhiffRecovery ends there and the cost was paid exactly once.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cancels))]
    public void Qa_AC21_3_ACancelOnAnyRecoveryTickIsLegalEndsWhiffRecoveryAndKeepsTheCost(string opener, string kindName, bool body, string intoName, bool intoBody)
    {
        var kind = Enum.Parse<FighterState>(kindName);
        var into = Enum.Parse<FighterState>(intoName);
        var def = Moves.Get(kind);
        foreach (var player in new[] { true, false })
        {
            for (var k = 1; k <= def.RecoveryFrames + Extra(kind); k++)
            {
                var on = Make(Far, NoPunish);
                var off = Make(Far, null);
                var press = P;
                var skip = 0;
                var openerTick = 0;
                if (opener.Length > 0)
                {
                    var first = Moves.Get(Enum.Parse<FighterState>(opener));
                    openerTick = P - first.StartupFrames - first.ActiveFrames;
                    skip = Moves.FlowSkipFrames;
                }

                var w = press + def.StartupFrames - skip + def.ActiveFrames;
                for (var tick = 1; tick <= w + k - 1; tick++)
                {
                    var input = opener.Length > 0 && tick == openerTick ? Press(Enum.Parse<FighterState>(opener))
                        : tick == press ? Press(kind, body)
                        : tick == w + k - 1 ? Press(into, intoBody)
                        : default;
                    Tick(on, player, input, default);
                    Tick(off, player, input, default);
                }

                var a = Of(on, player);
                Assert.True(a.State == into && a.Phase == MovePhase.Startup, $"{kind} -> {into} at recovery tick {k}: {a.State} {a.Phase}");
                Assert.Equal(into, Of(off, player).State);
                Assert.False(a.InWhiffRecovery);
                Assert.Equal(Of(off, player).Stamina!.Current - StaminaData.Costs.WhiffExtra, a.Stamina!.Current, 9);
            }
        }
    }

    /// <summary>R2 order: an action starting on W latches the condition of the tick before; one tick later it sees the whiff cost.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_R2_AnActionStartingOnWStillUsesTheConditionOfTheTickBefore(bool player)
    {
        var hook = Moves.Get(FighterState.LeadHook);
        var w = P + hook.StartupFrames + hook.ActiveFrames;
        foreach (var offset in new[] { 0, 1 })
        {
            var bout = Make(Far, NoPunish);
            var boxer = Of(bout, player);
            for (var tick = 1; tick <= w + offset; tick++)
            {
                if (tick == P)
                {
                    var stamina = boxer.Stamina!;
                    stamina.Set((StaminaData.TiredShare * stamina.Max) + CostOf(FighterState.LeadHook) + 1);
                }

                Tick(bout, player, tick == P ? Press(FighterState.LeadHook) : tick == w + offset ? Press(FighterState.Cross) : default, default);
            }

            Assert.Equal(FighterState.Cross, boxer.State);
            var fresh = Moves.Get(FighterState.Cross).StartupFrames;
            Assert.Equal(offset == 0 ? fresh : fresh + StaminaData.TiredStartupExtraFrames, boxer.StartupFrames);
        }
    }

    // ---- AC21.4

    [Fact]
    public void Qa_AC21_4_TheC7ResetStartsAfterTheLongerRecovery()
    {
        foreach (var kind in Power)
        {
            var def = Moves.Get(kind);
            var last = P + def.TotalFrames + Extra(kind) - 1; // the last tick of the longer Recovery
            for (var k = 1; k <= Moves.UnnamedResetFrames + 1; k++)
            {
                var bout = Make(Far, NoPunish);
                var started = 0;
                for (var tick = 1; tick <= last + k; tick++)
                {
                    // A second punch of the same kind is never a named follow-up of itself, so it only starts after the reset.
                    Tick(bout, true, tick == P || tick == last + k ? Press(kind) : default, default);
                    started = tick == last + k && bout.Player.State == kind && bout.Player.Phase == MovePhase.Startup ? tick : started;
                }

                Assert.True((started != 0) == (k > Moves.UnnamedResetFrames), $"{kind}: press {k} ticks after the longer Recovery, started {started != 0}");
            }
        }
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void Qa_AC21_4_ThePoseEasesBackOverTheLongerRecoveryWithoutASnap(Stance stance)
    {
        foreach (var kind in Power)
        {
            var normal = Pose(kind, Near, stance);
            var longer = Pose(kind, Far, stance);
            Assert.Equal(normal.Count + Extra(kind), longer.Count);

            double Step(List<double> amounts) => Enumerable.Range(1, amounts.Count - 1).Max(i => Math.Abs(amounts[i] - amounts[i - 1]));

            // Index 0 is the last Active tick; the rest are Recovery ticks. Idle (0) follows.
            Assert.All(longer, a => Assert.InRange(a, 0.0, 1.0));
            for (var i = 1; i < longer.Count; i++)
            {
                Assert.True(longer[i] < longer[i - 1], $"{kind}: the pose does not fall on recovery tick {i}");
            }

            Assert.True(Step(longer) <= Step(normal) + 1e-9, $"{kind}: a bigger step than the normal Recovery");
            Assert.True(longer[^1] <= Step(normal) + 1e-9, $"{kind}: a snap to Idle from {longer[^1]}");
        }
    }

    /// <summary>The punching arm's extension on the last Active tick and every Recovery tick.</summary>
    private static List<double> Pose(FighterState kind, double gap, Stance stance)
    {
        var bout = Make(gap, NoPunish);
        var def = Moves.Get(kind);
        var lastActive = P + def.StartupFrames + def.ActiveFrames - 1;
        var amounts = new List<double>();
        for (var tick = 1; tick <= P + 60; tick++)
        {
            Tick(bout, true, tick == P ? Press(kind) : default, default);
            if (tick >= lastActive && bout.Player.State == kind)
            {
                var blend = PoseBlend.From(bout.Player, Moves, stance);
                amounts.Add(Math.Max(blend.LeftExtend, blend.RightExtend));
            }
        }

        return amounts;
    }

    // ---- AC22.1

    private enum Defender
    {
        WhiffedPower,
        LandedPunch,
        BlockedPunch,
    }

    /// <summary>
    /// The boxer under test (B) starts a punch on tick P; the other (A) is timed so that its Contact falls on every tick from just before P to just
    /// after B's move. A Counter is expected exactly in power Startup and in the longer Recovery of a whiffed power punch.
    /// </summary>
    private int Sweep(FighterState kind, Defender how, bool aIsPlayer, FighterState aKind, bool aBody, StaminaCondition condition)
    {
        var def = Moves.Get(kind);
        var aDef = Moves.Get(aKind);
        var extraStartup = condition switch
        {
            StaminaCondition.Tired => StaminaData.TiredStartupExtraFrames,
            StaminaCondition.Exhausted => StaminaData.ExhaustedStartupExtraFrames,
            _ => 0,
        };
        var share = condition switch
        {
            StaminaCondition.Tired => (StaminaData.TiredShare + StaminaData.ExhaustedShare) / 2,
            StaminaCondition.Exhausted => StaminaData.ExhaustedShare / 2,
            _ => 1.0,
        };
        var startup = def.StartupFrames + extraStartup;
        var whiffs = how == Defender.WhiffedPower && kind != FighterState.Jab;
        var recovery = def.RecoveryFrames + (whiffs ? Extra(kind) : 0);
        var bContact = P + startup;
        var checkedTicks = 0;
        for (var contact = P - 2; contact <= P + startup + def.ActiveFrames + recovery + 2; contact++)
        {
            var aPress = contact - aDef.StartupFrames;
            if (how == Defender.BlockedPunch && aPress <= bContact)
            {
                continue; // A cannot hold the guard up against B's punch and already be throwing
            }

            var bout = Make(Near, NoPunish);
            var b = Of(bout, !aIsPlayer);
            if (how == Defender.WhiffedPower)
            {
                b.HeadReach = (_, _) => false;
            }

            for (var tick = 1; tick <= contact; tick++)
            {
                if (tick == P)
                {
                    b.Stamina!.Set(share * b.Stamina.Max);
                }

                var aInput = tick == aPress ? Press(aKind, aBody) : new FighterInput(GuardHeld: how == Defender.BlockedPunch && tick < aPress);
                Tick(bout, aIsPlayer, aInput, tick == P ? Press(kind) : default);
            }

            var strike = StrikeBy(bout, aIsPlayer);
            var open = kind != FighterState.Jab
                && ((contact >= P && contact < P + startup)
                    || (whiffs && contact >= P + startup + def.ActiveFrames && contact < P + startup + def.ActiveFrames + recovery));
            var where = $"{how} {kind} {condition}, {aKind} {(aBody ? "body" : "head")} by {(aIsPlayer ? "player" : "CPU")}, B tick {contact - P + 1}";
            Assert.True(strike is not null, $"{where}: no contact");
            Assert.True(strike!.Value.Outcome == HitOutcome.Landed, $"{where}: {strike.Value.Outcome}");
            Assert.True(strike.Value.Counter == open, $"{where}: Counter {strike.Value.Counter}, expected {open} (B is {b.State} {b.Phase} {b.PhaseFrame})");
            checkedTicks++;
        }

        return checkedTicks;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC22_1_TheCounterWindowsAreExactlyPowerStartupAndWhiffRecovery(bool aIsPlayer)
    {
        var count = 0;
        foreach (var kind in All)
        {
            foreach (var aKind in All)
            {
                foreach (var aBody in new[] { false, true })
                {
                    foreach (var how in new[] { Defender.WhiffedPower, Defender.LandedPunch, Defender.BlockedPunch })
                    {
                        count += Sweep(kind, how, aIsPlayer, aKind, aBody, StaminaCondition.Fresh);
                    }
                }
            }

            count += Sweep(kind, Defender.WhiffedPower, aIsPlayer, FighterState.Jab, false, StaminaCondition.Tired);
            count += Sweep(kind, Defender.WhiffedPower, aIsPlayer, FighterState.Jab, false, StaminaCondition.Exhausted);
        }

        _output.WriteLine($"{count} contact ticks checked");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC22_1_SlipGuardAndIdleAreNotOpen(bool aIsPlayer)
    {
        var aDef = Moves.Get(FighterState.Jab);
        var slip = Moves.Get(FighterState.SlipLeft);
        foreach (var defence in new[] { "slip", "guard", "idle" })
        {
            foreach (var aBody in new[] { false, true })
            {
                for (var contact = P - 2; contact <= P + slip.TotalFrames + 2; contact++)
                {
                    var bout = Make(Near, NoPunish);
                    for (var tick = 1; tick <= contact; tick++)
                    {
                        var bInput = defence == "guard" ? new FighterInput(GuardHeld: true) : defence == "slip" && tick == P ? Press(FighterState.SlipLeft) : default;
                        Tick(bout, aIsPlayer, tick == contact - aDef.StartupFrames ? Press(FighterState.Jab, aBody) : default, bInput);
                    }

                    Assert.NotNull(StrikeBy(bout, aIsPlayer));
                    Assert.False(StrikeBy(bout, aIsPlayer)!.Value.Counter, $"{defence}, contact tick {contact - P + 1}");
                }
            }
        }
    }

    /// <summary>R3: a flow punch's window is shorter by the flow skip, from its own start tick to before its first Active tick; a slip-then-counter on a slipped cross counts.</summary>
    [Fact]
    public void Qa_AC22_1_AFlowPunchAndASlippedCrossAreOpenOnTheirOwnTicks()
    {
        var jab = Moves.Get(FighterState.Jab);
        var cross = Moves.Get(FighterState.Cross);
        var start = P + jab.StartupFrames + jab.ActiveFrames; // the cross of a One-Two, pressed on the jab's first Recovery tick
        var windowEnd = start + cross.StartupFrames - Moves.FlowSkipFrames - 1;
        for (var contact = start; contact <= windowEnd + 1; contact++)
        {
            var bout = Make(Near, NoPunish);
            for (var tick = 1; tick <= contact; tick++)
            {
                var b = tick == P ? Press(FighterState.Jab) : tick == start ? Press(FighterState.Cross) : default;
                Tick(bout, true, tick == contact - jab.StartupFrames ? Press(FighterState.Jab) : default, b);
            }

            Assert.Equal(contact <= windowEnd, bout.PlayerStrike!.Value.Counter);
        }

        var slipped = Make(Near, NoPunish);
        var counters = new List<Strike>();
        var cancel = Moves.Get(FighterState.SlipLeft);
        var slipPress = P + cross.StartupFrames - 5;
        var counterPress = slipPress + cancel.StartupFrames + cancel.PunchCancelFromActiveFrame - 1;
        for (var tick = 1; tick <= P + 60; tick++)
        {
            var mine = tick == slipPress ? Press(FighterState.SlipLeft) : tick == counterPress ? Press(FighterState.Cross) : default;
            Tick(slipped, true, mine, tick == P ? Press(FighterState.Cross) : default);
            Assert.True(slipped.CpuStrike is null or { Outcome: HitOutcome.Slipped });
            if (slipped.PlayerStrike is { } strike)
            {
                counters.Add(strike);
            }
        }

        Assert.True(Assert.Single(counters).Counter);
    }

    // ---- AC22.2

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC22_2_ACounterTakesDamageMultMoreHealthAndAddsTheBonusPointOnce(bool aIsPlayer)
    {
        foreach (var condition in new[] { 1.0, (StaminaData.TiredShare + StaminaData.ExhaustedShare) / 2, StaminaData.ExhaustedShare / 2 })
        {
            foreach (var kind in All)
            {
                foreach (var body in new[] { false, true })
                {
                    var ordinary = Hit(aIsPlayer, kind, body, condition, counter: false, NoPunish);
                    var countered = Hit(aIsPlayer, kind, body, condition, counter: true, NoPunish);
                    var f2 = Hit(aIsPlayer, kind, body, condition, counter: false, null);

                    Assert.False(ordinary.Counter);
                    Assert.True(countered.Counter);
                    Assert.Equal(f2.Loss, ordinary.Loss, 9);
                    Assert.Equal(f2.Points, ordinary.Points, 9);
                    Assert.Equal(ordinary.Loss * Rules.DamageMult, countered.Loss, 9);
                    Assert.Equal(countered.Loss * HealthData.Health.WearShare, countered.Wear, 9);
                    var weight = body ? HealthData.Scoring.BodyWeight : kind == FighterState.Jab ? HealthData.Scoring.JabWeight : HealthData.Scoring.PowerWeight;
                    Assert.Equal(weight, ordinary.Points, 9);
                    Assert.Equal(weight + HealthData.Scoring.CounterBonus, countered.Points, 9);
                }
            }
        }
    }

    /// <summary>One punch of A on B, who either stands (ordinary) or has just started a rear hook (Counter).</summary>
    private static (double Loss, double Wear, double Points, bool Counter) Hit(bool aIsPlayer, FighterState kind, bool body, double share, bool counter, OvercommitTuning? rules)
    {
        var bout = Make(Near, rules);
        var contact = P + 20;
        var a = Of(bout, aIsPlayer);
        var extra = share >= 1 ? 0 : share > StaminaData.ExhaustedShare ? StaminaData.TiredStartupExtraFrames : StaminaData.ExhaustedStartupExtraFrames;
        var press = contact - Moves.Get(kind).StartupFrames - extra;
        for (var tick = 1; tick <= contact; tick++)
        {
            if (tick == press)
            {
                a.Stamina!.Set(share * a.Stamina.Max);
            }

            Tick(bout, aIsPlayer, tick == press ? Press(kind, body) : default, counter && tick == contact - 2 ? Press(FighterState.RearHook) : default);
        }

        var health = aIsPlayer ? bout.CpuHealth! : bout.PlayerHealth!;
        return (HealthData.Health.Max - health.Current, HealthData.Health.Max - health.Max, aIsPlayer ? bout.PlayerPunchPoints : bout.CpuPunchPoints, StrikeBy(bout, aIsPlayer)!.Value.Counter);
    }

    /// <summary>R4 "Unchanged": the struck boxer's state, timing and stamina are what they were without the setup.</summary>
    [Fact]
    public void Qa_R4_ACounterDoesNotStunOrChargeTheStruckBoxer()
    {
        var on = Make(Near, NoPunish);
        var off = Make(Near, null);
        var counters = 0;
        for (var tick = 1; tick <= P + 60; tick++)
        {
            var a = tick == P ? Press(FighterState.Jab) : default;
            var b = tick == P ? Press(FighterState.RearHook) : default;
            Tick(on, true, a, b);
            Tick(off, true, a, b);
            counters += on.PlayerStrike is { Counter: true } ? 1 : 0;
            Assert.Equal((off.Cpu.State, off.Cpu.Phase, off.Cpu.PhaseFrame, off.Cpu.Stamina!.Current), (on.Cpu.State, on.Cpu.Phase, on.Cpu.PhaseFrame, on.Cpu.Stamina!.Current));
        }

        Assert.Equal(1, counters);
    }

    // ---- AC22.3

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qa_AC22_3_TradesGiveOneCounterToTheFirstPunchAndNoneOnTheSameTick(bool aIsPlayer)
    {
        foreach (var aKind in Power)
        {
            foreach (var bKind in Power)
            {
                for (var lead = -3; lead <= 3; lead++)
                {
                    var aContact = P + 20;
                    var bContact = aContact + lead;
                    var bout = Make(Near, NoPunish);
                    var strikes = new List<(bool ByA, int Tick, bool Counter)>();
                    for (var tick = 1; tick <= aContact + 20; tick++)
                    {
                        Tick(
                            bout,
                            aIsPlayer,
                            tick == aContact - Moves.Get(aKind).StartupFrames ? Press(aKind) : default,
                            tick == bContact - Moves.Get(bKind).StartupFrames ? Press(bKind) : default);
                        if (StrikeBy(bout, aIsPlayer) is { } byA)
                        {
                            strikes.Add((true, tick, byA.Counter));
                        }

                        if (StrikeBy(bout, !aIsPlayer) is { } byB)
                        {
                            strikes.Add((false, tick, byB.Counter));
                        }
                    }

                    var where = $"A {aKind}, B {bKind}, B contact {lead:+0;-0;0}";
                    Assert.True(strikes.Count == 2, $"{where}: {strikes.Count} strikes");
                    var first = Math.Min(aContact, bContact);
                    foreach (var s in strikes)
                    {
                        Assert.True(s.Counter == (lead != 0 && s.Tick == first), $"{where}: the strike by {(s.ByA ? "A" : "B")} on {s.Tick} has Counter {s.Counter}");
                    }
                }
            }
        }
    }

    // ---- AC22.4

    [Fact]
    public void Qa_AC22_4_CounterReactionPeaksAreMultipliedThenCappedWithUnchangedFrameCounts()
    {
        var t = TestData.HitReaction().Reaction;
        var counter = new Strike(ContactKind.Cross, PunchTarget.Head, HitOutcome.Landed, true);
        var bout = Make(Near, NoPunish);
        var mult = bout.ReactionMult(counter);
        Assert.Equal(Rules.ReactionMult, mult);
        Assert.Equal(1.0, bout.ReactionMult(counter with { Counter = false }));

        double[] Run(ContactKind kind, StruckPart part, double peakMult, out int ticks)
        {
            var reaction = new HitReaction(t);
            reaction.Register(kind, part, BodySide.Left, 1, peakMult);
            var max = new double[4];
            ticks = 0;
            while (reaction.IsActive)
            {
                var pose = reaction.Step();
                ticks++;
                max[0] = Math.Max(max[0], pose.HeadPitchDeg);
                max[1] = Math.Max(max[1], Math.Abs(pose.HeadYawDeg));
                max[2] = Math.Max(max[2], pose.TorsoPitchDeg);
                max[3] = Math.Max(max[3], pose.RockBackH);
            }

            return max;
        }

        var caps = new[] { t.Cross.HeadPitchDeg, t.Cross.HeadYawDeg, t.Cross.TorsoPitchDeg, t.Cross.RockBackH }.Select(v => v * t.StackCapShare).ToArray();
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook, ContactKind.LeadUppercut, ContactKind.RearUppercut })
        {
            foreach (var part in new[] { StruckPart.Head, StruckPart.Torso })
            {
                var plain = Run(kind, part, 1.0, out var plainTicks);
                var hard = Run(kind, part, mult, out var hardTicks);
                Assert.Equal(plainTicks, hardTicks);
                for (var i = 0; i < 4; i++)
                {
                    Assert.Equal(Math.Min(plain[i] * mult, caps[i]), hard[i], 9);
                }
            }
        }

        var stacked = new HitReaction(t);
        var random = new AiRandom(5);
        var kinds = new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearUppercut };
        for (var tick = 0; tick < 3000; tick++)
        {
            if (random.Next() < 0.15)
            {
                stacked.Register(kinds[(int)(random.Next() * kinds.Length)], StruckPart.Head, random.Next() < 0.5 ? BodySide.Left : BodySide.Right, 1, mult);
            }

            var pose = stacked.Step();
            Assert.True(pose.HeadPitchDeg <= caps[0] + 1e-9 && Math.Abs(pose.HeadYawDeg) <= caps[1] + 1e-9 && pose.TorsoPitchDeg <= caps[2] + 1e-9 && pose.RockBackH <= caps[3] + 1e-9);
        }
    }

    // ---- R5 (text rules; the label itself is checked by the smoke scene)

    [Fact]
    public void Qa_R5_ANewerCounterReplacesTheTextAndRestartsTheCount()
    {
        var banner = new ContactBanner(Moves.ContactTextFrames);
        banner.ShowCounter(byPlayer: true);
        Assert.Equal("Counter!", banner.Text);
        for (var i = 0; i < 10; i++)
        {
            banner.Tick();
        }

        banner.ShowCounter(byPlayer: false);
        Assert.Equal("CPU Counter!", banner.Text);
        var shown = 0;
        while (banner.IsVisible)
        {
            shown++;
            banner.Tick();
        }

        Assert.Equal(Moves.ContactTextFrames, shown);
    }

    // ---- AC-F4-1

    private sealed record Punishment(int PressTick, int StartTick, int CounterTick, bool Counter, long Draws, AiState Brain);

    /// <summary>The brain drives the CPU at the engage gap; the player's head punch of this kind, pressed on tick 100, is a short miss.</summary>
    private static Punishment Punished(FighterState kind, double cpuStaminaShare = 1.0, Func<int, FighterInput?>? cpuScript = null, int playerPress = 100)
    {
        var bout = Make(Still.EngageGapM, Rules with { AiPunishChance = 1 });
        bout.CpuInputOverride = null;
        bout.Player.HeadReach = (_, _) => false;
        int press = 0, start = 0, hit = 0;
        var counter = false;
        long draws = 0;
        var brain = AiState.Wait;
        for (var tick = 1; tick <= playerPress + 70; tick++)
        {
            if (cpuScript is not null)
            {
                var scripted = cpuScript(tick);
                bout.CpuInputOverride = scripted is { } input ? _ => input : null;
            }

            if (tick == playerPress && cpuStaminaShare < 1)
            {
                bout.Cpu.Stamina!.Set(cpuStaminaShare * bout.Cpu.Stamina.Max);
            }

            var before = bout.Brain.Random.Draws;
            bout.Tick(tick == playerPress ? Press(kind) : default);
            if (bout.Player.InWhiffRecovery && bout.CpuInput.CrossPressed && press == 0 && bout.CpuInputOverride is null)
            {
                press = tick;
                draws = bout.Brain.Random.Draws - before;
                brain = bout.Brain.State;
            }

            if (press != 0 && start == 0 && bout.Cpu.State == FighterState.Cross && bout.Cpu.Phase == MovePhase.Startup && tick >= press)
            {
                start = tick;
            }

            if (press != 0 && hit == 0 && bout.CpuStrike is { } strike)
            {
                hit = tick;
                counter = strike.Counter;
            }
        }

        return new Punishment(press, start, hit, counter, draws, brain);
    }

    private static int W(FighterState kind, int press = 100) => press + Moves.Get(kind).StartupFrames + Moves.Get(kind).ActiveFrames;

    [Fact]
    public void Qa_AC_F4_1_AFreshCpuStartsItsCrossOnWPlusTheDelayAndCountersAllFiveKinds()
    {
        foreach (var kind in Power)
        {
            var result = Punished(kind);
            var expected = W(kind) + Rules.AiPunishDelayFrames;
            Assert.Equal((expected, expected, 1L, AiState.Recover), (result.PressTick, result.StartTick, result.Draws, result.Brain));
            Assert.Equal(expected + Moves.Get(FighterState.Cross).StartupFrames, result.CounterTick);
            Assert.True(result.Counter, $"{kind}: not a Counter");
        }
    }

    /// <summary>R6 "Shipped timing": a Tired CPU is too late for a missed cross, an Exhausted one only catches the rear hook and rear uppercut.</summary>
    [Fact]
    public void Qa_R6_ATiredOrExhaustedCpuIsTooLateForTheShorterWindows()
    {
        foreach (var share in new[] { (StaminaData.TiredShare + StaminaData.ExhaustedShare) / 2, StaminaData.ExhaustedShare / 2 })
        {
            var slow = share > StaminaData.ExhaustedShare ? StaminaData.TiredStartupExtraFrames : StaminaData.ExhaustedStartupExtraFrames;
            foreach (var kind in Power)
            {
                var result = Punished(kind, share);
                var recoveryTick = result.CounterTick - W(kind) + 1;
                Assert.Equal(Rules.AiPunishDelayFrames + Moves.Get(FighterState.Cross).StartupFrames + slow + 1, recoveryTick);
                Assert.Equal(recoveryTick <= Moves.Get(kind).RecoveryFrames + Extra(kind), result.Counter);
            }
        }
    }

    /// <summary>
    /// A CPU fighter scripted to throw <paramref name="cpuPunch"/> on tick 100, then driven by the brain; the player's lead hook misses, timed so that the
    /// punish check falls on tick <paramref name="resetTick"/> of the CPU's own C7 reset (tick 1 is the first tick after its punch).
    /// </summary>
    private static (List<(long Draws, FighterInput Input, FighterState Cpu, AiState Brain)> Seen, int Check) AfterCpuPunch(double chance, FighterState cpuPunch, int resetTick)
    {
        const int CpuPress = 100;
        var total = Moves.Get(cpuPunch).TotalFrames;
        var check = CpuPress + total + resetTick - 1;
        var hook = Moves.Get(FighterState.LeadHook);
        var playerPress = check - Rules.AiPunishDelayFrames - hook.StartupFrames - hook.ActiveFrames;
        var bout = Make(Still.EngageGapM, Rules with { AiPunishChance = chance });
        bout.Player.HeadReach = (_, _) => false;
        var seen = new List<(long, FighterInput, FighterState, AiState)>();
        for (var tick = 1; tick <= check + 40; tick++)
        {
            bout.CpuInputOverride = tick == CpuPress ? _ => Press(cpuPunch) : tick > CpuPress && tick < CpuPress + total ? _ => default : null;
            bout.Tick(tick == playerPress ? Press(FighterState.LeadHook) : default);
            seen.Add((bout.Brain.Random.Draws, bout.CpuInput, bout.Cpu.State, bout.Brain.State));
        }

        return (seen, check);
    }

    public static IEnumerable<object[]> ResetTicks() => Enumerable.Range(2, Moves.UnnamedResetFrames - 1).Select(k => new object[] { k });

    /// <summary>
    /// R6 clarification (after G2): inside its own reset after a cross the CPU cannot start a cross, so there is no draw, no press, no Recover and no later
    /// check: every tick equals a bout whose punish chance is 0.
    /// </summary>
    [Theory]
    [MemberData(nameof(ResetTicks))]
    public void Qa_AC_F4_1_AnIdleCpuInsideItsOwnResetNeitherDrawsNorPunishesNorChecksAgain(int resetTick)
    {
        var (seen, check) = AfterCpuPunch(1, FighterState.Cross, resetTick);
        var (without, _) = AfterCpuPunch(0, FighterState.Cross, resetTick);
        Assert.Equal(FighterState.Idle, seen[check - 2].Cpu); // R6's other fighter condition holds: the brain's view shows it Idle
        Assert.Equal(without, seen);
        Assert.All(seen.Skip(check - 1), s => Assert.Equal((FighterState.Idle, false, AiState.Stalk), (s.Cpu, s.Input.CrossPressed, s.Brain)));
    }

    /// <summary>The other side of the clarification: after the reset, and inside the reset after a jab (the cross is its named follow-up), the punish starts on the check tick.</summary>
    [Fact]
    public void Qa_AC_F4_1_ACpuThatCanStartTheCrossPunishesOnTheCheckTick()
    {
        var cases = new List<(FighterState Punch, int ResetTick)> { (FighterState.Cross, Moves.UnnamedResetFrames + 1) };
        cases.AddRange(Enumerable.Range(2, Moves.UnnamedResetFrames - 1).Select(k => (FighterState.Jab, k)));
        foreach (var (punch, resetTick) in cases)
        {
            var (seen, check) = AfterCpuPunch(1, punch, resetTick);
            var at = seen[check - 1];
            Assert.True(at.Cpu == FighterState.Cross && at.Brain == AiState.Recover && at.Input.CrossPressed, $"{punch}, reset tick {resetTick}: {at}");
            Assert.Equal(1, at.Draws - seen[check - 2].Draws);
        }
    }

    /// <summary>
    /// Black box over random CPU histories (jabs, crosses, slips, guard, so any chain and reset state): the CPU punishes on tick T exactly when it was free
    /// after T - 1 and a cross pressed on T would really start on T (found by replaying the same history and pressing it).
    /// </summary>
    [Fact]
    public void Qa_AC_F4_1_ThePunishHappensExactlyWhenARealCrossPressWouldStart()
    {
        var hook = Moves.Get(FighterState.LeadHook);
        int yes = 0, noInReset = 0, noBusy = 0;
        for (var seed = 1; seed <= 3000; seed++)
        {
            var random = new AiRandom(seed);
            var check = 140 + (int)(random.Next() * 80);
            var script = new FighterInput[check + 1];
            var guardFrom = 100 + (int)(random.Next() * 120);
            for (var tick = 100; tick < check; tick++)
            {
                var r = (int)(random.Next() * 24);
                script[tick] = new FighterInput(
                    GuardHeld: tick >= guardFrom && tick < guardFrom + 25,
                    BodyHeld: random.Next() < 0.3,
                    JabPressed: r is 0 or 1,
                    CrossPressed: r == 2,
                    SlipLeftPressed: r == 3 && random.Next() < 0.3);
            }

            var playerPress = check - Rules.AiPunishDelayFrames - hook.StartupFrames - hook.ActiveFrames;
            (FighterState Before, FighterState After, long Draws, AiState Brain) Replay(FighterInput? atCheck, double chance = 1)
            {
                var bout = Make(Still.EngageGapM, Rules with { AiPunishChance = chance });
                bout.Player.HeadReach = (_, _) => false;
                for (var tick = 1; tick < check; tick++)
                {
                    var input = script[tick];
                    bout.CpuInputOverride = _ => input;
                    bout.Tick(tick == playerPress ? Press(FighterState.LeadHook) : default);
                }

                var before = bout.Cpu.State;
                var draws = bout.Brain.Random.Draws;
                bout.CpuInputOverride = atCheck is { } pressed ? _ => pressed : null;
                bout.Tick(default);
                return (before, bout.Cpu.State, bout.Brain.Random.Draws - draws, bout.Brain.State);
            }

            var real = Replay(Press(FighterState.Cross));
            var brain = Replay(null);
            var free = real.Before is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding;
            var expected = free && real.After == FighterState.Cross;
            var punished = free && brain.After == FighterState.Cross;
            Assert.True(expected == punished, $"seed {seed}, tick {check}: CPU {real.Before}, a real press gives {real.After}, the brain gives {brain.After}");
            if (!expected)
            {
                // Nothing drawn and no Recover: the tick is the one a bout that never punishes has.
                Assert.Equal(Replay(null, 0), brain);
            }

            yes += expected ? 1 : 0;
            noInReset += free && !expected ? 1 : 0;
            noBusy += free ? 0 : 1;
        }

        _output.WriteLine($"3000 histories: {yes} punished, {noInReset} free but in reset, {noBusy} busy");
        Assert.True(yes > 300 && noInReset > 50, $"the histories are too narrow: {yes} punished, {noInReset} in reset");
    }

    /// <summary>In ordinary play with the shipped CPU no punish press is ever late or lost.</summary>
    [Fact]
    public void Qa_AC_F4_1_InOrdinaryPlayEveryPunishPressStartsOnItsOwnTick()
    {
        var presses = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var bout = Ring(seed, Rules);
            var random = new AiRandom(9000 + seed);
            for (var tick = 0; bout.Result is null; tick++)
            {
                var inReach = bout.Gap <= bout.Player.EffectiveReachM(FighterState.Cross);
                var input = seed % 2 == 0 ? Noise(random)
                    : (inReach && tick % 6 == 0 ? Press(All[(int)(6 * random.Next())]) : default) with { MoveAxis = inReach ? 0 : 1 };
                var before = bout.Cpu.State;
                bout.Tick(input);
                if (bout.CpuInput.CrossPressed && bout.Player.InWhiffRecovery && bout.Brain.State == AiState.Recover
                    && before is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding)
                {
                    presses++;
                    Assert.True(bout.Cpu.State == FighterState.Cross && bout.Cpu.Phase == MovePhase.Startup, $"seed {seed}, tick {tick}: pressed from {before}, got {bout.Cpu.State}");
                }
            }
        }

        _output.WriteLine($"{presses} punish presses");
        Assert.True(presses > 200, $"only {presses} punish presses");
    }

    [Fact]
    public void Qa_AC_F4_1_AGuardingCpuPunishesAndAPunchingCpuNeitherDrawsNorPunches()
    {
        var kind = FighterState.RearHook;
        var check = W(kind) + Rules.AiPunishDelayFrames;
        var guarding = Punished(kind, cpuScript: tick => tick < check ? new FighterInput(GuardHeld: true) : null);
        Assert.Equal((check, check), (guarding.PressTick, guarding.StartTick));

        var bout = Make(Still.EngageGapM, Rules with { AiPunishChance = 1 });
        bout.Player.HeadReach = (_, _) => false;
        for (var tick = 1; tick <= check + 30; tick++)
        {
            bout.CpuInputOverride = tick == check - 3 ? _ => Press(FighterState.Jab) : tick < check + 1 ? _ => default : null;
            var before = bout.Brain.Random.Draws;
            bout.Tick(tick == 100 ? Press(kind) : default);
            if (tick == check)
            {
                Assert.Equal(before, bout.Brain.Random.Draws);
            }

            if (tick > check)
            {
                Assert.NotEqual(FighterState.Cross, bout.Cpu.State);
            }
        }
    }

    /// <summary>A whiffed jab, chance 0, a CPU out of reach or a brain still waiting: no draw beyond a chance-0 bout's and no punch.</summary>
    [Theory]
    [InlineData("jab")]
    [InlineData("chance0")]
    [InlineData("out of reach")]
    [InlineData("waiting")]
    public void Qa_AC_F4_1_ABrokenConditionGivesNoDrawAndNoPunch(string broken)
    {
        var press = broken == "waiting" ? 5 : 100;
        var kind = broken == "jab" ? FighterState.Jab : FighterState.RearHook;

        List<(long Draws, FighterState Cpu)> Run(double chance)
        {
            var bout = Make(Still.EngageGapM, Rules with { AiPunishChance = chance });
            bout.CpuInputOverride = null;
            bout.Player.HeadReach = (_, _) => false;
            var seen = new List<(long, FighterState)>();
            for (var tick = 1; tick <= press + 45; tick++)
            {
                if (broken == "out of reach" && tick == press)
                {
                    bout.PlacePlayerAtGap(bout.Cpu.EffectiveReachM(FighterState.Cross) + 0.1);
                }

                bout.Tick(tick == press ? Press(kind) : default);
                seen.Add((bout.Brain.Random.Draws, bout.Cpu.State));
            }

            return seen;
        }

        var none = Run(0);
        var tested = Run(broken == "chance0" ? 0 : 1);
        Assert.Equal(none, tested);
        Assert.DoesNotContain(tested, s => s.Cpu == FighterState.Cross);
    }

    /// <summary>Brain alone: a telling, attacking or defending brain does not punish.</summary>
    [Theory]
    [InlineData(AiState.Tell)]
    [InlineData(AiState.Attack)]
    [InlineData(AiState.Defend)]
    public void Qa_AC_F4_1_ABusyBrainDoesNotPunish(AiState wanted)
    {
        var tuning = Still with
        {
            PunishChance = 1,
            PunishDelayFrames = Rules.AiPunishDelayFrames,
            PunishReachM = 2,
            AttackChance = wanted == AiState.Defend ? 0 : 1,
            GuardChance = wanted == AiState.Defend ? 1 : 0,
            ReactDelayFrames = 0,
        };
        var brain = new AiBrain(tuning);
        var tick = 0;
        var cpu = FighterState.Idle;
        FighterInput Step(bool whiffing, FighterState player = FighterState.Idle)
        {
            tick++;
            var punching = MoveSet.IsPunch(player);
            return brain.Decide(new AiView(Near, cpu, MovePhase.None, 0, player, punching ? MovePhase.Startup : MovePhase.None, punching ? 1 : 0, punching ? PunchTarget.Head : null, tick, false, whiffing));
        }

        for (var i = 0; i <= tuning.StartDelayFrames; i++)
        {
            Step(false);
        }

        if (wanted == AiState.Defend)
        {
            Step(false, FighterState.Jab);
        }
        else
        {
            for (var i = 0; i < 300 && brain.State != wanted; i++)
            {
                Step(false);
            }

            cpu = wanted == AiState.Attack ? FighterState.Guarding : FighterState.Idle;
        }

        Assert.Equal(wanted, brain.State);
        var draws = brain.Random.Draws;
        for (var i = 0; i <= tuning.PunishDelayFrames; i++)
        {
            Assert.False(Step(true).CrossPressed && brain.State == AiState.Recover);
        }

        Assert.Equal(draws, brain.Random.Draws);
    }

    [Fact]
    public void Qa_AC_F4_1_TheShippedChancePunishesAboutThatShareOfAThousandEligibleWhiffs()
    {
        // The Stalk attack roll also draws (even at attack chance 0), so it is pushed out of the way: the only draws left are the punish checks.
        var brain = new AiBrain(Still with { ThinkIntervalFrames = 1_000_000, PunishChance = Rules.AiPunishChance, PunishDelayFrames = Rules.AiPunishDelayFrames, PunishReachM = 2 });
        var tick = 0;
        FighterInput Step(bool whiffing) =>
            brain.Decide(new AiView(Near, FighterState.Idle, MovePhase.None, 0, FighterState.Idle, MovePhase.None, 0, null, ++tick, false, whiffing));

        for (var i = 0; i <= Still.StartDelayFrames; i++)
        {
            Step(false);
        }

        var punished = 0;
        for (var whiff = 0; whiff < 1000; whiff++)
        {
            var before = brain.Random.Draws;
            for (var i = 0; i < 16; i++)
            {
                punished += Step(true).CrossPressed ? 1 : 0;
            }

            Assert.Equal(1, brain.Random.Draws - before);
            for (var i = 0; i < 40; i++)
            {
                Step(false);
            }
        }

        _output.WriteLine($"punished {punished} of 1000");
        Assert.InRange(punished / 1000.0, Rules.AiPunishChance - 0.05, Rules.AiPunishChance + 0.05);
    }

    // ---- AC23 (independent implementation of the two scripts and the measures)

    [Fact]
    public void Qa_AC23_OverSeedsOneToTenPatienceBeatsMashing()
    {
        var anvil = TestData.Roster().FindOrFirst("anvil").Stats;
        var better = 0;
        var m = 0;
        var f = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            (double Dealt, double Taken, int Counters, BoutResult Result) Play(Func<Bout, int, FighterInput> script)
            {
                var bout = new Bout(
                    Moves,
                    TestData.Ai() with { RandomSeed = seed },
                    TestData.Roster().PlayerX,
                    TestData.Roster().OpponentX,
                    null,
                    new StaminaSetup(StaminaData, anvil["stamina"], anvil["stamina"]),
                    new HealthSetup(HealthData with { BoutEnd = new BoutEndTuning(90) }, anvil["power"], anvil["chin"], anvil["power"], anvil["chin"]),
                    new RangeSetup(TestData.Range(), anvil["reach"], anvil["reach"]),
                    Rules);
                var counters = 0;
                for (var t = 0; bout.Result is null; t++)
                {
                    bout.Tick(script(bout, t));
                    counters += bout.CpuStrike?.Counter == true ? 1 : 0;
                }

                return (HealthData.Health.Max - bout.CpuHealth!.Current, HealthData.Health.Max - bout.PlayerHealth!.Current, counters, bout.Result!.Value);
            }

            var random = new AiRandom(1000 + seed);
            var masher = Play((b, t) =>
            {
                var r = b.Player.EffectiveReachM(FighterState.Cross);
                if (b.Gap > r)
                {
                    return new FighterInput(MoveAxis: 1);
                }

                return t % 6 == 0 ? Press(All[(int)Math.Floor(6 * random.Next())]) : default;
            });

            var patient = Play((b, _) =>
            {
                var me = b.Player;
                var cpu = b.Cpu;
                var jabReach = me.EffectiveReachM(FighterState.Jab);
                var held = new FighterInput(GuardHeld: true, MoveAxis: b.Gap > jabReach ? 1 : 0);
                var slipping = me.State is FighterState.SlipLeft or FighterState.SlipRight;
                var busy = slipping || MoveSet.IsPunch(me.State);
                if (slipping && me.Phase == MovePhase.Active && me.PhaseFrame == Moves.Get(me.State).PunchCancelFromActiveFrame - 1 && b.Gap <= me.EffectiveReachM(FighterState.Cross))
                {
                    return held with { CrossPressed = true };
                }

                if (!busy && cpu.State == FighterState.Cross && cpu.Target == PunchTarget.Head && cpu.Phase == MovePhase.Startup
                    && cpu.PhaseFrame <= cpu.StartupFrames - Moves.Get(FighterState.SlipLeft).StartupFrames && b.Gap <= cpu.EffectiveReachM(FighterState.Cross))
                {
                    return held with { SlipLeftPressed = true };
                }

                return !busy && !MoveSet.IsPunch(cpu.State) && b.Gap <= jabReach && me.Stamina!.Condition == StaminaCondition.Fresh ? held with { JabPressed = true } : held;
            });

            better += patient.Dealt * masher.Taken > masher.Dealt * patient.Taken ? 1 : 0;
            m += masher.Counters;
            f += patient.Counters;
            _output.WriteLine($"seed {seed}: masher {masher.Dealt:0.00}/{masher.Taken:0.00} C{masher.Counters} {masher.Result.Winner}; patient {patient.Dealt:0.00}/{patient.Taken:0.00} C{patient.Counters} {patient.Result.Winner}");
        }

        _output.WriteLine($"better {better}/10, M {m}, F {f}");
        Assert.True(better >= 8, $"(a) {better} of 10");
        Assert.True(m >= 10 && m >= 3 * f, $"(b) M {m}, F {f}");
    }

    // ---- AC-F4-2 and R8, AC-F4-3

    private static FighterInput Noise(AiRandom random)
    {
        var r = (int)(random.Next() * 40);
        return new FighterInput(
            MoveAxis: (int)(random.Next() * 3) - 1,
            GuardHeld: random.Next() < 0.25,
            BodyHeld: random.Next() < 0.25,
            JabPressed: r == 0,
            CrossPressed: r == 1,
            LeadHookPressed: r == 2,
            RearHookPressed: r == 3,
            LeadUppercutPressed: r == 4,
            RearUppercutPressed: r == 5,
            SlipLeftPressed: r == 6,
            SlipRightPressed: r == 7);
    }

    private static Bout Ring(int seed, OvercommitTuning? rules, bool range = true)
    {
        var roster = TestData.Roster();
        var anvil = roster.FindOrFirst("anvil").Stats;
        return new Bout(
            Moves,
            TestData.Ai() with { RandomSeed = seed },
            roster.PlayerX,
            roster.OpponentX,
            null,
            new StaminaSetup(StaminaData, anvil["stamina"], anvil["stamina"]),
            new HealthSetup(HealthData, anvil["power"], anvil["chin"], anvil["power"], anvil["chin"]),
            range ? new RangeSetup(TestData.Range(), anvil["reach"], anvil["reach"]) : null,
            rules);
    }

    private static string Snapshot(Bout b)
    {
        static string F(PlayerFighter f) => $"{f.X:R} {f.State} {f.Phase} {f.PhaseFrame} {f.InWhiffRecovery} {f.Stamina!.Current:R}";
        return $"{F(b.Player)}|{F(b.Cpu)}|{b.PlayerStrike}|{b.CpuStrike}|{b.PlayerHealth!.Current:R} {b.CpuHealth!.Current:R} {b.PlayerPunchPoints} {b.CpuPunchPoints}|{b.Brain.State} {b.Brain.Random.Draws}";
    }

    [Fact]
    public void Qa_AC_F4_2_RandomInputIsDeterministicWithTheSetupAndInertWithoutIt()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var a = Ring(seed, Rules);
            var b = Ring(seed, Rules);
            var off = Ring(seed, null);
            var ra = new AiRandom(seed + 70);
            var rb = new AiRandom(seed + 70);
            var rc = new AiRandom(seed + 70);
            var whiffTicks = 0;
            for (var tick = 0; tick < 10800; tick++)
            {
                a.Tick(Noise(ra));
                b.Tick(Noise(rb));
                off.Tick(Noise(rc));
                Assert.Equal(Snapshot(a), Snapshot(b));
                whiffTicks += a.Player.InWhiffRecovery || a.Cpu.InWhiffRecovery ? 1 : 0;
                Assert.False(off.Player.InWhiffRecovery || off.Cpu.InWhiffRecovery);
                Assert.False(off.PlayerStrike?.Counter == true || off.CpuStrike?.Counter == true);
                foreach (var fighter in new[] { off.Player, off.Cpu })
                {
                    Assert.True(!MoveSet.IsTimedMove(fighter.State) || fighter.RecoveryFrames == Moves.Get(fighter.State).RecoveryFrames);
                }
            }

            Assert.True(a.Result is not null || whiffTicks > 0);
        }
    }

    /// <summary>F2's forgiving bands with the setup on, without range (as F2's own tests) and with it (as the game).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Qa_AC_F4_3_TheForgivingBandsOfF2StillHold(bool range)
    {
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        var wins = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            Bout Play(Func<Bout, FighterInput> script)
            {
                var bout = Ring(seed, Rules, range);
                while (bout.Result is null)
                {
                    bout.Tick(script(bout));
                }

                return bout;
            }

            var idle = Play(_ => default).Result!.Value;
            Assert.Equal((BoutMethod.Ko, BoutWinner.Cpu), (idle.Method, idle.Winner));
            Assert.True(idle.EndTick >= 40 * Moves.TickRate, $"seed {seed}: idle player KO'd at tick {idle.EndTick}");

            var turtle = Play(_ => new FighterInput(GuardHeld: true));
            Assert.Equal(BoutMethod.Decision, turtle.Result!.Value.Method);
            Assert.True(turtle.PlayerHealth!.Current > 0);

            var patient = Play(b => new FighterInput(GuardHeld: true, JabPressed: b.Gap <= jabReach && !MoveSet.IsPunch(b.Cpu.State) && !MoveSet.IsPunch(b.Player.State)));
            wins += patient.Result!.Value.Winner == BoutWinner.Player ? 1 : 0;
            _output.WriteLine($"seed {seed}: idle KO at {idle.EndTick / (double)Moves.TickRate:0.0} s, turtle health {turtle.PlayerHealth.Current:0.0}, patient {patient.Result.Value.Winner}");
        }

        Assert.True(wins >= 8, $"the fundamentals script won {wins} of 10");
    }
}
