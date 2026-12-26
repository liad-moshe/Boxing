using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Boxing.Core.Tests.OvercommitKit;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 AC-F4-1 (issue #55, docs/specs/overcommit-counters.md R6): the CPU's minimal whiff punish.</summary>
public class AiPunishTests
{
    private static readonly OvercommitTuning Always = Overcommit with { AiPunishChance = 1 };
    private static readonly int Delay = Overcommit.AiPunishDelayFrames;
    private const double Reach = 1.25;

    /// <summary>A bout with the brain driving the CPU, standing at its engage gap; the player's head punches fall short (a short head miss).</summary>
    private static Bout NewBout(OvercommitTuning rules)
    {
        var half = Still.EngageGapM / 2;
        var bout = new Bout(
            Moves, Still, -half, half, null, new StaminaSetup(StaminaData, 5, 5), new HealthSetup(HealthData, 5, 5, 5, 5), null, rules);
        bout.Player.HeadReach = (_, _) => false;
        return bout;
    }

    private const int Press = 100; // past the start delay: the brain holds its Stalk

    private sealed record Seen(int Tick, long Draws, FighterState Cpu, AiState Brain, FighterInput Input, Strike? CpuStrike);

    private static List<Seen> Watch(Bout bout, Func<int, FighterInput> script, int ticks, double? gapAtPress = null)
    {
        var seen = new List<Seen>();
        for (var tick = 1; tick <= ticks; tick++)
        {
            if (tick == Press && gapAtPress is { } gap)
            {
                bout.PlacePlayerAtGap(gap);
            }

            bout.Tick(script(tick));
            seen.Add(new Seen(tick, bout.Brain.Random.Draws, bout.Cpu.State, bout.Brain.State, bout.CpuInput, bout.CpuStrike));
        }

        return seen;
    }

    private static int FirstRecoveryOf(FighterState kind) => Press + Moves.Get(kind).StartupFrames + Moves.Get(kind).ActiveFrames;

    public static IEnumerable<object[]> Kinds() => PowerPunches.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AC_F4_1_TheCpuPunishesOnWPlusTheDelayWithOneDrawAndAFreshPunchIsACounter(FighterState kind)
    {
        var w = FirstRecoveryOf(kind);
        var seen = Watch(NewBout(Always), t => t == Press ? Sim.Press(kind) : default, w + 30);
        var at = seen[w + Delay - 1];
        Assert.Equal(Still.CounterPunch, at.Cpu);
        Assert.Equal(AiState.Recover, at.Brain);
        Assert.True(at.Input.CrossPressed && !at.Input.BodyHeld);
        Assert.Equal(1, at.Draws - seen[w + Delay - 2].Draws);
        Assert.All(seen.Take(w + Delay - 1), s => Assert.NotEqual(Still.CounterPunch, s.Cpu));

        var strike = Assert.Single(seen, s => s.CpuStrike is not null);
        Assert.Equal(w + Delay + Moves.Get(Still.CounterPunch).StartupFrames, strike.Tick);
        Assert.Equal(HitOutcome.Landed, strike.CpuStrike!.Value.Outcome);
        Assert.True(strike.CpuStrike.Value.Counter);
    }

    [Theory]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearUppercut)]
    public void AC_F4_1_AMissFromOutOfReachIsPunishedFromTheCpusOwnReach(FighterState kind)
    {
        var w = FirstRecoveryOf(kind);
        var seen = Watch(NewBout(Always), t => t == Press ? Sim.Press(kind) : default, w + 30, gapAtPress: 1.1);
        Assert.Equal(Still.CounterPunch, seen[w + Delay - 1].Cpu);
        Assert.True(seen.Single(s => s.CpuStrike is not null).CpuStrike!.Value.Counter);
    }

    [Fact]
    public void AC_F4_1_AWhiffedJabAndAChanceOfZeroDrawNothingAndThrowNothing()
    {
        Func<int, FighterInput> jab = t => t == Press ? Sim.Press(FighterState.Jab) : default;
        var withChance = Watch(NewBout(Always), jab, Press + 60);
        var without = Watch(NewBout(Overcommit with { AiPunishChance = 0 }), jab, Press + 60);
        Assert.Equal(without, withChance);
        Assert.All(withChance, s => Assert.Equal(FighterState.Idle, s.Cpu));

        var zero = Watch(NewBout(Overcommit with { AiPunishChance = 0 }), t => t == Press ? Sim.Press(FighterState.RearHook) : default, Press + 60);
        Assert.Equal(without.Select(s => s.Draws), zero.Select(s => s.Draws));
        Assert.All(zero, s => Assert.Equal(FighterState.Idle, s.Cpu));
    }

    [Fact]
    public void AC_F4_1_AWhiffThatEndedBeforeTheCheckIsNotPunished()
    {
        var w = FirstRecoveryOf(FighterState.RearHook);
        Func<int, FighterInput> script = t => t == Press ? Sim.Press(FighterState.RearHook) : t == w + Delay - 1 ? Sim.Press(FighterState.SlipLeft) : default;
        var seen = Watch(NewBout(Always), script, w + 30);
        var without = Watch(NewBout(Overcommit with { AiPunishChance = 0 }), script, w + 30);
        Assert.Equal(without.Select(s => s.Draws), seen.Select(s => s.Draws));
        Assert.All(seen, s => Assert.Equal(FighterState.Idle, s.Cpu));
    }

    // ---- R6 clarification: the CPU's fighter must be able to start the punch on the check tick.

    private const int CpuPress = 100;

    /// <summary>
    /// The CPU's fighter throws <paramref name="cpuPunch"/> (scripted) on tick 100, then the brain drives it again. A player lead hook misses, timed so that the
    /// punish check falls on tick <paramref name="resetTick"/> of the CPU's own C7 reset (tick 1 is the first tick after its punch; past unnamedResetFrames it is over).
    /// </summary>
    private static (List<Seen> Seen, int Check) WatchAfterCpuPunch(OvercommitTuning rules, FighterState cpuPunch, int resetTick)
    {
        var bout = NewBout(rules);
        var check = CpuPress + Moves.Get(cpuPunch).TotalFrames - 1 + resetTick;
        var press = check - Delay - Moves.Get(FighterState.LeadHook).StartupFrames - Moves.Get(FighterState.LeadHook).ActiveFrames;
        var seen = new List<Seen>();
        for (var tick = 1; tick <= check + 30; tick++)
        {
            bout.CpuInputOverride = tick == CpuPress ? _ => Sim.Press(cpuPunch) : null;
            bout.Tick(tick == press ? Sim.Press(FighterState.LeadHook) : default);
            seen.Add(new Seen(tick, bout.Brain.Random.Draws, bout.Cpu.State, bout.Brain.State, bout.CpuInput, bout.CpuStrike));
        }

        return (seen, check);
    }

    public static IEnumerable<object[]> ResetTicks() => Enumerable.Range(2, Moves.UnnamedResetFrames - 1).Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(ResetTicks))]
    public void AC_F4_1_ACpuThatCannotStartThePunchInItsOwnResetNeitherDrawsNorPressesNorChecksAgain(int resetTick)
    {
        var (seen, check) = WatchAfterCpuPunch(Always, FighterState.Cross, resetTick);
        var (without, _) = WatchAfterCpuPunch(Overcommit with { AiPunishChance = 0 }, FighterState.Cross, resetTick);
        Assert.Equal(FighterState.Idle, seen[check - 2].Cpu);
        Assert.Equal(without.Select(s => (s.Draws, s.Input, s.Cpu, s.Brain)), seen.Select(s => (s.Draws, s.Input, s.Cpu, s.Brain)));
        Assert.All(seen.Skip(check - 1), s => Assert.Equal(FighterState.Idle, s.Cpu));
    }

    [Theory]
    [InlineData(FighterState.Cross, 1)] // the first tick after the reset
    [InlineData(FighterState.Jab, -8)] // inside the reset after a jab, where the cross is a named follow-up
    public void AC_F4_1_ACpuThatCanStartThePunchStartsItOnTheCheckTick(FighterState cpuPunch, int fromResetEnd)
    {
        var (seen, check) = WatchAfterCpuPunch(Always, cpuPunch, Moves.UnnamedResetFrames + fromResetEnd);
        Assert.Equal(Still.CounterPunch, seen[check - 1].Cpu);
        Assert.Equal(AiState.Recover, seen[check - 1].Brain);
        Assert.Equal(1, seen[check - 1].Draws - seen[check - 2].Draws);
    }

    // ---- The brain alone: the other conditions, one broken at a time.

    private static readonly AiTuning Punisher = Still with { PunishChance = 1, PunishDelayFrames = 3, PunishReachM = Reach };

    private sealed class Views
    {
        public Views(AiTuning tuning) => Brain = new AiBrain(tuning);

        public AiBrain Brain { get; }

        public int Tick { get; private set; }

        public double Gap { get; set; } = 0.8;

        public FighterState Cpu { get; set; } = FighterState.Idle;

        public FighterInput Step(bool whiffing, FighterState player = FighterState.Idle, MovePhase phase = MovePhase.None, int frame = 0, bool landed = false)
        {
            Tick++;
            var target = MoveSet.IsPunch(player) ? PunchTarget.Head : (PunchTarget?)null;
            return Brain.Decide(new AiView(Gap, Cpu, MovePhase.None, 0, player, phase, frame, target, Tick, landed, whiffing));
        }

        public void Idle(int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                Step(false);
            }
        }

        /// <summary>A whiff seen from now on: true when the brain pressed the punish on W + 3 (and only then), with the draws it took on that tick.</summary>
        public (bool Pressed, long Draws) Whiff()
        {
            Assert.False(Step(true).CrossPressed);
            Assert.False(Step(true).CrossPressed);
            Assert.False(Step(true).CrossPressed);
            var before = Brain.Random.Draws;
            var input = Step(true);
            return (input.CrossPressed, Brain.Random.Draws - before);
        }
    }

    private static Views Ready(AiTuning? tuning = null)
    {
        var views = new Views(tuning ?? Punisher);
        views.Idle(tuning?.StartDelayFrames + 1 ?? Punisher.StartDelayFrames + 1);
        return views;
    }

    [Theory]
    [InlineData(FighterState.Idle)]
    [InlineData(FighterState.GuardRaising)]
    [InlineData(FighterState.Guarding)]
    public void AC_F4_1_AFreeCpuInReachPunishes(FighterState cpu)
    {
        var views = Ready();
        views.Cpu = cpu;
        Assert.Equal((true, 1L), views.Whiff());
        Assert.Equal(AiState.Recover, views.Brain.State);

        var atReach = Ready();
        atReach.Gap = Reach;
        Assert.True(atReach.Whiff().Pressed);
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.SlipLeft)]
    public void AC_F4_1_ABusyFighterDoesNotPunish(FighterState cpu)
    {
        var views = Ready();
        views.Cpu = cpu;
        Assert.Equal((false, 0L), views.Whiff());
    }

    [Fact]
    public void AC_F4_1_OutOfTheCpusReachThereIsNoPunishAndNoDraw()
    {
        var views = Ready();
        views.Gap = Reach + 0.01;
        Assert.Equal((false, 0L), views.Whiff());
    }

    [Fact]
    public void AC_F4_1_WaitingTellingAttackingAndDefendingBrainsDoNotPunish()
    {
        var waiting = new Views(Punisher);
        waiting.Idle(1);
        Assert.Equal((false, 0L), waiting.Whiff());
        Assert.Equal(AiState.Wait, waiting.Brain.State);

        var attacker = Punisher with { AttackChance = 1 };
        var telling = Ready(attacker);
        for (var i = 0; i < 100 && telling.Brain.State != AiState.Tell; i++)
        {
            telling.Idle(1);
        }


        Assert.Equal(AiState.Tell, telling.Brain.State);
        Assert.False(telling.Whiff().Pressed);

        var attacking = Ready(attacker);
        for (var i = 0; i < 200 && attacking.Brain.State != AiState.Attack; i++)
        {
            attacking.Idle(1);
        }

        attacking.Cpu = FighterState.Guarding; // not Idle: the brain stays in Attack
        Assert.False(attacking.Whiff().Pressed);
        Assert.Equal(AiState.Attack, attacking.Brain.State);

        var guarding = Ready(Punisher with { GuardChance = 1, ReactDelayFrames = 0, GuardHoldFrames = 30 });
        guarding.Step(false, FighterState.Jab, MovePhase.Startup, 1);
        Assert.Equal(AiState.Defend, guarding.Brain.State);
        Assert.False(guarding.Whiff().Pressed);
    }

    [Fact]
    public void AC_F4_1_ADefenceStartedOnTheCheckTickGoesFirst()
    {
        var views = Ready(Punisher with { GuardChance = 1, ReactDelayFrames = 3 });
        var input = views.Step(true, FighterState.Jab, MovePhase.Startup, 1);
        for (var frame = 2; frame <= 4; frame++)
        {
            input = views.Step(true, FighterState.Jab, MovePhase.Startup, frame);
        }

        Assert.True(input.GuardHeld);
        Assert.False(input.CrossPressed);
        Assert.Equal(AiState.Defend, views.Brain.State);
    }

    [Fact]
    public void AC_F4_1_ARecoveringBrainPunishesAndAWhiffIsCheckedOnce()
    {
        var views = Ready();
        views.Step(false, landed: true);
        Assert.Equal(AiState.Recover, views.Brain.State);
        Assert.Equal((true, 1L), views.Whiff());
        for (var i = 0; i < 20; i++)
        {
            Assert.False(views.Step(true).CrossPressed);
        }
    }

    [Fact]
    public void AC_F4_1_WithTheShippedChanceAboutThatShareOfEligibleWhiffsIsPunished()
    {
        var views = Ready(Punisher with { PunishChance = Overcommit.AiPunishChance });
        var punished = 0;
        for (var i = 0; i < 1000; i++)
        {
            views.Idle(30); // past the back-off of the punish before
            Assert.Contains(views.Brain.State, new[] { AiState.Stalk, AiState.Approach, AiState.Recover });
            var (pressed, draws) = views.Whiff();
            Assert.Equal(1, draws);
            punished += pressed ? 1 : 0;
        }

        Assert.InRange(punished / 1000.0, Overcommit.AiPunishChance - 0.05, Overcommit.AiPunishChance + 0.05);
    }
}
