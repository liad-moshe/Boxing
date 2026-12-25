using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Slice F3 (issue #53, docs/specs/range-bands-reach.md): live reach (AC13.1 to AC13.3), the Outside rest regen (AC-F3-1), the defence read (AC-F3-2) and determinism (AC-F3-3, AC-F3-4).</summary>
public class RangeReachTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly RangeTuning T = TestData.Range();
    private static readonly StaminaTuning S = TestData.Stamina();
    private static readonly HitReactionTuning Hit = TestData.HitReaction();
    private static readonly AiTuning Idle = TestData.AiNoDefence() with { AttackChance = 0 };
    private static readonly FighterState[] Kinds =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private readonly ITestOutputHelper _output;

    public RangeReachTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static FighterDef Def(string id) => Roster.Fighters.First(f => f.Id == id);

    private static int Reach(string id) => Def(id).Stats["reach"];

    private static Bout NewBout(double gap, int playerReach, int cpuReach, AiTuning? ai = null, RangeTuning? range = null, StaminaTuning? stamina = null, Func<double, double, double>? probe = null) =>
        new(Moves, ai ?? Idle, -gap / 2, gap / 2, probe, new StaminaSetup(stamina ?? S, 5, 5), null, new RangeSetup(range ?? T, playerReach, cpuReach));

    // ------------------------------------------------------------------ AC13.1

    [Fact]
    public void AC13_1_EffectiveReachIsTheBaseReachTimesTheClampedStatShareForBothBoxers()
    {
        for (var stat = 1; stat <= Roster.StatMax; stat++)
        {
            var bout = NewBout(0.9, stat, Roster.StatMax + 1 - stat);
            foreach (var (fighter, s) in new[] { (bout.Player, stat), (bout.Cpu, Roster.StatMax + 1 - stat) })
            {
                var mult = 1 + Math.Clamp((s - T.NeutralStat) * T.PerStatPointShare, -T.MaxShare, T.MaxShare);
                foreach (var kind in Kinds)
                {
                    Assert.Equal(Moves.Get(kind).ReachM * mult, fighter.EffectiveReachM(kind), 12);
                }
            }
        }

        var flat = NewBout(0.9, 1, 10, range: T with { PerStatPointShare = 0 });
        Assert.All(Kinds, k => Assert.Equal(Moves.Get(k).ReachM, flat.Player.EffectiveReachM(k)));
        Assert.All(Kinds, k => Assert.Equal(Moves.Get(k).ReachM, flat.Cpu.EffectiveReachM(k)));
        Assert.Equal(1 + (2 * T.PerStatPointShare), T.ReachMult(Reach("ghost")), 12);
        Assert.Equal(1.0, T.ReachMult(Reach("anvil")));
        Assert.True(T.ReachMult(Reach("ghost")) > 1.0, "Ghost out-reaches Anvil");
    }

    [Fact]
    public void TheSmokeHookPlacesThePlayerAtAnExactGapThatTheNextTickKeeps()
    {
        var bout = NewBout(3.0, Reach("ghost"), Reach("anvil"));
        bout.CpuInputOverride = _ => default;
        var gap = bout.Player.EffectiveReachM(FighterState.Jab);
        var cpuX = bout.CpuX;
        bout.PlacePlayerAtGap(gap);
        Assert.Equal(cpuX - gap, bout.Player.X, 12);
        bout.Tick(default);
        Assert.Equal(gap, bout.Gap, 12);
        Assert.Equal(cpuX, bout.CpuX, 12);
    }

    // ------------------------------------------------------------------ AC13.2

    /// <summary>One punch thrown by the player or the CPU at a gap; true when it reports Contact on its first Active tick.</summary>
    private static bool Reports(bool playerThrows, int playerReach, int cpuReach, double gap, FighterState kind, bool useRange = true)
    {
        var bout = useRange ? NewBout(gap, playerReach, cpuReach) : new Bout(Moves, Idle, -gap / 2, gap / 2);
        bout.CpuInputOverride = view => !playerThrows && view.Tick == 1 ? Sim.Press(kind, body: true) : default;
        var thrower = playerThrows ? bout.Player : bout.Cpu;
        var contact = false;
        for (var tick = 1; tick <= 30; tick++)
        {
            bout.Tick(playerThrows && tick == 1 ? Sim.Press(kind, body: true) : default);
            contact |= thrower.Contact != ContactKind.None;
        }

        return contact;
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    public void AC13_2_TheLongerArmedBoxerReachesAGapTheOtherCannotWhoeverIsThePlayer(FighterState kind)
    {
        var ghost = Reach("ghost");
        var anvil = Reach("anvil");
        var ghostEffective = Moves.Get(kind).ReachM * T.ReachMult(ghost);
        var gap = (Moves.Get(kind).ReachM + ghostEffective) / 2;
        Assert.True(Reports(true, ghost, anvil, gap, kind));
        Assert.False(Reports(false, ghost, anvil, gap, kind));
        Assert.False(Reports(true, anvil, ghost, gap, kind));
        Assert.True(Reports(false, anvil, ghost, gap, kind));

        // At or below the base reach nothing changed: the same results as a bout with no range rules.
        foreach (var low in new[] { Moves.Get(kind).ReachM, Moves.Get(kind).ReachM - 0.1 })
        {
            foreach (var playerThrows in new[] { true, false })
            {
                Assert.Equal(Reports(playerThrows, 5, 5, low, kind, useRange: false), Reports(playerThrows, ghost, anvil, low, kind));
                Assert.Equal(Reports(playerThrows, 5, 5, low, kind, useRange: false), Reports(playerThrows, anvil, ghost, low, kind));
            }
        }
    }

    [Fact]
    public void AC13_2_AGhostHeadJabIsInReachAndLandsExactlyWhenTheHeadReachCheckSaysYes()
    {
        var ghost = Reach("ghost");
        var gap = (Moves.Get(FighterState.Jab).ReachM + (Moves.Get(FighterState.Jab).ReachM * T.ReachMult(ghost))) / 2;
        foreach (var yes in new[] { true, false })
        {
            var bout = NewBout(gap, ghost, Reach("anvil"));
            var asked = new List<double>();
            bout.Player.HeadReach = (_, g) =>
            {
                asked.Add(g);
                return yes;
            };
            bout.CpuInputOverride = _ => default;
            var contact = false;
            for (var tick = 1; tick <= 30; tick++)
            {
                bout.Tick(tick == 1 ? Sim.Press(FighterState.Jab) : default);
                Assert.True(tick == 1 || bout.Player.State == FighterState.Idle || bout.Player.PunchInReach || tick > 20);
                contact |= bout.Player.Contact != ContactKind.None;
            }

            Assert.Equal(yes, contact);
            Assert.Single(asked);
        }
    }

    // ------------------------------------------------------------------ AC13.3 (E1, E2, E3)

    public static IEnumerable<object[]> Pairs()
    {
        foreach (var cpu in Roster.Fighters)
        {
            foreach (var player in Roster.Fighters)
            {
                foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                {
                    yield return new object[] { cpu.Id, player.Id, stance };
                }
            }
        }
    }

    private static double Limit(FighterDef cpu, FighterDef player, Stance stance, FighterState kind, double reach)
    {
        var (arm, pivot) = PunchContactTests.Rest(cpu, StanceRules.PunchSide(kind, stance));
        var surface = BodySurface.Build(Roster.Body, player.Look, Roster.BaseHeight, Roster.BaseWidth);
        var contact = new PunchContact(Hit.Contact, Hit.Aim, surface, 1, pivot);
        return contact.HeadReachLimit(arm, default, new UpperState(PoseBlend.FullTurnDeg(kind, Moves.Visual, stance), default), Moves.MinSeparationM, reach);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void AC13_3_E1_TheCpuHeadReachTableBuiltWithLiveReachStillCoversTheEngageGap(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = (Def(cpuId), Def(playerId));
        var ai = TestData.Ai();
        var calls = 0;
        var table = HeadReachTable.Build(HeadReachTable.CpuHeadKinds, kind =>
        {
            calls++;
            return Limit(cpu, player, stance, kind, Moves.Get(kind).ReachM * T.ReachMult(cpu.Stats["reach"]));
        });
        Assert.Equal(HeadReachTable.CpuHeadKinds.Count, calls);
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            var effective = Moves.Get(kind).ReachM * T.ReachMult(cpu.Stats["reach"]);
            var before = Limit(cpu, player, stance, kind, Moves.Get(kind).ReachM);
            _output.WriteLine($"{cpuId}->{playerId} {stance} {kind}: head-reach limit {table.LimitOf(kind):0.000} m (before F3 {before:0.000}, effective reach {effective:0.000}, engage gap {ai.EngageGapM:0.00})");
            Assert.InRange(table.LimitOf(kind), Moves.MinSeparationM, effective);
            Assert.True(table.LimitOf(kind) >= before - 1e-9, "live reach never shortens a limit");
        }

        foreach (var plan in ai.Plans.Where(p => p.Punches[0].Target == PunchTarget.Head))
        {
            Assert.True(table.LimitOf(plan.Punches[0].Move) >= ai.EngageGapM, $"plan {plan.Name}");
        }
    }

    [Fact]
    public void AC13_3_E2_TheEngageGapIsInsideEveryRosterBoxersEffectiveReachOfEveryPlansFirstPunch()
    {
        var ai = TestData.Ai();
        foreach (var boxer in Roster.Fighters)
        {
            foreach (var plan in ai.Plans)
            {
                var reach = Moves.Get(plan.Punches[0].Move).ReachM * T.ReachMult(boxer.Stats["reach"]);
                Assert.True(ai.EngageGapM <= reach, $"{boxer.Id} plan {plan.Name}: engage {ai.EngageGapM} reach {reach}");
            }
        }

        T.CheckEngage(ai);
    }

    // ------------------------------------------------------------------ AC-F3-2

    [Fact]
    public void AC_F3_2_TheCpuReadsAGhostJabAtTheFarEdgeOfGhostsReachButNotAnAnvilJabThere()
    {
        var ai = TestData.Ai() with { AttackChance = 0 };
        var jab = Moves.Get(FighterState.Jab).ReachM;
        var press = ai.StartDelayFrames + 5;

        int DrawsAtReadTick(int playerReach, double gap)
        {
            var bout = NewBout(gap, playerReach, 5, ai);
            bout.CpuInputOverride = _ => default;
            var before = 0;
            for (var tick = 1; tick <= press + ai.ReactDelayFrames; tick++)
            {
                if (tick == press + ai.ReactDelayFrames)
                {
                    before = bout.Brain.Random.Draws;
                }

                bout.Tick(tick == press ? Sim.Press(FighterState.Jab) : default);
            }

            Assert.Equal(0, before);
            return bout.Brain.Random.Draws;
        }

        var gap = (jab + (jab * T.ReachMult(Reach("ghost")))) / 2;
        Assert.True(DrawsAtReadTick(Reach("ghost"), gap) >= 1);
        Assert.Equal(0, DrawsAtReadTick(Reach("anvil"), gap));
        Assert.Equal(0, DrawsAtReadTick(Reach("ghost"), (jab * T.ReachMult(Reach("ghost"))) + 0.01));
    }

    // ------------------------------------------------------------------ AC-F3-1

    private static double OneTickRegen(StaminaTuning tuning, double gap, FighterInput input, bool cpu = false, FighterInput? cpuInput = null, int ticksFirst = 0)
    {
        var bout = NewBout(0.9, 5, 5, stamina: tuning, probe: (_, _) => gap);
        bout.CpuInputOverride = _ => cpuInput ?? default;
        var fighter = cpu ? bout.Cpu : bout.Player;
        var meter = fighter.Stamina!;
        for (var i = 0; i < ticksFirst; i++)
        {
            bout.Tick(default);
        }

        meter.Set(0.5 * meter.Max);
        var start = meter.Current;
        bout.Tick(input);
        return meter.Current - start;
    }

    [Fact]
    public void AC_F3_1_OutsideAndNotPunchingRegensRestRegenMultTimesFasterAndGuardMultipliesToo()
    {
        var perTick = S.RegenPerSecond / Moves.TickRate;
        var outside = T.MidMaxM + 0.5;
        Assert.Equal(perTick * S.RestRegenMult, OneTickRegen(S, outside, default), 9);
        Assert.Equal(perTick * S.RestRegenMult, OneTickRegen(S, outside, default, cpu: true), 9);
        Assert.Equal(perTick * S.RestRegenMult, OneTickRegen(S, outside, new FighterInput(MoveAxis: -1)), 9);
        Assert.Equal(perTick * S.RestRegenMult * S.GuardRegenMult, OneTickRegen(S, outside, new FighterInput(GuardHeld: true)), 9);
        foreach (var gap in new[] { T.MidMaxM - 0.1, T.PocketMaxM - 0.1 })
        {
            Assert.Equal(perTick, OneTickRegen(S, gap, default), 9);
        }

        Assert.Equal(perTick, OneTickRegen(S, outside, default) / S.RestRegenMult, 9);
        Assert.True(S.RestRegenMult > 1.0);
    }

    [Fact]
    public void AC_F3_1_NoRestMultiplierInAnyPhaseOfAPunchNoRegenInsideTheDelayAndTheMultiplierStopsWithTheBand()
    {
        var perTick = S.RegenPerSecond / Moves.TickRate;
        var outside = T.MidMaxM + 0.5;
        var noDelay = S with { RegenDelayFrames = 0 };
        foreach (var kind in Kinds)
        {
            var bout = NewBout(0.9, 5, 5, stamina: noDelay, probe: (_, _) => outside);
            bout.CpuInputOverride = _ => default;
            var meter = bout.Player.Stamina!;
            meter.Set(0.5 * meter.Max);
            bout.Tick(Sim.Press(kind));
            var guard = 0;
            while (MoveSet.IsPunch(bout.Player.State) && guard++ < 60)
            {
                var before = meter.Current;
                bout.Tick(default);
                if (MoveSet.IsPunch(bout.Player.State))
                {
                    Assert.Equal(perTick, meter.Current - before, 9);
                }
            }
        }

        // Inside the regen delay after a cost: nothing, whatever the band.
        var delayed = NewBout(0.9, 5, 5, probe: (_, _) => outside);
        delayed.CpuInputOverride = _ => default;
        delayed.Tick(Sim.Press(FighterState.SlipLeft));
        var afterCost = delayed.Player.Stamina!.Current;
        delayed.Tick(default);
        Assert.Equal(afterCost, delayed.Player.Stamina.Current);

        // The band of the tick decides: the tick the gap comes back to Mid has no multiplier.
        var gap = outside;
        var changing = NewBout(0.9, 5, 5, probe: (_, _) => gap);
        changing.CpuInputOverride = _ => default;
        changing.Player.Stamina!.Set(0.5 * changing.Player.Stamina.Max);
        changing.Tick(default);
        gap = T.MidMaxM - 0.01;
        var start = changing.Player.Stamina.Current;
        changing.Tick(default);
        Assert.Equal(RangeBand.Mid, changing.Band);
        Assert.Equal(perTick, changing.Player.Stamina.Current - start, 9);
    }

    // ------------------------------------------------------------------ AC-F3-3, AC-F3-4

    /// <summary>A scripted 3-minute bout (fixed seed) as one line per tick; a null <paramref name="range"/> runs the bout with no F3 rules at all (the pre-F3 path). The rest multiplier is set to 1.</summary>
    private static List<string> Trace(string playerId, string cpuId, RangeTuning? range, int ticks)
    {
        var (player, cpu) = (Def(playerId), Def(cpuId));
        var health = new HealthSetup(TestData.Health(), player.Stats["power"], player.Stats["chin"], cpu.Stats["power"], cpu.Stats["chin"]);
        RangeSetup? setup = range is null ? null : new RangeSetup(range, player.Stats["reach"], cpu.Stats["reach"]);
        var bout = new Bout(Moves, TestData.Ai(), Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(S with { RestRegenMult = 1.0 }, player.Stats["stamina"], cpu.Stats["stamina"]), health, setup);
        var rng = new Random(53);
        var trace = new List<string>();
        for (var t = 0; t < ticks && bout.Result is null; t++)
        {
            var roll = rng.Next(40);
            bout.Tick(new FighterInput(
                MoveAxis: rng.Next(6) switch { 0 => -1, 1 or 2 => 1, _ => 0 },
                GuardHeld: rng.Next(10) == 0,
                JabPressed: roll == 0,
                CrossPressed: roll == 1,
                BodyHeld: rng.Next(3) == 0,
                LeadHookPressed: roll == 2,
                SlipLeftPressed: roll == 3));
            trace.Add($"{bout.Player.X:R} {bout.CpuX:R} {bout.Player.State} {bout.Player.Phase} {bout.Cpu.State} {bout.Cpu.Phase} {bout.PlayerStrike?.Outcome} {bout.CpuStrike?.Outcome} "
                + $"{bout.Player.Stamina!.Current:R} {bout.Cpu.Stamina!.Current:R} {bout.Player.Stamina.Condition} {bout.Cpu.Stamina.Condition} {bout.PlayerHealth!.Current:R} {bout.CpuHealth!.Current:R} "
                + $"{bout.PlayerPunchPoints} {bout.CpuPunchPoints} {bout.Result?.Method} {bout.Brain.Random.Draws}|{bout.Band}");
        }

        return trace;
    }

    private static List<string> WithoutBand(List<string> trace) => trace.Select(line => line[..line.IndexOf('|')]).ToList();

    [Theory]
    [InlineData("anvil", "anvil")]
    [InlineData("anvil", "ghost")]
    [InlineData("ghost", "anvil")]
    [InlineData("ghost", "ghost")]
    public void AC_F3_3_WithNoReachShareAndNoRestMultiplierTheBoutIsTheSameTickForTickAsBeforeF3(string playerId, string cpuId)
    {
        var before = WithoutBand(Trace(playerId, cpuId, null, 10800));
        var after = WithoutBand(Trace(playerId, cpuId, T with { PerStatPointShare = 0 }, 10800));
        Assert.Equal(before, after);

        _output.WriteLine($"{playerId} vs {cpuId}: {before.Count} ticks identical");
    }

    [Fact]
    public void AC_F3_3_AnvilAgainstAnvilOnTheShippedDataIsAlsoUnchangedAndTwoRunsAreEqual()
    {
        var shipped = Trace("anvil", "anvil", T, 10800);
        Assert.Equal(WithoutBand(Trace("anvil", "anvil", null, 10800)), WithoutBand(shipped));
        Assert.Equal(shipped, Trace("anvil", "anvil", T, 10800));
        Assert.Equal(Trace("ghost", "anvil", T, 10800), Trace("ghost", "anvil", T, 10800));
    }
}
