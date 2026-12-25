using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #48 (slice F1): the parts of AC33.3 and AC33.4 that the developer's tests only cover on the bare meter. These drive the fighter and the bout,
/// so the state-to-multiplier mapping in PlayerFighter and the "no rest multiplier before F3" rule are checked end to end. Expected numbers come from the data file.
/// </summary>
public class StaminaQaAcceptanceTests
{
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly MoveSet Moves = TestData.Moves();

    private static double PerTick => T.RegenPerSecond / Moves.TickRate;

    [Fact]
    public void AC33_4_RegenIsGuardRegenMultWhenTheStateAtTheEndOfTheTickIsGuardRaisingOrGuardingAndFullRateInEveryOtherState()
    {
        // No regen delay, so every tick regens and the rule that picks the multiplier is the only thing that differs between ticks.
        var tuning = T with { RegenDelayFrames = 0 };
        var sim = new Sim(Moves, 0.8);
        var meter = new Stamina(tuning, tuning.NeutralStat, Moves.TickRate);
        sim.Fighter.Stamina = meter;
        meter.Set(0.3 * meter.Max);

        var seen = new HashSet<FighterState>();

        // Walk the fighter through Idle, GuardRaising, Guarding, back to Idle, then a jab, a slip and a hook.
        var script = new List<FighterInput>();
        script.Add(default);
        for (var i = 0; i < 40; i++)
        {
            script.Add(new FighterInput(GuardHeld: true));
        }

        for (var i = 0; i < 40; i++)
        {
            script.Add(default);
        }

        script.Add(Sim.Press(FighterState.Jab));
        for (var i = 0; i < 40; i++)
        {
            script.Add(default);
        }

        script.Add(Sim.Press(FighterState.SlipLeft));
        for (var i = 0; i < 40; i++)
        {
            script.Add(default);
        }

        script.Add(Sim.Press(FighterState.LeadHook));
        for (var i = 0; i < 60; i++)
        {
            script.Add(default);
        }

        var costTicks = 0;
        foreach (var input in script)
        {
            var before = meter.Current;
            var started = input.JabPressed || input.SlipLeftPressed || input.LeadHookPressed;
            sim.Step(input);
            var state = sim.Fighter.State;
            seen.Add(state);
            var guarding = state is FighterState.GuardRaising or FighterState.Guarding;
            var expected = PerTick * (guarding ? tuning.GuardRegenMult : 1.0);
            if (started)
            {
                // The start tick pays the cost and then regens like any other tick (delay 0).
                costTicks++;
                var cost = tuning.Costs.Of(state);
                Assert.True(cost > 0);
                Assert.Equal(before - cost + expected, meter.Current, 9);
            }
            else
            {
                Assert.Equal(before + expected, meter.Current, 9);
            }
        }

        Assert.Equal(3, costTicks);
        Assert.Contains(FighterState.GuardRaising, seen);
        Assert.Contains(FighterState.Guarding, seen);
        Assert.Contains(FighterState.Idle, seen);
        Assert.Contains(FighterState.Jab, seen);
        Assert.Contains(FighterState.SlipLeft, seen);
        Assert.Contains(FighterState.LeadHook, seen);
        Assert.True(tuning.GuardRegenMult < 1.0, "the shipped guard multiplier must make guarding slower or this test proves nothing");
    }

    [Fact]
    public void AC33_3_AGapInTheOutsideBandRegensRestRegenMultTimesFasterOnlyWithTheRangeRulesOfSliceF3()
    {
        var range = TestData.Range();

        // Slice F3 R3 supersedes F1's "no rest multiplier": the band decides, and with restRegenMult 1 (or no range rules) every gap regens alike.
        double RegenOverOneSecond(double gap, bool withRange = true, double restMult = 1.0)
        {
            var idle = TestData.AiNoDefence() with { AttackChance = 0 };
            var bout = new Bout(Moves, idle, -gap / 2, gap / 2, null, new StaminaSetup(T with { RestRegenMult = restMult }, T.NeutralStat, T.NeutralStat), null, withRange ? new RangeSetup(range, 5, 5) : null);
            var meter = bout.Player.Stamina!;
            meter.Set(0.5 * meter.Max);
            var start = meter.Current;
            for (var tick = 0; tick < Moves.TickRate; tick++)
            {
                bout.Tick(default);
            }

            return meter.Current - start;
        }

        var near = RegenOverOneSecond(0.9, restMult: T.RestRegenMult);
        var far = RegenOverOneSecond(4.0, restMult: T.RestRegenMult);
        Assert.Equal(T.RegenPerSecond, near, 6);
        Assert.Equal(T.RegenPerSecond * T.RestRegenMult, far, 6);
        Assert.Equal(near, RegenOverOneSecond(0.9, withRange: false, restMult: T.RestRegenMult), 9);
        Assert.Equal(near, RegenOverOneSecond(4.0, withRange: false, restMult: T.RestRegenMult), 9);
        Assert.Equal(near, RegenOverOneSecond(4.0), 9);
        Assert.True(T.RestRegenMult > 1.0, "restRegenMult is shipped above 1 so a wrongly applied rest multiplier would show here");
    }
}
