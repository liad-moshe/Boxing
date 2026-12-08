using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 1, Part S3: punching straight out of the guard (AC8) and the old rule behind <c>guard.punchFromGuard</c> false (AC9).</summary>
public class PunchFromGuardTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly MoveSet NoPunchFromGuard = TestData.MovesEdited(r => r["guard"]!["punchFromGuard"] = false);

    private static FighterInput Hold => new(GuardHeld: true);

    [Theory]
    [InlineData(FighterState.Jab, true)]
    [InlineData(FighterState.Cross, true)]
    [InlineData(FighterState.Jab, false)]
    [InlineData(FighterState.Cross, false)]
    public void A_punch_pressed_while_the_guard_is_up_or_rising_starts_at_once_and_never_blocks(FighterState punch, bool fullyUp)
    {
        var sim = new Sim(Moves);
        var ticksHeld = fullyUp ? Moves.GuardRaiseFrames + 3 : 1;
        for (var i = 0; i < ticksHeld; i++)
        {
            sim.Step(Hold);
        }

        Assert.Equal(fullyUp ? FighterState.Guarding : FighterState.GuardRaising, sim.Fighter.State);

        sim.Step(Sim.Press(punch, guard: true));

        Assert.Equal(punch, sim.Fighter.State);
        Assert.False(sim.Fighter.IsBlocking);
        var def = Moves.Get(punch);
        var length = 1;
        while (sim.Fighter.State == punch)
        {
            Assert.False(sim.Fighter.IsBlocking);
            sim.Step(Hold);
            length++;
        }

        // The punch took its own length (a lone punch has no flow skip), then the guard raises again over raiseFrames.
        Assert.Equal(def.TotalFrames + 1, length);
        Assert.Equal(FighterState.GuardRaising, sim.Fighter.State);
        Assert.Equal(1, sim.Fighter.GuardFrame);
        Assert.False(sim.Fighter.IsBlocking);
        for (var i = 0; i < Moves.GuardRaiseFrames; i++)
        {
            sim.Step(Hold);
        }

        Assert.Equal(FighterState.Guarding, sim.Fighter.State);
        Assert.True(sim.Fighter.IsBlocking);
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    public void From_idle_a_punch_pressed_with_the_guard_key_on_the_same_tick_wins(FighterState punch)
    {
        var sim = new Sim(Moves);

        sim.Step(Sim.Press(punch, guard: true));

        Assert.Equal(punch, sim.Fighter.State);
        Assert.Equal(MovePhase.Startup, sim.Fighter.Phase);
        Assert.Equal(1, sim.Fighter.PhaseFrame);
        Assert.False(sim.Fighter.IsBlocking);
    }

    // AC9: the old rule behind the switch.
    [Fact]
    public void With_punchFromGuard_false_a_punch_is_ignored_while_guarding_and_the_guard_wins_from_idle()
    {
        var sim = new Sim(NoPunchFromGuard);
        sim.Step(Sim.Press(FighterState.Jab, guard: true));
        Assert.Equal(FighterState.GuardRaising, sim.Fighter.State);

        for (var i = 0; i < NoPunchFromGuard.GuardRaiseFrames + 2; i++)
        {
            sim.Step(Hold);
        }

        Assert.Equal(FighterState.Guarding, sim.Fighter.State);
        sim.Step(Sim.Press(FighterState.Cross, guard: true));
        Assert.Equal(FighterState.Guarding, sim.Fighter.State);
        Assert.True(sim.Fighter.IsBlocking);
    }

    [Fact]
    public void With_punchFromGuard_false_a_press_waits_for_the_guard_key_to_be_released_if_it_is_young_enough()
    {
        for (var release = 1; release <= NoPunchFromGuard.InputBufferFrames + 3; release++)
        {
            var sim = new Sim(NoPunchFromGuard);
            for (var i = 0; i < NoPunchFromGuard.GuardRaiseFrames + 2; i++)
            {
                sim.Step(Hold);
            }

            var press = sim.Tick + 1;
            sim.Step(Sim.Press(FighterState.Jab, guard: true));
            var startTick = -1;
            for (var i = 0; i < release; i++)
            {
                Assert.NotEqual(FighterState.Jab, sim.Fighter.State);
                sim.Step(i == release - 1 ? default : Hold);
            }

            // The key was released on tick press + release.
            var releasedOn = press + release;
            if (sim.Fighter.State == FighterState.Jab)
            {
                startTick = sim.Tick;
            }

            if (release <= NoPunchFromGuard.InputBufferFrames)
            {
                Assert.Equal(releasedOn, startTick);
            }
            else
            {
                Assert.Equal(-1, startTick);
                Assert.Equal(FighterState.Idle, sim.Fighter.State);
            }
        }
    }

    [Fact]
    public void With_punchFromGuard_false_a_slip_counter_still_fires_from_the_slip_with_the_guard_key_held()
    {
        var sim = new Sim(NoPunchFromGuard);
        sim.Step(new FighterInput(GuardHeld: true, SlipLeftPressed: true));
        sim.Step(new FighterInput(GuardHeld: true, JabPressed: true));
        while (sim.Fighter.State == FighterState.SlipLeft)
        {
            sim.Step(Hold);
        }

        Assert.Equal(FighterState.Jab, sim.Fighter.State);
        Assert.Equal(10, sim.Tick);
    }

    [Fact]
    public void A_buffered_press_does_not_survive_a_guard_that_comes_back_when_punchFromGuard_is_false()
    {
        // Slip from guard, press the cross on the slip's last tick with the key held: the cross is legal there, so it starts at once (not stuck behind the guard).
        var sim = new Sim(NoPunchFromGuard);
        var slip = NoPunchFromGuard.Get(FighterState.SlipLeft);
        sim.Step(new FighterInput(GuardHeld: true, SlipLeftPressed: true));
        sim.RunTo(slip.TotalFrames - 1);
        sim.Step(new FighterInput(GuardHeld: true, CrossPressed: true));

        Assert.Equal(FighterState.Cross, sim.Fighter.State);
        Assert.Equal(slip.TotalFrames, sim.Tick);
    }
}
