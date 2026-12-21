using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48): costs on the start tick, the extra Startup and the carried damage multiplier on the fighter (R2, R5; AC33.1, AC33.5, AC33.7, AC33.8).</summary>
public class StaminaFighterTests
{
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly MoveSet Moves = TestData.Moves();

    private static readonly FighterState[] Punches =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private static Sim NewSim(StaminaCondition? condition = null)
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
        Assert.Equal(condition ?? StaminaCondition.Fresh, stamina.Condition);
        return sim;
    }

    private static double CostOf(FighterState move) => T.Costs.Of(move);

    private static StaminaCondition[] Conditions => new[] { StaminaCondition.Fresh, StaminaCondition.Tired, StaminaCondition.Exhausted };

    private static int Extra(StaminaCondition c) => c switch
    {
        StaminaCondition.Tired => T.TiredStartupExtraFrames,
        StaminaCondition.Exhausted => T.ExhaustedStartupExtraFrames,
        _ => 0,
    };

    private static double Mult(StaminaCondition c) => c switch
    {
        StaminaCondition.Tired => T.TiredDamageMult,
        StaminaCondition.Exhausted => T.ExhaustedDamageMult,
        _ => 1.0,
    };

    public static IEnumerable<object[]> AllMoves()
    {
        foreach (var m in new[]
                 {
                     FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
                     FighterState.SlipLeft, FighterState.SlipRight,
                 })
        {
            yield return new object[] { m };
        }
    }

    [Theory]
    [MemberData(nameof(AllMoves))]
    public void AMoveStartedAtFullStaminaCostsTheMappedValueOnItsStartTickAndNothingAfter(FighterState move)
    {
        var sim = NewSim();
        var max = sim.Fighter.Stamina!.Max;
        sim.Step(Sim.Press(move));
        Assert.Equal(move, sim.Fighter.State);
        Assert.Equal(max - CostOf(move), sim.Fighter.Stamina.Current, 9);
        Assert.True(CostOf(move) > 0);
        var after = sim.Fighter.Stamina.Current;
        for (var i = 0; i < T.RegenDelayFrames - 1; i++)
        {
            sim.Step();
            Assert.Equal(after, sim.Fighter.Stamina.Current);
        }
    }

    [Fact]
    public void GuardWalkingAndStandingCostNothing()
    {
        var sim = NewSim();
        var max = sim.Fighter.Stamina!.Max;
        for (var i = 0; i < 30; i++)
        {
            sim.Step(new FighterInput(MoveAxis: 1));
        }

        for (var i = 0; i < 30; i++)
        {
            sim.Step(new FighterInput(GuardHeld: true));
        }

        Assert.Equal(max, sim.Fighter.Stamina.Current);
    }

    [Fact]
    public void ABufferedPressPaysWhenItStartsNotWhenItWasPressed()
    {
        var sim = NewSim();
        var stamina = sim.Fighter.Stamina!;
        sim.Step(Sim.Press(FighterState.Jab));
        sim.Step(Sim.Press(FighterState.Cross)); // cannot start during the jab's Startup: buffered
        Assert.Equal(FighterState.Jab, sim.Fighter.State);
        Assert.Equal(stamina.Max - CostOf(FighterState.Jab), stamina.Current, 9);
        var guard = 0;
        while (sim.Fighter.State == FighterState.Jab && guard++ < 60)
        {
            var before = stamina.Current;
            sim.Step();
            if (sim.Fighter.State == FighterState.Cross)
            {
                Assert.Equal(before - CostOf(FighterState.Cross), stamina.Current, 9);
                return;
            }

            Assert.Equal(before, stamina.Current);
        }

        Assert.Fail("the buffered cross never started");
    }

    [Fact]
    public void ADroppedPressPaysNothing()
    {
        // Same-tick priority: the jab wins, the cross press of that tick is dropped.
        var sim = NewSim();
        sim.Step(new FighterInput(JabPressed: true, CrossPressed: true));
        Assert.Equal(sim.Fighter.Stamina!.Max - CostOf(FighterState.Jab), sim.Fighter.Stamina.Current, 9);

        // Buffer expiry: a rear hook never cancels a cross's Recovery, so the press waits past input.bufferFrames and is dropped.
        sim = NewSim();
        sim.Step(Sim.Press(FighterState.Cross));
        sim.Step(Sim.Press(FighterState.RearHook));
        var afterCross = sim.Fighter.Stamina!.Current;
        while (sim.Fighter.State == FighterState.Cross)
        {
            sim.Step();
            Assert.Equal(afterCross, sim.Fighter.Stamina.Current);
        }

        for (var i = 0; i < 30; i++)
        {
            sim.Step();
            Assert.NotEqual(FighterState.RearHook, sim.Fighter.State);
            Assert.True(sim.Fighter.Stamina.Current >= afterCross);
        }
    }

    [Fact]
    public void ACancelAGuardPunchAndASlipCounterEachPayTheirOwnCostOnTheirTick()
    {
        // Cancel: jab then cross (named One-Two) pressed on the jab's first Recovery tick.
        var sim = NewSim();
        sim.Step(Sim.Press(FighterState.Jab));
        while (sim.Fighter.Phase != MovePhase.Recovery)
        {
            sim.Step();
        }

        var before = sim.Fighter.Stamina!.Current;
        sim.Step(Sim.Press(FighterState.Cross));
        Assert.Equal(FighterState.Cross, sim.Fighter.State);
        Assert.Equal(before - CostOf(FighterState.Cross), sim.Fighter.Stamina.Current, 9);

        // From guard.
        sim = NewSim();
        sim.Step(new FighterInput(GuardHeld: true));
        sim.Step(Sim.Press(FighterState.Jab, guard: true));
        Assert.Equal(FighterState.Jab, sim.Fighter.State);
        Assert.Equal(sim.Fighter.Stamina!.Max - CostOf(FighterState.Jab), sim.Fighter.Stamina.Current, 9);

        // From a slip's counter window: the slip cost, then the jab cost on the counter tick.
        sim = NewSim();
        sim.Step(Sim.Press(FighterState.SlipLeft));
        sim.Step(Sim.Press(FighterState.Jab)); // buffered until the counter window opens
        Assert.Equal(sim.Fighter.Stamina!.Max - CostOf(FighterState.SlipLeft), sim.Fighter.Stamina.Current, 9);
        while (sim.Fighter.State == FighterState.SlipLeft)
        {
            sim.Step();
        }

        Assert.Equal(FighterState.Jab, sim.Fighter.State);
        Assert.Equal(sim.Fighter.Stamina.Max - CostOf(FighterState.SlipLeft) - CostOf(FighterState.Jab), sim.Fighter.Stamina.Current, 9);
    }

    [Theory]
    [MemberData(nameof(AllMoves))]
    public void AtZeroStaminaAnyLegalPressStartsOnTheSameTickAndStaminaStaysZero(FighterState move)
    {
        var full = new Sim(Moves, 0.8);
        full.Step(Sim.Press(move));
        var spent = NewSim(StaminaCondition.Exhausted);
        spent.Step(Sim.Press(move));
        Assert.Equal(full.Fighter.State, spent.Fighter.State);
        Assert.Equal(move, spent.Fighter.State);
        Assert.Equal(0, spent.Fighter.Stamina!.Current);
        for (var i = 0; i < 60; i++)
        {
            spent.Step();
            Assert.InRange(spent.Fighter.Stamina.Current, 0, spent.Fighter.Stamina.Max);
        }
    }

    /// <summary>Starts <paramref name="move"/> on tick 1 and returns its Startup, Active and Recovery lengths and the tick of its first Active tick.</summary>
    private static (int Startup, int Active, int Recovery, int FirstActive) Measure(Sim sim, FighterState move)
    {
        int startup = 0, active = 0, recovery = 0, firstActive = 0, tick = 0;
        sim.Step(Sim.Press(move));
        do
        {
            tick++;
            switch (sim.Fighter.Phase)
            {
                case MovePhase.Startup:
                    startup++;
                    break;
                case MovePhase.Active:
                    active++;
                    firstActive = firstActive == 0 ? tick : firstActive;
                    break;
                default:
                    recovery++;
                    break;
            }

            sim.Step();
        }
        while (sim.Fighter.State == move);
        return (startup, active, recovery, firstActive);
    }

    [Fact]
    public void ApunchStartedFreshTiredOrExhaustedHasTheExtraStartupAndNothingElseChanges()
    {
        foreach (var condition in Conditions)
        {
            foreach (var punch in Punches)
            {
                var def = Moves.Get(punch);
                var (startup, active, recovery, firstActive) = Measure(NewSim(condition), punch);
                Assert.Equal(def.StartupFrames + Extra(condition), startup);
                Assert.Equal(def.ActiveFrames, active);
                Assert.Equal(def.RecoveryFrames, recovery);
                Assert.Equal(def.StartupFrames + Extra(condition) + 1, firstActive);
            }
        }
    }

    [Fact]
    public void ApunchFromGuardAndAFlowPunchGetTheExtraStartupToo()
    {
        foreach (var condition in Conditions)
        {
            // From guard.
            var sim = NewSim(condition);
            sim.Step(new FighterInput(GuardHeld: true));
            var def = Moves.Get(FighterState.Cross);
            sim.Step(Sim.Press(FighterState.Cross, guard: true));
            var startup = 1;
            while (sim.Fighter.Phase == MovePhase.Startup && sim.Fighter.PhaseFrame < sim.Fighter.StartupFrames)
            {
                sim.Step();
                startup++;
            }

            Assert.Equal(def.StartupFrames + Extra(condition), startup);

            // A flow punch (the One-Two cross): base + extra - flow skip.
            sim = NewSim(condition);
            sim.Step(Sim.Press(FighterState.Jab));
            while (sim.Fighter.Phase != MovePhase.Recovery)
            {
                sim.Step();
            }

            sim.Step(Sim.Press(FighterState.Cross));
            Assert.Equal(FighterState.Cross, sim.Fighter.State);
            var net = 1;
            while (sim.Fighter.Phase == MovePhase.Startup)
            {
                sim.Step();
                net += sim.Fighter.Phase == MovePhase.Startup ? 1 : 0;
            }

            Assert.Equal(def.StartupFrames + Extra(condition) - Moves.FlowSkipFrames, net);
            Assert.Equal(MovePhase.Active, sim.Fighter.Phase);
        }
    }

    [Fact]
    public void ASlipKeepsItsStartupInEveryCondition()
    {
        foreach (var condition in Conditions)
        {
            var (startup, _, _, _) = Measure(NewSim(condition), FighterState.SlipLeft);
            Assert.Equal(Moves.Get(FighterState.SlipLeft).StartupFrames, startup);
        }
    }

    [Fact]
    public void AConditionChangeMidPunchChangesNothingAndTheOwnCostDoesNotTimeItsOwnPunch()
    {
        // Fresh punch, stamina emptied while it winds up: it keeps the Startup it started with.
        var sim = NewSim();
        sim.Step(Sim.Press(FighterState.Cross));
        sim.Step();
        sim.Fighter.Stamina!.Set(0);
        var startup = 2;
        while (sim.Fighter.Phase == MovePhase.Startup)
        {
            sim.Step();
            startup += sim.Fighter.Phase == MovePhase.Startup ? 1 : 0;
        }

        Assert.Equal(Moves.Get(FighterState.Cross).StartupFrames, startup);

        // A punch whose own cost pushes the share below Tired is still timed with the Fresh condition from before it.
        var edge = NewSim();
        var stamina = edge.Fighter.Stamina!;
        stamina.Set((T.TiredShare * stamina.Max) + (0.5 * CostOf(FighterState.Jab)));
        Assert.Equal(StaminaCondition.Fresh, stamina.Condition);
        var measured = Measure(edge, FighterState.Jab);
        Assert.Equal(Moves.Get(FighterState.Jab).StartupFrames, measured.Startup);
        Assert.Equal(StaminaCondition.Tired, stamina.Condition);
    }

    [Fact]
    public void APunchCarriesTheDamageMultiplierOfItsStartConditionForItsWholeDuration()
    {
        foreach (var condition in Conditions)
        {
            var sim = NewSim(condition);
            sim.Step(Sim.Press(FighterState.Jab));
            while (sim.Fighter.State == FighterState.Jab)
            {
                Assert.Equal(Mult(condition), sim.Fighter.PunchDamageMult);
                sim.Fighter.Stamina!.Set(sim.Fighter.Stamina.Max / 2 * (condition == StaminaCondition.Fresh ? 0 : 1));
                sim.Step();
            }

            Assert.Equal(1.0, sim.Fighter.PunchDamageMult);
        }
    }

    [Fact]
    public void WithoutAStaminaMeterTheFighterIsExactlyAsBefore()
    {
        var plain = new Sim(Moves, 0.8);
        var metered = NewSim();
        for (var tick = 0; tick < 600; tick++)
        {
            var input = BoutTests.Script(tick);
            plain.Step(input);
            metered.Step(input);
            Assert.Equal(plain.Fighter.State, metered.Fighter.State);
            Assert.Equal(plain.Fighter.Phase, metered.Fighter.Phase);
        }

        Assert.Equal(1.0, plain.Fighter.PunchDamageMult);
        Assert.Null(plain.Fighter.Stamina);
    }
}
