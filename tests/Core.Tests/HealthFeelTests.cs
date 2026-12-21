using System;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Slice F2 (issue #51): the forgiving band of AC-F2-5 on the shipped data and the per-tick budget with health on (AC-F2-4).</summary>
public class HealthFeelTests
{
    private const int Seeds = 10;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly StaminaTuning Stamina = TestData.Stamina();
    private static readonly HealthRules Rules = TestData.Health();
    private static readonly AiTuning Ai = TestData.Ai();
    private readonly ITestOutputHelper _output;

    public HealthFeelTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static Bout AnvilVsAnvil(int seed, AiTuning? ai = null)
    {
        var stats = Roster.FindOrFirst("anvil").Stats;
        var s = stats["stamina"];
        return new Bout(
            Moves,
            (ai ?? Ai) with { RandomSeed = seed },
            Roster.PlayerX,
            Roster.OpponentX,
            null,
            new StaminaSetup(Stamina, s, s),
            new HealthSetup(Rules, stats["power"], stats["chin"], stats["power"], stats["chin"]));
    }

    private static Bout Play(int seed, Func<Bout, FighterInput> player)
    {
        var bout = AnvilVsAnvil(seed);
        for (var t = 0; t < Rules.BoutEnd.RoundTicks(Moves.TickRate) + 10 && bout.Result is null; t++)
        {
            bout.Tick(player(bout));
        }

        return bout;
    }

    [Fact]
    public void AC_F2_5a_APlayerWhoPressesNothingIsKoedInEverySeedButNeverBeforeFortySeconds()
    {
        foreach (var seed in Enumerable.Range(1, Seeds))
        {
            var bout = Play(seed, _ => default);
            _output.WriteLine($"seed {seed}: {bout.Result?.Method} at {bout.Result?.EndTick / (double)Moves.TickRate:0.0} s");
            Assert.Equal(BoutMethod.Ko, bout.Result!.Value.Method);
            Assert.Equal(BoutWinner.Cpu, bout.Result.Value.Winner);
            Assert.True(bout.Result.Value.EndTick >= 40 * Moves.TickRate, $"seed {seed}: KO at {bout.Result.Value.EndTick} ticks");
        }
    }

    [Fact]
    public void AC_F2_5b_APlayerWhoHoldsGuardAndNeverPunchesIsNeverKoed()
    {
        foreach (var seed in Enumerable.Range(1, Seeds))
        {
            var bout = Play(seed, _ => new FighterInput(GuardHeld: true));
            _output.WriteLine($"seed {seed}: player health {bout.PlayerHealth!.Current:0.0}, result {bout.Result?.Method}/{bout.Result?.Winner}");
            Assert.True(bout.PlayerHealth.Current > 0, $"seed {seed}: the guarding player was KO'd");
            Assert.Equal(BoutMethod.Decision, bout.Result!.Value.Method);
        }
    }

    [Fact]
    public void AC_F2_5c_AFundamentalsScriptWinsInAtLeastEightOfTenSeeds()
    {
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        var wins = 0;
        foreach (var seed in Enumerable.Range(1, Seeds))
        {
            var bout = Play(
                seed,
                b => b.Gap <= jabReach && !MoveSet.IsPunch(b.Cpu.State) && !MoveSet.IsPunch(b.Player.State) ? new FighterInput(GuardHeld: true, JabPressed: true) : new FighterInput(GuardHeld: true));
            var won = bout.Result is { Winner: BoutWinner.Player };
            _output.WriteLine($"seed {seed}: {bout.Result?.Method}/{bout.Result?.Winner}, points {bout.PlayerPunchPoints}-{bout.CpuPunchPoints}, health {bout.PlayerHealth!.Current:0.0}-{bout.CpuHealth!.Current:0.0}");
            wins += won ? 1 : 0;
        }

        Assert.True(wins >= 8, $"the fundamentals script won {wins} of {Seeds}");
    }

    [Fact]
    public void ThreeMinutesWithHealthOnRunInsideTheCoreBudget()
    {
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX, null, new StaminaSetup(Stamina, 5, 5), new HealthSetup(Rules with { Health = Rules.Health with { Max = 300 } }, 5, 5, 5, 5));
        bout.Tick(default);
        var watch = Stopwatch.StartNew();
        for (var tick = 0; tick < 10800; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
        }

        _output.WriteLine($"10800 bout ticks with health: {watch.Elapsed.TotalMilliseconds:0.00} ms (budget {Ai.CoreBudgetMs} ms)");
        Assert.True(watch.Elapsed.TotalMilliseconds < Ai.CoreBudgetMs);
    }
}
