using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F2 (issue #51): damage, wear in the bout, punch points, KO, the clock and the decision, the frozen bout (AC28, AC34, AC41, AC-F2-1 to AC-F2-4).</summary>
public class HealthBoutTests
{
    private const int PressTick = 2;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly StaminaTuning Stamina = TestData.Stamina();
    private static readonly HealthRules Rules = TestData.Health();
    private static readonly AiTuning Idle = TestData.AiNoDefence() with { AttackChance = 0 };

    private static readonly (ContactKind Kind, FighterState Move)[] Kinds =
    {
        (ContactKind.Jab, FighterState.Jab), (ContactKind.Cross, FighterState.Cross), (ContactKind.LeadHook, FighterState.LeadHook),
        (ContactKind.RearHook, FighterState.RearHook), (ContactKind.LeadUppercut, FighterState.LeadUppercut), (ContactKind.RearUppercut, FighterState.RearUppercut),
    };

    private static Bout NewBout(double gap = 0.8, HealthRules? rules = null, int playerPower = 5, int playerChin = 5, int cpuPower = 5, int cpuChin = 5, AiTuning? ai = null, StaminaTuning? stamina = null) =>
        new(Moves, ai ?? Idle, -gap / 2, gap / 2, null, new StaminaSetup(stamina ?? Stamina, 5, 5), new HealthSetup(rules ?? Rules, playerPower, playerChin, cpuPower, cpuChin));

    private static HealthRules WithRound(double seconds) => Rules with { BoutEnd = new BoutEndTuning(seconds) };

    private static double Mapped(ContactKind kind) => kind switch
    {
        ContactKind.Jab => Rules.Health.JabDamage,
        ContactKind.Cross => Rules.Health.CrossDamage,
        ContactKind.LeadHook or ContactKind.RearHook => Rules.Health.HookDamage,
        _ => Rules.Health.UppercutDamage,
    };

    private static double Condition(StaminaCondition condition) => condition switch
    {
        StaminaCondition.Tired => Stamina.TiredDamageMult,
        StaminaCondition.Exhausted => Stamina.ExhaustedDamageMult,
        _ => 1.0,
    };

    private static void SetCondition(Bout bout, StaminaCondition condition)
    {
        var share = condition switch
        {
            StaminaCondition.Tired => (Stamina.TiredShare + Stamina.ExhaustedShare) / 2,
            StaminaCondition.Exhausted => Stamina.ExhaustedShare / 2,
            _ => 1.0,
        };
        bout.Player.Stamina!.Set(share * bout.Player.Stamina.Max);
        Assert.Equal(condition, bout.Player.Stamina.Condition);
    }

    private static Func<AiView, FighterInput> CpuThrows(FighterState move, int tick = PressTick) => view => view.Tick == tick ? Sim.Press(move) : default;

    /// <summary>Runs until the player's punch reaches (any outcome); returns the contact tick, the health the CPU lost on each tick and the CPU's health trace.</summary>
    private static (int Tick, double[] Loss) RunPlayerThrow(Bout bout, FighterState move, bool body, int ticks = 60)
    {
        var loss = new double[ticks];
        var contact = 0;
        for (var t = 1; t <= ticks; t++)
        {
            var before = bout.CpuHealth!.Current;
            bout.Tick(t == PressTick ? Sim.Press(move, body) : default);
            loss[t - 1] = before - bout.CpuHealth.Current;
            if (bout.PlayerStrike is not null)
            {
                contact = t;
            }
        }

        return (contact, loss);
    }

    public static TheoryData<int, int> StatPairs()
    {
        var max = Roster.StatMax;
        return new TheoryData<int, int> { { 1, 1 }, { Rules.Health.NeutralStat, Rules.Health.NeutralStat }, { max, max }, { max, 1 }, { 1, max } };
    }

    [Theory]
    [MemberData(nameof(StatPairs))]
    public void AC28_1_ALandedHeadPunchTakesTheFormulaOnTheContactTickOnlyForEveryKindAndCondition(int power, int chin)
    {
        foreach (var (kind, move) in Kinds)
        {
            foreach (var condition in new[] { StaminaCondition.Fresh, StaminaCondition.Tired, StaminaCondition.Exhausted })
            {
                var bout = NewBout(playerPower: power, cpuChin: chin);
                SetCondition(bout, condition);
                var (tick, loss) = RunPlayerThrow(bout, move, body: false);
                Assert.True(tick > 0, $"{kind} never reached");
                var expected = Mapped(kind) * (1 + ((power - Rules.Health.NeutralStat) * Rules.Health.PowerPerPoint)) * (1 - ((chin - Rules.Health.NeutralStat) * Rules.Health.ChinPerPoint)) * Condition(condition);
                Assert.Equal(expected, loss[tick - 1], 9);
                Assert.Equal(1, loss.Count(l => l != 0));
                Assert.Equal(PunchTarget.Head, bout.PlayerStrike?.Target ?? PunchTarget.Head);
            }
        }
    }

    [Fact]
    public void AC28_2_ABodyPunchTakesTheBodyShareOfTheHeadDamage()
    {
        foreach (var (kind, move) in Kinds)
        {
            var head = NewBout();
            var (headTick, headLoss) = RunPlayerThrow(head, move, body: false);
            var body = NewBout();
            var (bodyTick, bodyLoss) = RunPlayerThrow(body, move, body: true);
            Assert.Equal(headTick, bodyTick);
            Assert.Equal(headLoss[headTick - 1] * Rules.Health.BodyHealthShare, bodyLoss[bodyTick - 1], 9);
            Assert.Equal(Mapped(kind) * Rules.Health.BodyHealthShare, bodyLoss[bodyTick - 1], 9);
        }
    }

    [Fact]
    public void AC28_2_BlockedSlippedAndMissedPunchesChangeNobodysHealth()
    {
        // Blocked: the CPU holds its guard against a head jab.
        var blocked = NewBout();
        blocked.CpuInputOverride = _ => new FighterInput(GuardHeld: true);
        var outcomes = new List<HitOutcome>();
        for (var t = 1; t <= 60; t++)
        {
            blocked.Tick(t == PressTick ? Sim.Press(FighterState.Jab) : default);
            if (blocked.PlayerStrike is { } hit)
            {
                outcomes.Add(hit.Outcome);
            }

            Assert.Equal(Rules.Health.Max, blocked.CpuHealth!.Current);
        }

        Assert.Equal(new[] { HitOutcome.Blocked }, outcomes);
        Assert.Equal(Rules.Health.Max, blocked.PlayerHealth!.Current);

        // Slipped: the CPU's slip press covers the jab's contact tick.
        var slipped = NewBout();
        slipped.CpuInputOverride = view => view.Tick == PressTick ? Sim.Press(FighterState.SlipLeft) : default;
        var strikes = new List<HitOutcome>();
        var total = 0.0;
        for (var t = 1; t <= 60; t++)
        {
            slipped.Tick(t == PressTick ? Sim.Press(FighterState.Jab) : default);
            if (slipped.PlayerStrike is { } strike)
            {
                strikes.Add(strike.Outcome);
            }

            total += Rules.Health.Max - slipped.CpuHealth!.Current;
        }

        Assert.Equal(new[] { HitOutcome.Slipped }, strikes);
        Assert.Equal(0, total);

        // Out of reach: no contact at all.
        var far = NewBout(gap: 3.0);
        var (farTick, farLoss) = RunPlayerThrow(far, FighterState.Cross, body: false);
        Assert.Equal(0, farTick);
        Assert.All(farLoss, l => Assert.Equal(0, l));
    }

    [Fact]
    public void AC28_2_WithStaminaOffTheConditionMultiplierIsOne()
    {
        var off = Stamina with { Enabled = false };
        var bout = new Bout(Moves, Idle, -0.4, 0.4, null, new StaminaSetup(off, 5, 5), new HealthSetup(Rules, 5, 5, 5, 5));
        Assert.Null(bout.Player.Stamina);
        var (tick, loss) = RunPlayerThrow(bout, FighterState.Cross, body: false);
        Assert.Equal(Mapped(ContactKind.Cross), loss[tick - 1], 9);
    }

    [Fact]
    public void AC28_3_EveryLossWearsTheMaxByTheShareAndNothingRaisesHealth()
    {
        var bout = NewBout();
        var lost = 0.0;
        var last = bout.CpuHealth!.Current;
        for (var t = 1; t <= 900; t++)
        {
            bout.Tick(t % 40 == 2 ? Sim.Press(FighterState.Cross) : default);
            var health = bout.CpuHealth;
            Assert.True(health.Current <= last + 1e-12, "health rose");
            lost += last - health.Current;
            last = health.Current;
            Assert.Equal(Math.Max(Rules.Health.WearFloor, Rules.Health.Max - (Rules.Health.WearShare * lost)), health.Max, 9);
            Assert.InRange(health.Current, 0, health.Max);
            if (bout.Result is not null)
            {
                break;
            }
        }

        Assert.True(lost > 0);
        var noWear = NewBout(rules: Rules with { Health = Rules.Health with { WearShare = 0 } });
        for (var t = 1; t <= 200; t++)
        {
            noWear.Tick(t % 40 == 2 ? Sim.Press(FighterState.Cross) : default);
            Assert.Equal(Rules.Health.Max, noWear.CpuHealth!.Max);
        }
    }

    private static List<object> Trace(Bout bout, int ticks, Func<int, FighterInput> player, Func<AiView, FighterInput> cpu)
    {
        bout.CpuInputOverride = cpu;
        var trace = new List<object>();
        for (var t = 1; t <= ticks && bout.Result is null; t++)
        {
            bout.Tick(player(t));
            trace.Add((bout.Player.State, bout.Player.Phase, bout.Player.PhaseFrame, bout.Player.X, bout.Cpu.State, bout.Cpu.Phase, bout.Cpu.PhaseFrame, bout.CpuX,
                bout.Player.Stamina!.Current, bout.Cpu.Stamina!.Current, bout.Player.Stamina.Condition, bout.Cpu.Stamina.Condition, bout.PlayerStrike, bout.CpuStrike, bout.Brain.State));
        }

        return trace;
    }

    [Fact]
    public void AC28_4_BeingHitChangesNoStateTimingOrStaminaComparedWithHealthOff()
    {
        FighterInput Player(int t) => t % 25 == 3 ? Sim.Press(FighterState.Jab) : t % 70 == 9 ? Sim.Press(FighterState.Cross) : new FighterInput(MoveAxis: t % 90 < 15 ? 1 : 0);
        Func<AiView, FighterInput> cpu = view => view.Tick % 30 == 5 ? Sim.Press(FighterState.Jab) : view.Tick % 77 == 11 ? Sim.Press(FighterState.LeadHook) : default;
        var ai = Idle;
        var off = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), new HealthSetup(Rules with { Health = Rules.Health with { Enabled = false } }, 5, 5, 5, 5));
        var on = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), new HealthSetup(Rules, 5, 5, 5, 5));
        var withoutHealth = Trace(off, 1500, Player, cpu);
        var withHealth = Trace(on, 1500, Player, cpu);
        Assert.Null(off.PlayerHealth);
        Assert.True(withHealth.Count > 300);
        Assert.Equal(withoutHealth.Take(withHealth.Count), withHealth);
    }

    [Fact]
    public void AC34_TwoBoxersWithTheSameStatsAndMirroredScriptsHaveEqualHealthTracesTickForTick()
    {
        var anvil = Roster.FindOrFirst("anvil");
        var bout = NewBout(playerPower: anvil.Stats["power"], playerChin: anvil.Stats["chin"], cpuPower: anvil.Stats["power"], cpuChin: anvil.Stats["chin"]);
        FighterInput Script(int t) => t % 40 == 3 ? Sim.Press(FighterState.Jab) : t % 130 == 50 ? Sim.Press(FighterState.Cross) : t % 170 == 90 ? Sim.Press(FighterState.LeadHook, body: true) : default;
        bout.CpuInputOverride = view => Script(view.Tick);
        var landed = 0;
        for (var t = 1; t <= 600 && bout.Result is null; t++)
        {
            bout.Tick(Script(t));
            landed += bout.PlayerStrike is { Outcome: HitOutcome.Landed } ? 1 : 0;
            Assert.Equal(bout.PlayerHealth!.Current, bout.CpuHealth!.Current, 12);
            Assert.Equal(bout.PlayerHealth.Max, bout.CpuHealth.Max, 12);
        }

        Assert.True(landed > 5);
    }

    [Fact]
    public void AC34_AnvilsFreshHeadCrossOnGhostTakesMoreThanGhostsOnAnvilByTheRatioOfTheFactorProducts()
    {
        var anvil = Roster.FindOrFirst("anvil").Stats;
        var ghost = Roster.FindOrFirst("ghost").Stats;
        var h = Rules.Health;
        var anvilHits = NewBout(playerPower: anvil["power"], cpuChin: ghost["chin"]);
        var (anvilTick, anvilLoss) = RunPlayerThrow(anvilHits, FighterState.Cross, body: false);
        var ghostHits = NewBout(playerPower: ghost["power"], cpuChin: anvil["chin"]);
        var (ghostTick, ghostLoss) = RunPlayerThrow(ghostHits, FighterState.Cross, body: false);
        var ratio = anvilLoss[anvilTick - 1] / ghostLoss[ghostTick - 1];
        Assert.True(ratio > 1);
        Assert.Equal(h.PowerFactor(anvil["power"]) * h.ChinFactor(ghost["chin"]) / (h.PowerFactor(ghost["power"]) * h.ChinFactor(anvil["chin"])), ratio, 9);
    }

    [Fact]
    public void AC41_1_PunchPointsAreTheWeightsOfLandedPunchesOnly()
    {
        var s = Rules.Scoring;
        foreach (var (kind, move) in Kinds)
        {
            foreach (var body in new[] { false, true })
            {
                var expected = body ? s.BodyWeight : kind == ContactKind.Jab ? s.JabWeight : s.PowerWeight;
                foreach (var (power, chin) in new[] { (1, 1), (Roster.StatMax, Roster.StatMax) })
                {
                    var bout = NewBout(playerPower: power, cpuChin: chin);
                    SetCondition(bout, StaminaCondition.Exhausted);
                    RunPlayerThrow(bout, move, body);
                    Assert.Equal(expected, bout.PlayerPunchPoints);
                    Assert.Equal(0, bout.CpuPunchPoints);
                }
            }
        }

        var blocked = NewBout();
        blocked.CpuInputOverride = _ => new FighterInput(GuardHeld: true);
        RunPlayerThrow(blocked, FighterState.Cross, body: false);
        Assert.Equal(0, blocked.PlayerPunchPoints);

        var cpu = NewBout();
        cpu.CpuInputOverride = CpuThrows(FighterState.Cross);
        for (var t = 1; t <= 60; t++)
        {
            cpu.Tick(default);
        }

        Assert.Equal(s.PowerWeight, cpu.CpuPunchPoints);
        Assert.Equal(0, cpu.PlayerPunchPoints);

        var jabs = NewBout();
        var landed = 0;
        for (var t = 1; t <= 300; t++)
        {
            jabs.Tick(t % 30 == 2 ? Sim.Press(FighterState.Jab) : default);
            landed += jabs.PlayerStrike is { Outcome: HitOutcome.Landed } ? 1 : 0;
        }

        Assert.True(landed > 3);
        Assert.Equal(landed * s.JabWeight, jabs.PlayerPunchPoints);
    }

    [Fact]
    public void AC_F2_1_ALandedPunchThatEmptiesTheBarIsAKoOnThatTickForThePlayerAndForTheCpu()
    {
        var player = NewBout();
        player.CpuHealth!.Set(0.01);
        var tick = 0;
        for (var t = 1; t <= 60 && player.Result is null; t++)
        {
            player.Tick(t == PressTick ? Sim.Press(FighterState.Jab) : default);
            tick = t;
        }

        Assert.Equal(0, player.CpuHealth.Current);
        Assert.Equal(new BoutResult(BoutWinner.Player, BoutMethod.Ko, tick, 0, 0, Rules.Scoring.JabWeight, 0), player.Result);

        var cpu = NewBout();
        cpu.PlayerHealth!.Set(0.01);
        cpu.CpuInputOverride = CpuThrows(FighterState.Jab);
        for (var t = 1; t <= 60 && cpu.Result is null; t++)
        {
            cpu.Tick(default);
            tick = t;
        }

        Assert.Equal(0, cpu.PlayerHealth.Current);
        Assert.Equal(BoutWinner.Cpu, cpu.Result!.Value.Winner);
        Assert.Equal(BoutMethod.Ko, cpu.Result.Value.Method);
        Assert.Equal(tick, cpu.Result.Value.EndTick);
    }

    [Fact]
    public void AC_F2_1_BothReachingZeroOnTheSameTickIsADoubleKoAndAKoOnTheLastTickBeatsTheDecision()
    {
        var both = NewBout();
        both.PlayerHealth!.Set(0.01);
        both.CpuHealth!.Set(0.01);
        both.CpuInputOverride = CpuThrows(FighterState.Jab);
        for (var t = 1; t <= 60 && both.Result is null; t++)
        {
            both.Tick(t == PressTick ? Sim.Press(FighterState.Jab) : default);
        }

        Assert.Equal(BoutWinner.None, both.Result!.Value.Winner);
        Assert.Equal(BoutMethod.DoubleKo, both.Result.Value.Method);
        Assert.Equal(0, both.PlayerHealth.Current);
        Assert.Equal(0, both.CpuHealth.Current);

        var rules = WithRound(2);
        var last = NewBout(rules: rules);
        last.CpuHealth!.Set(0.01);
        var press = rules.BoutEnd.RoundTicks(Moves.TickRate) - Moves.Get(FighterState.Jab).StartupFrames;
        for (var t = 1; t <= rules.BoutEnd.RoundTicks(Moves.TickRate) + 5 && last.Result is null; t++)
        {
            last.Tick(t == press ? Sim.Press(FighterState.Jab) : default);
        }

        Assert.Equal(BoutMethod.Ko, last.Result!.Value.Method);
        Assert.Equal(rules.BoutEnd.RoundTicks(Moves.TickRate), last.Result.Value.EndTick);
    }

    private static string Snapshot(Bout bout) => string.Join(
        "|",
        bout.Player.State, bout.Player.Phase, bout.Player.PhaseFrame, bout.Player.X, bout.Cpu.State, bout.Cpu.Phase, bout.Cpu.PhaseFrame, bout.CpuX,
        bout.PlayerHealth!.Current, bout.PlayerHealth.Max, bout.CpuHealth!.Current, bout.CpuHealth.Max, bout.Player.Stamina!.Current, bout.Cpu.Stamina!.Current,
        bout.Player.Stamina.Condition, bout.Cpu.Stamina.Condition, bout.PlayerPunchPoints, bout.CpuPunchPoints, bout.TicksElapsed, bout.ClockText, bout.Result,
        bout.Brain.Random.Draws, bout.Brain.State);

    [Fact]
    public void AC_F2_2_AfterTheEndNothingChangesWhateverTheInput()
    {
        var bout = new Bout(Moves, TestData.Ai(), Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), new HealthSetup(Rules, 5, 5, 5, 5));
        for (var t = 0; t < 400; t++)
        {
            bout.Tick(default);
        }

        Assert.True(bout.Brain.Random.Draws > 0, "the CPU never drew a number before the end, so the check proves nothing");
        bout.CpuHealth!.Set(0);
        bout.Tick(default);
        Assert.NotNull(bout.Result);
        var frozen = Snapshot(bout);
        var everyKey = new FighterInput(1, true, true, true, true, true, true, true, true, true, true);
        bout.CpuInputOverride = view => everyKey;
        for (var t = 0; t < 600; t++)
        {
            bout.Tick(t % 2 == 0 ? everyKey : new FighterInput(MoveAxis: -1));
            Assert.Equal(frozen, Snapshot(bout));
        }

        Assert.Null(bout.PlayerStrike);
        Assert.Null(bout.CpuStrike);
    }

    [Fact]
    public void AC41_2_AC_F2_3_TimeUpComesOnTheExactTickAndTheClockReadsMSS()
    {
        var bout = NewBout();
        var ticks = Rules.BoutEnd.RoundTicks(Moves.TickRate);
        Assert.Equal(Rules.BoutEnd.RoundSeconds * Moves.TickRate, ticks);
        Assert.Equal("3:00", bout.ClockText);
        for (var t = 1; t < ticks; t++)
        {
            bout.Tick(default);
            Assert.Null(bout.Result);
            Assert.Equal((double)(ticks - t) / Moves.TickRate, bout.RemainingSeconds!.Value, 9);
        }

        Assert.Equal("0:01", bout.ClockText);
        bout.Tick(default);
        Assert.Equal("0:00", bout.ClockText);
        Assert.Equal(BoutMethod.Decision, bout.Result!.Value.Method);
        Assert.Equal(ticks, bout.Result.Value.EndTick);
        Assert.Equal(BoutWinner.None, bout.Result.Value.Winner);
        Assert.Equal((Rules.Scoring.WinnerPoints, Rules.Scoring.WinnerPoints), (bout.Result.Value.PlayerRoundPoints, bout.Result.Value.CpuRoundPoints));
        bout.Tick(default);
        Assert.Equal("0:00", bout.ClockText);
        Assert.Equal(ticks, bout.TicksElapsed);
    }

    [Fact]
    public void AC41_2_TheRoundIsScoredOnPunchPointsForThePlayerAndForTheCpu()
    {
        var rules = WithRound(2);
        var s = rules.Scoring;
        var player = NewBout(rules: rules);
        var cpu = NewBout(rules: rules);
        cpu.CpuInputOverride = CpuThrows(FighterState.Jab);
        for (var t = 1; t <= 130; t++)
        {
            player.Tick(t == PressTick ? Sim.Press(FighterState.Jab) : default);
            cpu.Tick(default);
        }

        Assert.Equal(new BoutResult(BoutWinner.Player, BoutMethod.Decision, 120, s.WinnerPoints, s.LoserPoints, s.JabWeight, 0), player.Result);
        Assert.Equal(new BoutResult(BoutWinner.Cpu, BoutMethod.Decision, 120, s.LoserPoints, s.WinnerPoints, 0, s.JabWeight), cpu.Result);

        var close = NewBout(rules: rules with { Scoring = s with { EvenMargin = 1.5 } });
        close.SetPunchPoints(3, 2);
        for (var t = 1; t <= 120; t++)
        {
            close.Tick(default);
        }

        Assert.Equal((BoutWinner.None, s.WinnerPoints, s.WinnerPoints), (close.Result!.Value.Winner, close.Result.Value.PlayerRoundPoints, close.Result.Value.CpuRoundPoints));
    }

    [Fact]
    public void TheEndTextFollowsTheR9Table()
    {
        var s = Rules.Scoring;
        var tick = Moves.TickRate;
        Assert.Equal(new[] { "KO - YOU WIN", "Round time 1:05", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.Player, BoutMethod.Ko, (65 * tick) + 3, 0, 0, 4, 1), s, tick));
        Assert.Equal(new[] { "KO - CPU WINS", "Round time 0:09", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.Cpu, BoutMethod.Ko, 9 * tick, 0, 0, 4, 1), s, tick));
        Assert.Equal(new[] { "DOUBLE KO - DRAW", "Round time 3:00", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.None, BoutMethod.DoubleKo, 180 * tick, 0, 0, 4, 1), s, tick));
        Assert.Equal(new[] { "YOU WIN ON POINTS", "10-9   Punch points: YOU 12 - CPU 8", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.Player, BoutMethod.Decision, 1, 10, 9, 12, 8), s, tick));
        Assert.Equal(new[] { "CPU WINS ON POINTS", "10-9   Punch points: YOU 8 - CPU 12", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.Cpu, BoutMethod.Decision, 1, 9, 10, 8, 12), s, tick));
        Assert.Equal(new[] { "DRAW", "10-10   Punch points: YOU 5 - CPU 5", "Esc: menu" }, BoutReadout.EndLines(new BoutResult(BoutWinner.None, BoutMethod.Decision, 1, 10, 10, 5, 5), s, tick));
        Assert.Equal("DRAW", BoutReadout.EndLines(new BoutResult(BoutWinner.None, BoutMethod.Decision, 1, 10, 10, 5.5, 5.5), s with { JabWeight = 1.5 }, tick)[0]);
        Assert.Contains("YOU 5.5 - CPU 5.0", BoutReadout.EndLines(new BoutResult(BoutWinner.None, BoutMethod.Decision, 1, 10, 10, 5.5, 5), s with { JabWeight = 1.5 }, tick)[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AC_F2_4_WithHealthOffThereIsNoHealthResultOrEndAndTwoSeededBoutsAgreeTickForTick()
    {
        var offRules = Rules with { Health = Rules.Health with { Enabled = false } };
        var off = NewBout(rules: offRules, ai: TestData.Ai());
        var none = new Bout(Moves, TestData.Ai(), -0.4, 0.4, null, new StaminaSetup(Stamina, 5, 5));
        Assert.Null(off.PlayerHealth);
        Assert.Null(off.ClockText);
        for (var t = 0; t < 11000; t++)
        {
            off.Tick(default);
            none.Tick(default);
        }

        Assert.Null(off.Result);
        Assert.Null(off.EndLines);
        Assert.Equal(none.Player.X, off.Player.X);
        Assert.Equal(none.CpuX, off.CpuX);

        var a = NewBout(ai: TestData.Ai());
        var b = NewBout(ai: TestData.Ai());
        for (var t = 1; t <= 11000 && a.Result is null; t++)
        {
            var input = t % 33 == 4 ? Sim.Press(FighterState.Jab) : default;
            a.Tick(input);
            b.Tick(input);
            Assert.Equal((a.PlayerHealth!.Current, a.CpuHealth!.Current, a.PlayerPunchPoints, a.CpuPunchPoints, a.Result), (b.PlayerHealth!.Current, b.CpuHealth!.Current, b.PlayerPunchPoints, b.CpuPunchPoints, b.Result));
        }

        Assert.NotNull(a.Result);
    }
}
