using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 safety (issue #55, docs/specs/overcommit-counters.md AC-F4-2 and AC-F4-3).</summary>
public class OvercommitSafetyTests
{
    private const int ThreeMinutes = 10800;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly StaminaTuning Stamina = TestData.Stamina();
    private static readonly HealthRules Rules = TestData.Health();
    private static readonly RangeTuning Range = TestData.Range();
    private static readonly AiTuning Ai = TestData.Ai();
    private readonly ITestOutputHelper _output;

    public OvercommitSafetyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>Stamina, health (max 300, so the script outlasts 3 minutes of punches), range and the shipped CPU.</summary>
    private static Bout NewBout(OvercommitTuning? overcommit = null) => new(
        Moves,
        Ai,
        Roster.PlayerX,
        Roster.OpponentX,
        null,
        new StaminaSetup(Stamina, 6, 6),
        new HealthSetup(Rules with { Health = Rules.Health with { Max = 300 }, BoutEnd = new BoutEndTuning(200) }, 9, 8, 4, 3),
        new RangeSetup(Range, 5, 7),
        overcommit);

    /// <summary>Everything a tick shows, as text (invariant culture, 9 decimals).</summary>
    private static string Describe(Bout b)
    {
        static string N(double? v) => v?.ToString("F9", CultureInfo.InvariantCulture) ?? "-";
        static string F(PlayerFighter f) => $"{N(f.X)} {f.State} {f.Phase} {f.PhaseFrame} {f.Target} {f.Contact} {N(f.Stamina?.Current)} {f.Stamina?.Condition}";
        static string S(Strike? s) => s is { } v ? $"{v.Kind} {v.Target} {v.Outcome}" : "-";
        var i = b.CpuInput;
        return $"{F(b.Player)}|{F(b.Cpu)}|{b.Brain.State} {b.Brain.Random.Draws}|{i.MoveAxis} {i.GuardHeld} {i.JabPressed} {i.CrossPressed} {i.SlipLeftPressed} {i.SlipRightPressed}|"
            + $"{S(b.PlayerStrike)} {S(b.CpuStrike)}|{N(b.PlayerHealth?.Current)} {N(b.CpuHealth?.Current)} {N(b.PlayerPunchPoints)} {N(b.CpuPunchPoints)} {b.Result?.Method}";
    }

    private static ulong Hash(Bout bout)
    {
        var hash = 14695981039346656037UL;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
            foreach (var b in Encoding.UTF8.GetBytes(Describe(bout)))
            {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }
        }

        return hash;
    }

    /// <summary>
    /// AC-F4-2: without the overcommit setup every tick equals the pre-F4 build's. The number was recorded on main at commit 7092d0f, before any F4 code.
    /// It depends on the shipped data files (not on the overcommit and counter blocks): a later slice that changes a rule or a value used here re-records it.
    /// </summary>
    [Fact]
    public void AC_F4_2_WithoutTheSetupAThreeMinuteBoutEqualsThePreF4Build()
    {
        var hash = Hash(NewBout());
        _output.WriteLine($"trace hash {hash}");
        Assert.Equal(16685237770633258676UL, hash);
    }

    [Fact]
    public void AC_F4_2_WithTheSetupOnTwoBoutsWithTheSameSeedAndInputAreIdenticalAndTheRuleIsInPlay()
    {
        var overcommit = TestData.Overcommit();
        var a = NewBout(overcommit);
        var b = NewBout(overcommit);
        var whiffTicks = 0;
        var counters = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            a.Tick(BoutTests.Script(tick));
            b.Tick(BoutTests.Script(tick));
            Assert.Equal(Describe(a), Describe(b));
            whiffTicks += a.Player.InWhiffRecovery ? 1 : 0;
            counters += (a.PlayerStrike?.Counter == true ? 1 : 0) + (a.CpuStrike?.Counter == true ? 1 : 0);
        }

        Assert.True(whiffTicks > 0 && counters > 0, $"the script gave {whiffTicks} whiff ticks and {counters} Counters");
    }

    [Fact]
    public void AC_F4_2_ThreeMinutesWithTheSetupOnRunInsideTheCoreBudget()
    {
        var bout = NewBout(TestData.Overcommit());
        bout.Tick(default);
        var watch = Stopwatch.StartNew();
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
        }

        _output.WriteLine($"10800 bout ticks with overcommit: {watch.Elapsed.TotalMilliseconds:0.00} ms (budget {Ai.CoreBudgetMs} ms)");
        Assert.True(watch.Elapsed.TotalMilliseconds < Ai.CoreBudgetMs);
    }

    // ---- AC-F4-3: F2's forgiving bands (AC-F2-5 a, b, c) with the setup on.

    private static Bout Feel(int seed, Func<Bout, FighterInput> player)
    {
        var stats = Roster.FindOrFirst("anvil").Stats;
        var s = stats["stamina"];
        var bout = new Bout(
            Moves,
            Ai with { RandomSeed = seed },
            Roster.PlayerX,
            Roster.OpponentX,
            null,
            new StaminaSetup(Stamina, s, s),
            new HealthSetup(Rules, stats["power"], stats["chin"], stats["power"], stats["chin"]),
            null,
            TestData.Overcommit());
        for (var t = 0; t < Rules.BoutEnd.RoundTicks(Moves.TickRate) + 10 && bout.Result is null; t++)
        {
            bout.Tick(player(bout));
        }

        return bout;
    }

    [Fact]
    public void AC_F4_3_APlayerWhoPressesNothingIsKoedButNeverBeforeFortySeconds()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var result = Feel(seed, _ => default).Result!.Value;
            _output.WriteLine($"seed {seed}: {result.Method} at {result.EndTick / (double)Moves.TickRate:0.0} s");
            Assert.Equal(BoutMethod.Ko, result.Method);
            Assert.Equal(BoutWinner.Cpu, result.Winner);
            Assert.True(result.EndTick >= 40 * Moves.TickRate, $"seed {seed}: KO at {result.EndTick} ticks");
        }
    }

    [Fact]
    public void AC_F4_3_APlayerWhoHoldsGuardAndNeverPunchesIsNeverKoed()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var bout = Feel(seed, _ => new FighterInput(GuardHeld: true));
            Assert.True(bout.PlayerHealth!.Current > 0, $"seed {seed}: the guarding player was KO'd");
            Assert.Equal(BoutMethod.Decision, bout.Result!.Value.Method);
        }
    }

    [Fact]
    public void AC_F4_3_AFundamentalsScriptWinsInAtLeastEightOfTenSeeds()
    {
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        var wins = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            var bout = Feel(
                seed,
                b => b.Gap <= jabReach && !MoveSet.IsPunch(b.Cpu.State) && !MoveSet.IsPunch(b.Player.State) ? new FighterInput(GuardHeld: true, JabPressed: true) : new FighterInput(GuardHeld: true));
            _output.WriteLine($"seed {seed}: {bout.Result?.Method}/{bout.Result?.Winner}");
            wins += bout.Result is { Winner: BoutWinner.Player } ? 1 : 0;
        }

        Assert.True(wins >= 8, $"the fundamentals script won {wins} of 10");
    }
}
