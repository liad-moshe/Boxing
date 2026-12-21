using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48): the bout's side of stamina: blocked-hit cost, both boxers under the same rules, the CPU brain, the switch, determinism (AC33.2, AC-F1-1, AC-F1-2, AC-F1-5).</summary>
public class StaminaBoutTests
{
    private const int AttackTick = 30;
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly AiTuning Idle = TestData.AiNoDefence() with { AttackChance = 0 };
    private readonly ITestOutputHelper _output;

    public StaminaBoutTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>A bout with the boxers a given gap apart (inside every punch's reach unless a bigger one is given) and both meters at the neutral stat.</summary>
    private static Bout NewBout(double gap = 0.9, StaminaTuning? tuning = null, int playerStat = 5, int cpuStat = 5, AiTuning? ai = null) =>
        new(Moves, ai ?? Idle, -gap / 2, gap / 2, null, new StaminaSetup(tuning ?? T, playerStat, cpuStat));

    private static FighterInput Guard => new(GuardHeld: true);

    private static (Bout Bout, List<(int Tick, double Player, double Cpu, HitOutcome? Player0, HitOutcome? Cpu0)> Trace) RunAttack(
        Func<int, FighterInput> player, Func<int, FighterInput> cpu, int ticks)
    {
        var bout = NewBout();
        bout.CpuInputOverride = view => cpu(view.Tick);
        var trace = new List<(int, double, double, HitOutcome?, HitOutcome?)>();
        for (var t = 1; t <= ticks; t++)
        {
            bout.Tick(player(t));
            trace.Add((t, bout.Player.Stamina!.Current, bout.Cpu.Stamina!.Current, bout.PlayerStrike?.Outcome, bout.CpuStrike?.Outcome));
        }

        return (bout, trace);
    }

    private static FighterInput JabAt(int t, int tick = AttackTick) => t == tick ? new FighterInput(JabPressed: true) : default;

    [Fact]
    public void ADefenderWhoseGuardBlocksPaysBlockedHitOnTheContactTickOnceAndTheAttackerPaysOnlyHisOwnCost()
    {
        var contact = AttackTick + Moves.Get(FighterState.Jab).StartupFrames;
        var (bout, trace) = RunAttack(t => JabAt(t), _ => Guard, contact + 10);
        var max = bout.Player.Stamina!.Max;
        var blocked = trace.Single(r => r.Player0 is not null);
        Assert.Equal(HitOutcome.Blocked, blocked.Player0);
        Assert.Equal(contact, blocked.Tick);
        Assert.Equal(max - T.Costs.Jab, blocked.Player, 9);
        Assert.Equal(bout.Cpu.Stamina!.Max - T.Costs.BlockedHit, blocked.Cpu, 9);
        Assert.All(trace.Where(r => r.Tick < contact), r => Assert.Equal(bout.Cpu.Stamina.Max, r.Cpu));
        Assert.All(trace.Where(r => r.Tick > contact), r => Assert.Equal(blocked.Cpu, r.Cpu)); // nothing again for that punch
    }

    [Fact]
    public void ACpuPunchBlockedByThePlayersGuardChargesOnlyThePlayer()
    {
        var contact = AttackTick + Moves.Get(FighterState.Jab).StartupFrames;
        var (bout, trace) = RunAttack(_ => Guard, t => JabAt(t), contact + 10);
        var row = trace.Single(r => r.Cpu0 is not null);
        Assert.Equal(HitOutcome.Blocked, row.Cpu0);
        Assert.Equal(bout.Player.Stamina!.Max - T.Costs.BlockedHit, row.Player, 9);
        Assert.Equal(bout.Cpu.Stamina!.Max - T.Costs.Jab, row.Cpu, 9);
    }

    [Fact]
    public void ALandedASlippedOrAGuardRaisingOutcomeCostsTheDefenderNothingForTheOutcome()
    {
        var contact = AttackTick + Moves.Get(FighterState.Jab).StartupFrames;
        var slip = Moves.Get(FighterState.SlipLeft).StartupFrames;
        var cases = new (string Name, Func<int, FighterInput> Defence, HitOutcome Expected, double Spent)[]
        {
            ("Landed on an idle defender", _ => default, HitOutcome.Landed, 0),
            ("GuardRaising", t => new FighterInput(GuardHeld: t >= contact - 1), HitOutcome.Landed, 0),
            ("Slipped", t => new FighterInput(SlipLeftPressed: t == contact - slip), HitOutcome.Slipped, T.Costs.Slip),
        };
        foreach (var (name, defence, expected, spent) in cases)
        {
            var (bout, trace) = RunAttack(t => JabAt(t), defence, contact + 5);
            var row = trace.Single(r => r.Player0 is not null);
            Assert.True(expected == row.Player0, $"{name}: {row.Player0}");
            Assert.Equal(bout.Cpu.Stamina!.Max - spent, row.Cpu, 9);
            Assert.Equal(bout.Player.Stamina!.Max - T.Costs.Jab, row.Player, 9);
        }
    }

    [Fact]
    public void TheCpuUnderTheSameInputScriptHasTheSameStaminaAndConditionTraceAsThePlayer()
    {
        // Out of reach of each other (no outcomes), so only the boxer's own actions spend stamina.
        FighterInput Script(int tick) => BoutTests.Script(tick) with { MoveAxis = 0 };
        var bout = NewBout(gap: 4.0);
        bout.CpuInputOverride = view => Script(view.Tick - 1);
        var spent = 0.0;
        for (var tick = 0; tick < 10800; tick++)
        {
            bout.Tick(Script(tick));
            Assert.Equal(bout.Player.Stamina!.Current, bout.Cpu.Stamina!.Current);
            Assert.Equal(bout.Player.Stamina.Condition, bout.Cpu.Stamina.Condition);
            Assert.Equal(bout.Player.State, bout.Cpu.State);
            spent = Math.Max(spent, bout.Player.Stamina.Max - bout.Player.Stamina.Current);
        }

        Assert.True(spent > 0);
    }

    [Fact]
    public void AnExhaustedCpuPressIsNotRefusedAndStartsWithTheExhaustedExtraStartup()
    {
        var bout = NewBout(gap: 4.0);
        bout.Cpu.Stamina!.Set(0);
        bout.CpuInputOverride = view => JabAt(view.Tick, 3);
        var startup = 0;
        for (var t = 1; t <= 40; t++)
        {
            bout.Tick(default);
            if (t == 3)
            {
                Assert.Equal(FighterState.Jab, bout.Cpu.State);
                Assert.Equal(0, bout.Cpu.Stamina.Current);
            }

            startup += bout.Cpu.State == FighterState.Jab && bout.Cpu.Phase == MovePhase.Startup ? 1 : 0;
        }

        Assert.Equal(Moves.Get(FighterState.Jab).StartupFrames + T.ExhaustedStartupExtraFrames, startup);
    }

    [Fact]
    public void TheShippedBrainPaysTheSameCostsAndTheViewHasNoStaminaField()
    {
        var ai = TestData.Ai();
        var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(T, 5, 5));
        var cpuSpent = 0.0;
        var previous = bout.Cpu.Stamina!.Current;
        for (var tick = 0; tick < 10800; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
            if (bout.Cpu.Stamina.Current < previous)
            {
                cpuSpent += previous - bout.Cpu.Stamina.Current;
            }

            previous = bout.Cpu.Stamina.Current;
        }

        Assert.True(cpuSpent > 0, "the shipped brain throws, slips or guards, so the CPU pays");
        Assert.DoesNotContain(typeof(AiView).GetProperties(), p => p.Name.Contains("Stamina") || p.PropertyType == typeof(Stamina) || p.PropertyType == typeof(StaminaCondition));
    }

    private static List<(FighterState P, MovePhase PPhase, double PX, FighterState C, MovePhase CPhase, double CX, HitOutcome? PO, HitOutcome? CO)> Trace(Bout bout, int ticks)
    {
        var list = new List<(FighterState, MovePhase, double, FighterState, MovePhase, double, HitOutcome?, HitOutcome?)>();
        for (var tick = 0; tick < ticks; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
            list.Add((bout.Player.State, bout.Player.Phase, bout.Player.X, bout.Cpu.State, bout.Cpu.Phase, bout.CpuX, bout.PlayerStrike?.Outcome, bout.CpuStrike?.Outcome));
        }

        return list;
    }

    [Fact]
    public void WithEnabledFalseTheBoutIsTheSameAsOneWithoutAStaminaSetupAndHasNoMeters()
    {
        var ai = TestData.Ai();
        var before = Trace(new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX), 10800);
        var off = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(T with { Enabled = false }, 5, 5));
        Assert.Null(off.Player.Stamina);
        Assert.Null(off.Cpu.Stamina);
        Assert.Equal(before, Trace(off, 10800));
    }

    [Fact]
    public void WithEnabledTrueAndNoActionAndNoPunchTheMetersStayFullAndTheTraceEqualsTheDisabledRun()
    {
        var wait = Idle with { StartDelayFrames = 100000 };
        var off = new Bout(Moves, wait, Roster.PlayerX, Roster.OpponentX);
        var on = new Bout(Moves, wait, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(T, 5, 5));
        for (var tick = 0; tick < 3000; tick++)
        {
            off.Tick(default);
            on.Tick(default);
            Assert.Equal((off.Player.State, off.Player.Phase, off.Player.X, off.CpuX), (on.Player.State, on.Player.Phase, on.Player.X, on.CpuX));
            Assert.Equal(on.Player.Stamina!.Max, on.Player.Stamina.Current);
            Assert.Equal(on.Cpu.Stamina!.Max, on.Cpu.Stamina.Current);
            Assert.Equal(StaminaCondition.Fresh, on.Player.Stamina.Condition);
        }
    }

    [Fact]
    public void TwoFreshBoutsWithTheSameSeedAndInputHaveTheSameStaminaAndConditionOnEveryTickAndRunInsideTheBudget()
    {
        var ai = TestData.Ai();
        var a = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(T, 5, 5));
        var b = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(T, 5, 5));
        var watch = Stopwatch.StartNew();
        for (var tick = 0; tick < 10800; tick++)
        {
            a.Tick(BoutTests.Script(tick));
            b.Tick(BoutTests.Script(tick));
            Assert.Equal((a.Player.Stamina!.Current, a.Player.Stamina.Condition, a.Cpu.Stamina!.Current, a.Cpu.Stamina.Condition),
                (b.Player.Stamina!.Current, b.Player.Stamina.Condition, b.Cpu.Stamina!.Current, b.Cpu.Stamina.Condition));
        }

        _output.WriteLine($"2 x 10800 bout ticks with stamina on: {watch.Elapsed.TotalMilliseconds:0.00} ms (budget {ai.CoreBudgetMs} ms for one)");
        Assert.True(watch.Elapsed.TotalMilliseconds < 2 * ai.CoreBudgetMs);
    }
}
