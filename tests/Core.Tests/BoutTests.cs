using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 1a: the bout (rules B1 to B5), the brain's Wait / Approach / Stalk and the per-tick cost (AC3, AC5 to AC10).</summary>
public class BoutTests
{
    private const int ThreeMinutes = 10800;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.AiNoDefence();
    private static readonly FighterRoster Roster = TestData.Roster();
    private readonly ITestOutputHelper _output;

    public BoutTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>The step 1a tests ask about walking and standing, so their CPU never attacks (the attack tests are in AiAttackTests).</summary>
    private static readonly AiTuning NoAttack = Ai with { AttackChance = 0 };

    private static Bout NewBout(Func<double, double, double>? probe = null) => new(Moves, NoAttack, Roster.PlayerX, Roster.OpponentX, probe);

    /// <summary>A 3 minute script of 45-tick segments: walking both ways, every punch (body and head), guard and slips. Presses happen on a segment's first tick.</summary>
    internal static FighterInput Script(int tick)
    {
        var first = tick % 45 == 0;
        return (tick / 45 % 12) switch
        {
            0 or 8 => new FighterInput(MoveAxis: 1),
            1 => first ? Sim.Press(FighterState.Jab) : default,
            2 => first ? Sim.Press(FighterState.Cross) : default,
            3 or 10 => new FighterInput(MoveAxis: -1),
            4 => new FighterInput(GuardHeld: true),
            5 => first ? Sim.Press(FighterState.SlipLeft) : default,
            6 => first ? Sim.Press(FighterState.Jab, body: true) : default,
            7 => first ? Sim.Press(FighterState.SlipRight) : default,
            9 => first ? Sim.Press(FighterState.LeadHook) : default,
            _ => default,
        };
    }

    private record Snapshot(AiState Brain, FighterInput Input, FighterState State, MovePhase Phase, double CpuX);

    private static List<Snapshot> Run(Bout bout, Func<int, FighterInput> script, int ticks)
    {
        var list = new List<Snapshot>();
        for (var tick = 0; tick < ticks; tick++)
        {
            bout.Tick(script(tick));
            list.Add(new Snapshot(bout.Brain.State, bout.CpuInput, bout.Cpu.State, bout.Cpu.Phase, bout.CpuX));
        }

        return list;
    }

    [Fact]
    public void ANewBoutStartsBothFightersAtTheRingPositionsAndKeepsTheMirrorAndTheTickOrder()
    {
        var bout = NewBout();
        Assert.Equal(Roster.PlayerX, bout.Player.X);
        Assert.Equal(Roster.OpponentX, bout.CpuX);
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            var before = bout.CpuX;
            bout.Tick(Script(tick));
            Assert.Equal(before, bout.Player.OpponentX);
            Assert.Equal(-bout.Player.X, bout.Cpu.OpponentX);
            Assert.Equal(-bout.Cpu.X, bout.CpuX);
            Assert.True(bout.CpuX - bout.Player.X >= Moves.MinSeparationM - 1e-9);
            Assert.True(bout.CpuX <= -Moves.MinX);
        }
    }

    [Fact]
    public void ACpuWalksInAtTheWalkSpeedStopsAtTheEngageGapAndFollowsARetreatingPlayerWithHysteresis()
    {
        var bout = NewBout();
        var step = Moves.WalkSpeedMps / Moves.TickRate;
        var walking = true;
        var walkedAfterRetreat = 0;
        var inBand = 0;
        for (var tick = 0; tick < 700; tick++)
        {
            var retreat = tick is >= 300 and < 340;
            var before = bout.CpuX;
            bout.Tick(new FighterInput(MoveAxis: retreat ? -1 : 0));
            var expected = tick < Ai.StartDelayFrames
                ? 0
                : (walking = walking ? bout.Gap > Ai.EngageGapM + 1e-9 : bout.Gap > Ai.EngageGapM + Ai.ReengageMarginM) ? 1 : 0;
            Assert.Equal(expected, bout.CpuInput.MoveAxis);
            Assert.Equal(before - (expected * step), bout.CpuX, 9);
            walkedAfterRetreat += tick >= 300 ? expected : 0;
            inBand += expected == 0 && bout.Gap > Ai.EngageGapM + 1e-9 ? 1 : 0;
        }

        Assert.True(inBand > 0, "the retreat never put the gap inside the hysteresis band");
        Assert.True(walkedAfterRetreat > 0, "the CPU never followed the retreat");
        Assert.True(bout.Gap <= Ai.EngageGapM + 1e-9);
        Assert.Equal(AiState.Stalk, bout.Brain.State);
    }

    [Fact]
    public void TheCpuNeverWalksOnATickOfAPlayerPunchAndTheGapStaysConstantDuringIt()
    {
        // The player throws a jab or a cross every 20 ticks and backs away between tick 300 and 500, so the CPU is walking in during many punches.
        static FighterInput Punching(int tick) =>
            tick % 40 == 0 ? Sim.Press(FighterState.Cross) with { MoveAxis = tick is >= 300 and < 500 ? -1 : 0 }
            : tick % 40 == 20 ? Sim.Press(FighterState.Jab)
            : new FighterInput(MoveAxis: tick is >= 300 and < 500 ? -1 : 0);

        var bout = NewBout();
        double? punchGap = null;
        var frozenWhileApproaching = 0;
        for (var tick = 0; tick < 900; tick++)
        {
            bout.Tick(Punching(tick));
            if (MoveSet.IsPunch(bout.Player.State))
            {
                punchGap ??= bout.Gap;
                Assert.Equal(0, bout.CpuInput.MoveAxis);
                Assert.Equal(punchGap.Value, bout.Gap, 12);
                frozenWhileApproaching += bout.Brain.State == AiState.Approach ? 1 : 0;
            }
            else
            {
                punchGap = null;
            }
        }

        Assert.True(frozenWhileApproaching > 20, "the script never made the CPU stand still because of a punch");
    }

    [Fact]
    public void TheCpuNeverPressesAPunchGuardOrSlipInStep1a()
    {
        var bout = NewBout();
        Assert.All(Run(bout, Script, ThreeMinutes), s => Assert.Equal(default, s.Input with { MoveAxis = 0 }));
        Assert.Equal(FighterState.Idle, bout.Cpu.State);
    }

    [Fact]
    public void TwoFreshBoutsWithTheSameSeedAndInputAreIdenticalTickForTick()
    {
        Assert.Equal(Run(NewBout(), Script, ThreeMinutes), Run(NewBout(), Script, ThreeMinutes));
    }

    [Fact]
    public void TheRangeIsQueriedExactlyOncePerTick()
    {
        var calls = 0;
        var bout = NewBout((player, cpu) =>
        {
            calls++;
            return cpu - player;
        });
        Run(bout, Script, ThreeMinutes);
        Assert.Equal(ThreeMinutes, calls);
    }

    [Fact]
    public void TheBrainConstructorTakesOnlyTuningAndHoldsNoFighterGeometryOrDelegate()
    {
        var constructor = Assert.Single(typeof(AiBrain).GetConstructors());
        Assert.All(constructor.GetParameters(), p => Assert.Contains(p.ParameterType, new[] { typeof(AiTuning), typeof(int) }));
        var forbidden = new[] { typeof(PlayerFighter), typeof(PunchContact), typeof(BodySurface) };
        var fields = typeof(AiBrain).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.All(fields, f => Assert.False(forbidden.Contains(f.FieldType) || typeof(Delegate).IsAssignableFrom(f.FieldType), f.Name));
    }

    [Fact]
    public void ThreeMinutesOfTheWholeBoutRunInsideTheCoreBudget()
    {
        // The CPU attacks here (step 1b): every tell, plan and recovery is inside the budget.
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX);
        bout.Tick(default);
        var watch = Stopwatch.StartNew();
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(Script(tick));
        }

        _output.WriteLine($"10800 bout ticks: {watch.Elapsed.TotalMilliseconds:0.00} ms (budget {Ai.CoreBudgetMs} ms)");
        Assert.True(watch.Elapsed.TotalMilliseconds < Ai.CoreBudgetMs);
    }
}
