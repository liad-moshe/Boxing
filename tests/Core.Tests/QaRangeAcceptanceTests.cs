using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #53 (slice F3, docs/specs/range-bands-reach.md), written independently of the developer's RangeBandTests and RangeReachTests.
/// The edge-of-reach tests (AC-F3-5) run a real bout with the head-reach checks wired the way the Godot adapters wire them and check the Core glove
/// pose on every tick. They do not replace an engine check: no Godot node is built here.
/// </summary>
public class QaRangeAcceptanceTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly RangeTuning Range = TestData.Range();
    private static readonly StaminaTuning Stamina = TestData.Stamina();
    private static readonly AiTuning Still = TestData.AiNoDefence() with { AttackChance = 0 };
    private static readonly FighterState[] Kinds =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private readonly ITestOutputHelper _output;

    public QaRangeAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static FighterDef Def(string id) => Roster.Fighters.First(f => f.Id == id);

    private static int ReachStat(string id) => Def(id).Stats["reach"];

    private static Bout NewBout(double gap, string playerId, string cpuId, AiTuning? ai = null, StaminaTuning? stamina = null, Func<double, double, double>? probe = null) =>
        new(Moves, ai ?? Still, -gap / 2, gap / 2, probe, new StaminaSetup(stamina ?? Stamina, 5, 5), null, new RangeSetup(Range, ReachStat(playerId), ReachStat(cpuId)));

    private static PunchContact ContactOn(FighterDef struck, double pivot) =>
        new(Tuning.Contact, Tuning.Aim, BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth), 1, pivot);

    /// <summary>The bent-arm shape the adapter gives a hook or an uppercut (FightController.HookStyleOf); null for the straights.</summary>
    private static HookStyle? StyleOf(FighterState kind, FighterDef attacker, ArmRest arm, PunchContact contact, double arc, bool startup) => kind switch
    {
        FighterState.LeadHook or FighterState.RearHook =>
            HookStyle.For(Moves.Visual, Roster.BaseHeight * attacker.Look.HeightScale, Roster.BaseWidth * attacker.Look.WidthScale, arc, arm.UpperLength),
        FighterState.LeadUppercut or FighterState.RearUppercut =>
            HookStyle.ForUppercut(Moves.Visual, Roster.BaseHeight * attacker.Look.HeightScale, arm.UpperLength, contact.LegalFloorY(arm, default), startup),
        _ => null,
    };

    // ------------------------------------------------------------------ AC-F3-5 (Core part)

    public static IEnumerable<object[]> EdgeCases()
    {
        foreach (var (playerId, cpuId) in new[] { ("ghost", "anvil"), ("anvil", "ghost"), ("ghost", "ghost") })
        {
            foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
            {
                yield return new object[] { playerId, cpuId, stance, true };
                yield return new object[] { playerId, cpuId, stance, false };
            }
        }
    }

    [Theory]
    [MemberData(nameof(EdgeCases))]
    public void Qa_AC_F3_5_AtTheEdgeOfLiveReachTheGloveStopsOnTheSurfaceForEveryPunch(string playerId, string cpuId, Stance stance, bool playerThrows)
    {
        var (attacker, struck) = playerThrows ? (Def(playerId), Def(cpuId)) : (Def(cpuId), Def(playerId));
        var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
        var kinds = playerThrows ? Kinds : new[] { FighterState.Jab, FighterState.Cross };
        var problems = new List<string>();
        foreach (var kind in kinds)
        {
            var (arm, pivot) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(kind, stance));
            var contact = ContactOn(struck, pivot);
            var upper = new UpperState(PoseBlend.FullTurnDeg(kind, Moves.Visual, stance), default);
            var effective = Moves.Get(kind).ReachM * Range.ReachMult(attacker.Stats["reach"]);
            var limit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, effective, StyleOf(kind, attacker, arm, contact, 0, false));
            foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
            {
                foreach (var gap in new[] { effective, effective - 0.01 })
                {
                    var who = $"{attacker.Id}->{struck.Id} {(playerThrows ? "player" : "CPU")} {stance} {kind} {target} gap {gap:0.0000}";
                    var bout = NewBout(gap, playerId, cpuId);
                    var thrower = playerThrows ? bout.Player : bout.Cpu;
                    if (playerThrows)
                    {
                        thrower.HeadReach = (_, g) => g <= limit + 1e-9;
                    }
                    else
                    {
                        thrower.HeadReach = HeadReachTable.Build(HeadReachTable.CpuHeadKinds, k =>
                        {
                            var (a, p) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(k, stance));
                            return ContactOn(struck, p).HeadReachLimit(a, default, new UpperState(PoseBlend.FullTurnDeg(k, Moves.Visual, stance), default), Moves.MinSeparationM, thrower.EffectiveReachM(k));
                        }).CanReach;
                    }

                    var lands = target == PunchTarget.Body || gap <= limit + 1e-9;
                    bout.CpuInputOverride = view => !playerThrows && view.Tick == 1 ? Sim.Press(kind, body: target == PunchTarget.Body) : default;
                    var contacts = 0;
                    var side = StanceRules.PunchSide(kind, stance);
                    for (var tick = 1; tick <= 60; tick++)
                    {
                        bout.Tick(playerThrows && tick == 1 ? Sim.Press(kind, body: target == PunchTarget.Body) : default);
                        if (thrower.State != kind)
                        {
                            continue;
                        }

                        Assert.True(thrower.PunchInReach, $"{who}: the punch is out of rule reach at its own effective reach");
                        var blend = PoseBlend.From(thrower, Moves, stance);
                        var amount = side == BodySide.Left ? blend.LeftExtend : blend.RightExtend;
                        var startup = thrower.Phase == MovePhase.Startup;
                        var ruleGap = bout.Gap;
                        var plan = contact.Plan(arm, ruleGap, default, upper, target, StyleOf(kind, attacker, arm, contact, 0, false));
                        var style = StyleOf(kind, attacker, arm, contact, blend.HookArc, startup)?.WithPlan(plan);
                        var pose = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * amount, default, plan.AimDyM, new Clearance(ruleGap, default), style);
                        var centre = PunchContact.GloveCentre(arm, pose);
                        var front = PunchContact.GloveFront(arm, pose).X;

                        if (plan.Stretch > Tuning.Contact.MaxArmStretch + 1e-9)
                        {
                            problems.Add($"{who}: stretch {plan.Stretch:0.000} above maxArmStretch");
                        }

                        var depth = surface.DeepestDepth(centre.Y, default);
                        if (!double.IsNaN(depth) && front - (ruleGap - depth) > Tuning.Contact.PenetrationToleranceM + 0.01)
                        {
                            problems.Add($"{who}: glove {front - (ruleGap - depth):0.0000} m inside at blend {amount:0.00}");
                        }

                        if (thrower.Contact != ContactKind.None)
                        {
                            contacts++;
                            var error = front - (ruleGap - surface.Depth(target.Part(), centre.Y, default));
                            if (!(error <= Tuning.Contact.PenetrationToleranceM + 0.01 && -error <= Tuning.Contact.TouchToleranceM + 0.01))
                            {
                                problems.Add($"{who}: on the contact tick the glove front is {error:0.0000} m inside (negative: short of) the {target}");
                            }
                        }
                    }

                    if (contacts != (lands ? 1 : 0))
                    {
                        problems.Add($"{who}: {contacts} contacts, expected {(lands ? 1 : 0)} (head-reach limit {limit:0.0000})");
                    }
                }
            }

            _output.WriteLine($"{attacker.Id}->{struck.Id} {stance} {kind}: effective reach {effective:0.0000}, head-reach limit {limit:0.0000}");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Distinct().Take(30)));
    }

    // ------------------------------------------------------------------ AC13.2: Contact on the FIRST Active tick, outcome Landed, every kind

    [Fact]
    public void Qa_AC13_2_EveryKindAtTheMidpointGapLandsOnTheFirstActiveTickForGhostOnly()
    {
        foreach (var kind in Kinds)
        {
            var reach = Moves.Get(kind).ReachM;
            var gap = (reach + (reach * Range.ReachMult(ReachStat("ghost")))) / 2;
            foreach (var (playerId, cpuId) in new[] { ("ghost", "anvil"), ("anvil", "ghost") })
            {
                foreach (var playerThrows in new[] { true, false })
                {
                    var throwerId = playerThrows ? playerId : cpuId;
                    var bout = NewBout(gap, playerId, cpuId);
                    bout.CpuInputOverride = view => !playerThrows && view.Tick == 1 ? Sim.Press(kind, body: true) : default;
                    var thrower = playerThrows ? bout.Player : bout.Cpu;
                    var sawFirstActive = false;
                    for (var tick = 1; tick <= 40; tick++)
                    {
                        bout.Tick(playerThrows && tick == 1 ? Sim.Press(kind, body: true) : default);
                        var strike = playerThrows ? bout.PlayerStrike : bout.CpuStrike;
                        var firstActive = thrower.State == kind && thrower.Phase == MovePhase.Active && thrower.PhaseFrame == 1;
                        sawFirstActive |= firstActive;
                        if (firstActive && throwerId == "ghost")
                        {
                            Assert.Equal(HitOutcome.Landed, strike!.Value.Outcome);
                        }
                        else
                        {
                            Assert.Null(strike);
                        }
                    }

                    Assert.True(sawFirstActive, $"{kind} never reached Active");
                }
            }
        }
    }

    // ------------------------------------------------------------------ AC-F3-2: every punch kind, and no leak between bouts

    [Fact]
    public void Qa_AC_F3_2_TheCpuReadsEveryGhostPunchKindAtItsFarEdgeAndNoAnvilPunchThere_AndTheSharedTuningIsNotChanged()
    {
        var ai = TestData.Ai() with { AttackChance = 0 };
        var press = ai.StartDelayFrames + 5;

        int Draws(string playerId, FighterState kind, double gap, bool body)
        {
            var bout = NewBout(gap, playerId, "anvil", ai, probe: (_, _) => gap);
            bout.CpuInputOverride = _ => default;
            for (var tick = 1; tick <= press + ai.ReactDelayFrames; tick++)
            {
                bout.Tick(tick == press ? Sim.Press(kind, body: body) : default);
            }

            return bout.Brain.Random.Draws;
        }

        foreach (var kind in Kinds)
        {
            var reach = Moves.Get(kind).ReachM;
            var gap = (reach + (reach * Range.ReachMult(ReachStat("ghost")))) / 2;
            foreach (var body in new[] { false, true })
            {
                Assert.True(Draws("ghost", kind, gap, body) >= 1, $"Ghost {kind} body {body}: no read");
                Assert.Equal(0, Draws("anvil", kind, gap, body));
                Assert.True(Draws("anvil", kind, reach, body) >= 1, $"Anvil {kind} body {body} at base reach: no read");
            }

            Assert.Equal(reach, ai.PunchReachM[kind]);
        }
    }

    // ------------------------------------------------------------------ AC1.2 (E3) from a data copy, and the edges of the rule

    [Fact]
    public void Qa_AC1_2_E3_AnAiFileCopyWithAStalkZoneAboveMidMaxThrowsAndOneExactlyOnItDoesNot()
    {
        var setup = new RangeSetup(Range, 5, 5);
        var tooWide = AiTuning.Parse(
            TestData.AiEdited(r =>
            {
                r["approach"]!["engageGapM"] = 1.05;
                r["approach"]!["reengageMarginM"] = 0.30;
            }),
            Moves);
        Assert.True(tooWide.EngageGapM + tooWide.ReengageMarginM > Range.MidMaxM);
        var ex = Assert.Throws<RangeDataException>(() => new Bout(Moves, tooWide, -1.5, 1.5, null, null, null, setup));
        Assert.Contains("approach.engageGapM", ex.Message);

        var exact = tooWide with { EngageGapM = Range.MidMaxM - 0.30 };
        _ = new Bout(Moves, exact, -1.5, 1.5, null, null, null, setup);
    }

    // ------------------------------------------------------------------ AC-F3-1: the CPU, GuardRaising and Guarding, a punch ending

    [Fact]
    public void Qa_AC_F3_1_TheCpuGetsNoRestMultiplierWhilePunchingAndGetsItBackWhenThePunchEnds_AndGuardStacksInBothGuardStates()
    {
        var noDelay = Stamina with { RegenDelayFrames = 0 };
        var perTick = noDelay.RegenPerSecond / Moves.TickRate;
        var outside = Range.MidMaxM + 0.5;

        var bout = NewBout(0.9, "anvil", "anvil", stamina: noDelay, probe: (_, _) => outside);
        var cpuInput = default(FighterInput);
        bout.CpuInputOverride = _ => cpuInput;
        var meter = bout.Cpu.Stamina!;
        meter.Set(0.4 * meter.Max);
        cpuInput = Sim.Press(FighterState.Cross);
        var punchTicks = 0;
        var freeTicksAfter = 0;
        for (var tick = 1; tick <= 60 && freeTicksAfter < 3; tick++)
        {
            var before = meter.Current;
            bout.Tick(default);
            cpuInput = default;
            var delta = meter.Current - before;
            if (MoveSet.IsPunch(bout.Cpu.State))
            {
                punchTicks++;
                if (punchTicks > 1)
                {
                    Assert.Equal(perTick, delta, 9);
                }
            }
            else
            {
                freeTicksAfter++;
                Assert.Equal(perTick * noDelay.RestRegenMult, delta, 9);
            }
        }

        Assert.True(punchTicks > 1 && freeTicksAfter == 3);

        var guard = NewBout(0.9, "anvil", "anvil", stamina: noDelay, probe: (_, _) => outside);
        guard.CpuInputOverride = _ => default;
        var player = guard.Player.Stamina!;
        player.Set(0.4 * player.Max);
        var states = new HashSet<FighterState>();
        for (var tick = 1; tick <= 30; tick++)
        {
            var before = player.Current;
            guard.Tick(new FighterInput(GuardHeld: true));
            states.Add(guard.Player.State);
            Assert.Equal(perTick * noDelay.RestRegenMult * noDelay.GuardRegenMult, player.Current - before, 9);
        }

        Assert.Contains(FighterState.GuardRaising, states);
        Assert.Contains(FighterState.Guarding, states);
    }

    // ------------------------------------------------------------------ AC-F3-4: determinism on the shipped values, and the tick budget with F3 on

    private static List<string> ShippedTrace(AiTuning ai, bool health, int ticks)
    {
        var (player, cpu) = (Def("ghost"), Def("anvil"));
        var bout = new Bout(
            Moves,
            ai,
            Roster.PlayerX,
            Roster.OpponentX,
            null,
            new StaminaSetup(Stamina, player.Stats["stamina"], cpu.Stats["stamina"]),
            health ? new HealthSetup(TestData.Health(), player.Stats["power"], player.Stats["chin"], cpu.Stats["power"], cpu.Stats["chin"]) : null,
            new RangeSetup(Range, player.Stats["reach"], cpu.Stats["reach"]));
        var rng = new Random(5353);
        var trace = new List<string>(ticks);
        for (var t = 0; t < ticks; t++)
        {
            var roll = rng.Next(30);
            bout.Tick(new FighterInput(MoveAxis: (t / 90 % 3) - 1, GuardHeld: rng.Next(20) == 0, JabPressed: roll == 0, CrossPressed: roll == 1));
            trace.Add($"{bout.Band} {bout.Gap:R} {bout.Player.EffectiveReachM(FighterState.Jab):R} {bout.Cpu.EffectiveReachM(FighterState.Jab):R} "
                + $"{bout.Player.Stamina!.Current:R} {bout.Cpu.Stamina!.Current:R} {bout.PlayerHealth?.Current:R} {bout.CpuHealth?.Current:R} {bout.PlayerPunchPoints} {bout.CpuPunchPoints} {bout.Result?.Method}");
        }

        return trace;
    }

    [Fact]
    public void Qa_AC_F3_4_TwoRunsOnTheShippedValuesAreEqualTickForTick()
    {
        var first = ShippedTrace(TestData.Ai(), health: true, 10800);
        Assert.Equal(first, ShippedTrace(TestData.Ai(), health: true, 10800));
        Assert.Contains(first, line => line.StartsWith("Pocket", StringComparison.Ordinal));
        Assert.Contains(first, line => line.StartsWith("Mid", StringComparison.Ordinal));
        Assert.Contains(first, line => line.StartsWith("Outside", StringComparison.Ordinal));
    }

    [Fact]
    public void Qa_AC_F3_4_TheCorePerTickBudgetStillPassesWithRangeOn()
    {
        var ai = TestData.Ai();
        var (player, cpu) = (Def("ghost"), Def("anvil"));
        var best = double.MaxValue;
        for (var run = 0; run < 3; run++)
        {
            var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), null, new RangeSetup(Range, player.Stats["reach"], cpu.Stats["reach"]));
            var watch = Stopwatch.StartNew();
            for (var t = 0; t < 10800; t++)
            {
                bout.Tick(new FighterInput(MoveAxis: (t / 90 % 3) - 1, JabPressed: t % 40 == 0));
            }

            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }

        _output.WriteLine($"10800 bout ticks with range on: {best:0.00} ms (budget {ai.CoreBudgetMs} ms)");
        Assert.True(best < ai.CoreBudgetMs, $"{best} ms");
    }

    // ------------------------------------------------------------------ Playtest items 2 and 3: how much Outside time a retreating player really gets

    /// <summary>
    /// The playtest script against the shipped CPU: spend stamina with jabs until TIRED, then hold back with nothing else. Measures the ticks spent Outside and
    /// the stamina regained, against the same bout with no rest multiplier. It asserts only that the bonus exists; the printed numbers say how visible it is.
    /// </summary>
    [Fact]
    public void Qa_Playtest_ARetreatingTiredPlayerGetsSomeOutsideRestRegenAgainstTheShippedCpu()
    {
        var bonuses = new List<double>();
        foreach (var seed in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            var ai = TestData.Ai() with { RandomSeed = 100 + seed };

            (double Gained, int Outside, double SecondsToOutside) Run(double restMult)
            {
                var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina with { RestRegenMult = restMult }, 5, 5), null, new RangeSetup(Range, 5, 5));
                for (var t = 0; t < 180 + (seed * 17); t++)
                {
                    bout.Tick(new FighterInput(MoveAxis: bout.Gap > ai.EngageGapM ? 1 : 0));
                }

                var meter = bout.Player.Stamina!;
                for (var t = 0; t < 1200 && meter.Condition == StaminaCondition.Fresh; t++)
                {
                    bout.Tick(new FighterInput(JabPressed: t % 6 == 0, MoveAxis: bout.Gap > ai.EngageGapM ? 1 : 0));
                }

                var start = meter.Current;
                var outside = 0;
                var first = -1;
                for (var t = 0; t < 180; t++)
                {
                    bout.Tick(new FighterInput(MoveAxis: -1));
                    if (bout.Band == RangeBand.Outside)
                    {
                        outside++;
                        first = first < 0 ? t : first;
                    }
                }

                return (meter.Current - start, outside, first < 0 ? -1 : first / (double)Moves.TickRate);
            }

            var with = Run(Stamina.RestRegenMult);
            var without = Run(1.0);
            bonuses.Add(with.Gained - without.Gained);
            _output.WriteLine($"seed {seed}: 3 s of holding back: Outside {with.Outside} of 180 ticks (first at {with.SecondsToOutside:0.00} s), stamina +{with.Gained:0.0} against +{without.Gained:0.0} without the rest bonus");
        }

        Assert.Contains(bonuses, b => b > 0.5);
    }

    /// <summary>
    /// The same measurement with the retreat started while the CPU stands still (winding up or punching): the instruction the client's checklist gives.
    /// The player has walked forward after the CPU first, so there is ring behind him.
    /// </summary>
    [Theory]
    [InlineData(AiState.Tell)]
    [InlineData(AiState.Attack)]
    public void Qa_Playtest_RetreatingWhileTheCpuWindsUpOrPunchesReachesOutside(AiState trigger)
    {
        foreach (var seed in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            var ai = TestData.Ai() with { RandomSeed = 100 + seed };
            var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), null, new RangeSetup(Range, 5, 5));
            var meter = bout.Player.Stamina!;
            for (var t = 0; t < 180; t++)
            {
                bout.Tick(new FighterInput(MoveAxis: bout.Gap > ai.EngageGapM ? 1 : 0));
            }

            for (var t = 0; t < 1200 && meter.Condition == StaminaCondition.Fresh; t++)
            {
                bout.Tick(new FighterInput(JabPressed: t % 6 == 0, MoveAxis: bout.Gap > ai.EngageGapM ? 1 : 0));
            }

            var waited = 0;
            while (bout.Brain.State != trigger && waited < 1200)
            {
                bout.Tick(new FighterInput(MoveAxis: bout.Gap > ai.EngageGapM ? 1 : 0));
                waited++;
            }

            Assert.Equal(trigger, bout.Brain.State);
            var start = meter.Current;
            var outside = 0;
            for (var t = 0; t < 180; t++)
            {
                bout.Tick(new FighterInput(MoveAxis: -1));
                outside += bout.Band == RangeBand.Outside ? 1 : 0;
            }

            _output.WriteLine($"seed {seed}: retreat on {trigger} after {waited / 60.0:0.0} s: Outside {outside} of 180 ticks, stamina {start:0.0} -> {meter.Current:0.0}");
            Assert.True(outside > 0, $"seed {seed}: never Outside");
        }
    }

    // ------------------------------------------------------------------ The smoke-only placement hook

    /// <summary>
    /// Bout.PlacePlayerAtGap (added for the AC-F3-5 smoke) must stay unreachable from gameplay: in the production sources (src/ and game/) it is named
    /// only where it is declared, and only the smoke scene calls it.
    /// </summary>
    [Fact]
    public void Qa_ThePlacementHookIsUsedOnlyByTheSmokeScene()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Boxing.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var users = new[] { "src", "game" }
            .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(root.FullName, dir), "*.cs", SearchOption.AllDirectories))
            .Where(file => Regex.IsMatch(File.ReadAllText(file), @"\b(PlacePlayerAtGap|PlaceAt)\b"))
            .Select(file => Path.GetRelativePath(root.FullName, file).Replace('\\', '/'))
            .Where(path => !path.Contains("/obj/") && !path.Contains("/bin/"))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "game/scenes/smoke/SmokeRange.cs", "src/Core/Bout.cs", "src/Core/PlayerFighter.cs" }, users);
    }
}
