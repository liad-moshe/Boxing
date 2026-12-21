using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48): the pose stays smooth with the longer Startup (AC-F1-3), mashing has a price and patience pays (AC-F1-4, pillar 1), the stat is live (AC34).</summary>
public class StaminaFeelTests
{
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly MoveSet Moves = TestData.Moves();

    private static Sim NewSim(StaminaCondition condition)
    {
        var sim = new Sim(Moves, 0.8);
        var stamina = new Stamina(T, T.NeutralStat, Moves.TickRate);
        sim.Fighter.Stamina = stamina;
        stamina.Set(condition switch
        {
            StaminaCondition.Tired => 0.5 * (T.TiredShare + T.ExhaustedShare) * stamina.Max,
            StaminaCondition.Exhausted => 0,
            _ => stamina.Max,
        });
        return sim;
    }

    private static double[] Amounts(PoseBlend b) => new[] { b.LeftExtend, b.RightExtend, b.TorsoTurn, b.Guard, b.HookTurnDeg, b.HookArc };

    /// <summary>Every tick's pose amounts of one punch thrown from rest, including the return to rest.</summary>
    private static List<double[]> PoseOf(StaminaCondition condition, FighterState punch)
    {
        var sim = NewSim(condition);
        var list = new List<double[]> { new double[6] };
        sim.Step(Sim.Press(punch));
        do
        {
            list.Add(Amounts(PoseBlend.From(sim.Fighter, Moves, Stance.Orthodox)));
            sim.Step();
        }
        while (sim.Fighter.State == punch);
        list.Add(Amounts(PoseBlend.From(sim.Fighter, Moves, Stance.Orthodox)));
        return list;
    }

    [Theory]
    [InlineData(StaminaCondition.Tired)]
    [InlineData(StaminaCondition.Exhausted)]
    public void ALongerStartupSpreadsTheWindUpWithNoOvershootAndNoBiggerStepThanTheNormalPunch(StaminaCondition condition)
    {
        foreach (var punch in new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut })
        {
            var normal = PoseOf(StaminaCondition.Fresh, punch);
            var spent = PoseOf(condition, punch);
            Assert.True(spent.Count > normal.Count);
            for (var channel = 0; channel < 6; channel++)
            {
                var lo = normal.Min(p => p[channel]);
                // The hook arc 4b(1-b) peaks at exactly 1 when b = 1/2, which a Startup of 8 ticks samples and one of 7 does not: its range is 0 to 1.
                var hi = channel == 5 ? Math.Max(1.0, normal.Max(p => p[channel])) : normal.Max(p => p[channel]);
                var bigStep = Enumerable.Range(1, normal.Count - 1).Max(i => Math.Abs(normal[i][channel] - normal[i - 1][channel]));
                for (var i = 0; i < spent.Count; i++)
                {
                    Assert.InRange(spent[i][channel], lo - 1e-9, hi + 1e-9);
                    if (i > 0)
                    {
                        Assert.True(Math.Abs(spent[i][channel] - spent[i - 1][channel]) <= bigStep + 1e-9, $"{punch} {condition} channel {channel} tick {i}");
                    }
                }
            }
        }
    }

    /// <summary>Presses one fixed action list on its ticks, for <paramref name="seconds"/>; returns the sim and the stamina of every tick.</summary>
    private static (Sim Sim, List<(int Tick, StaminaCondition Condition)> Conditions) Run(int seconds, Func<int, FighterInput> script, Action<int, Sim>? beforePress = null)
    {
        var sim = NewSim(StaminaCondition.Fresh);
        var conditions = new List<(int, StaminaCondition)>();
        for (var tick = 0; tick < seconds * Moves.TickRate; tick++)
        {
            var input = script(tick);
            if (input != default)
            {
                beforePress?.Invoke(tick, sim);
            }

            sim.Step(input);
            conditions.Add((tick, sim.Fighter.Stamina!.Condition));
        }

        return (sim, conditions);
    }

    [Fact]
    public void AJabMasherIsTiredWithinEightSecondsAndExhaustedWithinTwelveAndEveryPressStillWorks()
    {
        // The jab key is pressed on every tick; the shipped named-or-wait rules decide what starts.
        var (_, conditions) = Run(20, _ => Sim.Press(FighterState.Jab));
        var tired = conditions.First(c => c.Condition != StaminaCondition.Fresh).Tick;
        var exhausted = conditions.First(c => c.Condition == StaminaCondition.Exhausted).Tick;
        Assert.True(tired < 8 * Moves.TickRate, $"tired at tick {tired}");
        Assert.True(exhausted < 12 * Moves.TickRate, $"exhausted at tick {exhausted}");

        // At zero stamina the masher still throws: jabs keep starting.
        var sim = NewSim(StaminaCondition.Exhausted);
        var starts = 0;
        for (var i = 0; i < 600; i++)
        {
            var before = sim.Fighter.State;
            sim.Step(Sim.Press(FighterState.Jab));
            starts += sim.Fighter.State == FighterState.Jab && sim.Fighter.Phase == MovePhase.Startup && sim.Fighter.PhaseFrame == 1 ? 1 : 0;
            Assert.InRange(sim.Fighter.Stamina!.Current, 0, sim.Fighter.Stamina.Max);
            _ = before;
        }

        Assert.True(starts > 10);
    }

    [Fact]
    public void ApacedJabEveryNinetyTicksAndAJabCrossEveryOneEightyTicksNeverLeaveFreshAndAreFullBeforeEveryPress()
    {
        FighterInput Jab(int tick) => tick % 90 == 0 ? Sim.Press(FighterState.Jab) : default;
        var (jabSim, jabConditions) = Run(60, Jab, (_, sim) => Assert.Equal(sim.Fighter.Stamina!.Max, sim.Fighter.Stamina.Current, 9));
        Assert.All(jabConditions, c => Assert.Equal(StaminaCondition.Fresh, c.Condition));
        Assert.Equal(StaminaCondition.Fresh, jabSim.Fighter.Stamina!.Condition);

        FighterInput OneTwo(int tick) => tick % 180 == 0 ? Sim.Press(FighterState.Jab) : tick % 180 == 1 ? Sim.Press(FighterState.Cross) : default;
        var (_, oneTwoConditions) = Run(60, OneTwo, (tick, sim) =>
        {
            if (tick % 180 == 0)
            {
                Assert.Equal(sim.Fighter.Stamina!.Max, sim.Fighter.Stamina.Current, 9);
            }
        });
        Assert.All(oneTwoConditions, c => Assert.Equal(StaminaCondition.Fresh, c.Condition));
    }

    [Fact]
    public void TheStaminaStatIsLiveTheRosterBoxersHaveEqualMaxAndAHigherStatHasMoreRoom()
    {
        var roster = TestData.Roster();
        var maxes = roster.Fighters.Select(f => new Stamina(T, f.Stats["stamina"], Moves.TickRate).Max).ToList();
        Assert.True(maxes.Count >= 2);
        Assert.All(maxes, m => Assert.Equal(maxes[0], m));
        var low = new Stamina(T, 3, Moves.TickRate);
        var high = new Stamina(T, 8, Moves.TickRate);
        Assert.True(high.Max > low.Max);
        Assert.Equal(T.BaseMax * (1 + (8 - T.NeutralStat) * T.PerStatPointShare), high.Max, 9);
    }

    [Fact]
    public void TwoBoutsAtTheNeutralStatWithTheSameScriptedInputHaveTheSameMaxAndTrace()
    {
        var roster = TestData.Roster();
        var bout = new Bout(Moves, TestData.AiNoDefence() with { AttackChance = 0 }, -2.0, 2.0, null, new StaminaSetup(T, T.NeutralStat, T.NeutralStat));
        bout.CpuInputOverride = view => BoutTests.Script(view.Tick - 1) with { MoveAxis = 0 };
        Assert.Equal(bout.Player.Stamina!.Max, bout.Cpu.Stamina!.Max);
        for (var tick = 0; tick < 2000; tick++)
        {
            bout.Tick(BoutTests.Script(tick) with { MoveAxis = 0 });
            Assert.Equal(bout.Player.Stamina.Current, bout.Cpu.Stamina.Current);
        }

        Assert.True(roster.StatMax >= 8);
    }
}
