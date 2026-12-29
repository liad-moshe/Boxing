using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// Slice F4 AC23 (issue #55, docs/specs/overcommit-counters.md): over seeds 1 to 10 a patient fundamentals script does better than a button masher and takes
/// far fewer Counters. The setup, the two scripts and the measures are the spec's, word for word; only the data file is a tuning value.
/// </summary>
public class OvercommitBalanceTests
{
    private const int Seeds = 10;
    private const double Epsilon = 1e-9;
    private const double RoundSeconds = 90;

    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private readonly ITestOutputHelper _output;

    public OvercommitBalanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static readonly FighterState[] MasherPunches =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private sealed record Outcome(double Dealt, double Taken, int CountersTaken, string Result);

    /// <summary>Anvil against Anvil, stamina, health, range and overcommit on, a 90 s round, AI seed = the seed, no head-reach check.</summary>
    private static Bout NewBout(int seed)
    {
        var stats = Roster.FindOrFirst("anvil").Stats;
        var rules = TestData.Health() with { BoutEnd = new BoutEndTuning(RoundSeconds) };
        return new Bout(
            Moves,
            TestData.Ai() with { RandomSeed = seed },
            Roster.PlayerX,
            Roster.OpponentX,
            null,
            new StaminaSetup(TestData.Stamina(), stats["stamina"], stats["stamina"]),
            new HealthSetup(rules, stats["power"], stats["chin"], stats["power"], stats["chin"]),
            new RangeSetup(TestData.Range(), stats["reach"], stats["reach"]),
            TestData.Overcommit());
    }

    private static Outcome Play(int seed, Func<Bout, int, FighterInput> script)
    {
        var bout = NewBout(seed);
        var taken = 0;
        for (var tick = 0; bout.Result is null; tick++)
        {
            bout.Tick(script(bout, tick));
            taken += bout.CpuStrike is { Counter: true } ? 1 : 0;
        }

        var max = TestData.Health().Health.Max;
        var result = bout.Result!.Value;
        return new Outcome(max - bout.CpuHealth!.Current, max - bout.PlayerHealth!.Current, taken, $"{result.Method}/{result.Winner} at {result.EndTick / (double)Moves.TickRate:0.0} s");
    }

    /// <summary>Never guards or slips; walks in to cross reach; every 6th tick inside it presses a random punch to the head from its own generator.</summary>
    private static Func<Bout, int, FighterInput> Masher(int seed)
    {
        var random = new AiRandom(1000 + seed);
        return (bout, tick) =>
        {
            var reach = bout.Player.EffectiveReachM(FighterState.Cross);
            var inReach = bout.Gap <= reach + Epsilon;
            var input = inReach && tick % 6 == 0 ? Sim.Press(MasherPunches[(int)Math.Floor(6 * random.Next())]) : default;
            return input with { MoveAxis = inReach ? 0 : 1 };
        };
    }

    /// <summary>Holds guard and walks in to jab reach; at most one press a tick: the slip counter cross, else a slip of a head cross, else a Fresh jab.</summary>
    private static FighterInput Fundamentals(Bout bout, int tick)
    {
        var me = bout.Player;
        var cpu = bout.Cpu;
        var gap = bout.Gap;
        var jabReach = me.EffectiveReachM(FighterState.Jab);
        var crossReach = me.EffectiveReachM(FighterState.Cross);
        var input = new FighterInput(GuardHeld: true, MoveAxis: gap > jabReach + Epsilon ? 1 : 0);
        var slipping = me.State is FighterState.SlipLeft or FighterState.SlipRight;
        var punching = MoveSet.IsPunch(me.State);
        if (slipping && me.Phase == MovePhase.Active && me.PhaseFrame == Moves.Get(me.State).PunchCancelFromActiveFrame - 1 && gap <= crossReach + Epsilon)
        {
            return input with { CrossPressed = true };
        }

        if (!punching && !slipping && cpu.State == FighterState.Cross && cpu.Target == PunchTarget.Head && cpu.Phase == MovePhase.Startup
            && cpu.PhaseFrame <= cpu.StartupFrames - Moves.Get(FighterState.SlipLeft).StartupFrames && gap <= cpu.EffectiveReachM(FighterState.Cross) + Epsilon)
        {
            return input with { SlipLeftPressed = true };
        }

        if (!punching && !slipping && !MoveSet.IsPunch(cpu.State) && gap <= jabReach + Epsilon && me.Stamina!.Condition == StaminaCondition.Fresh)
        {
            return input with { JabPressed = true };
        }

        return input;
    }

    [Fact]
    public void AC23_FundamentalsBeatsMashingAndTheMasherIsCounteredFarMoreOften()
    {
        var better = 0;
        var masherCounters = 0;
        var fundamentalsCounters = 0;
        var rows = new List<string>
        {
            "| Seed | Masher dealt | Masher taken | Masher Counters taken | Masher result | Fund. dealt | Fund. taken | Fund. Counters taken | Fund. result | Fund. better |",
            "|---|---|---|---|---|---|---|---|---|---|",
        };
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var m = Play(seed, Masher(seed));
            var f = Play(seed, Fundamentals);
            var wins = f.Dealt * m.Taken > m.Dealt * f.Taken;
            better += wins ? 1 : 0;
            masherCounters += m.CountersTaken;
            fundamentalsCounters += f.CountersTaken;
            rows.Add($"| {seed} | {m.Dealt:0.00} | {m.Taken:0.00} | {m.CountersTaken} | {m.Result} | {f.Dealt:0.00} | {f.Taken:0.00} | {f.CountersTaken} | {f.Result} | {(wins ? "yes" : "no")} |");
        }

        rows.Add($"(a) fundamentals better in {better} of {Seeds} seeds (needs 8). (b) M = {masherCounters}, F = {fundamentalsCounters} (needs M >= 3F and M >= 10).");
        foreach (var row in rows)
        {
            _output.WriteLine(row);
        }

        Assert.True(better >= 8, $"(a) the fundamentals script was better in {better} of {Seeds} seeds");
        Assert.True(masherCounters >= 10 && masherCounters >= 3 * fundamentalsCounters, $"(b) M = {masherCounters}, F = {fundamentalsCounters}");
    }
}
