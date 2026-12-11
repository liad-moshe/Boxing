using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 1, Part S: the one-slot input buffer (S1), the slip counter window (S2) and the target of a buffered press (S4). AC3 to AC7.</summary>
public class InputBufferTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterInput Jab = Sim.Press(FighterState.Jab);
    private static readonly FighterInput Cross = Sim.Press(FighterState.Cross);

    private static FighterInput Slip(FighterState slip) => Sim.Press(slip);

    /// <summary>Runs ticks 1..<paramref name="ticks"/> with the given presses (tick number to input); returns the state of every tick (index = tick).</summary>
    private static List<FighterState> Run(Sim sim, IDictionary<int, FighterInput> presses, int ticks, Action<int, PlayerFighter>? observe = null)
    {
        var states = new List<FighterState> { FighterState.Idle };
        for (var t = 1; t <= ticks; t++)
        {
            sim.Step(presses.TryGetValue(t, out var input) ? input : default);
            states.Add(sim.Fighter.State);
            observe?.Invoke(t, sim.Fighter);
        }

        return states;
    }

    // AC3 (a): a cross pressed during a jab fires on the jab's first Recovery tick.
    [Fact]
    public void A_cross_pressed_during_a_jab_starts_on_the_first_recovery_tick_when_inside_the_buffer()
    {
        var jab = Moves.Get(FighterState.Jab);
        var firstRecovery = jab.StartupFrames + jab.ActiveFrames + 1;
        for (var t = 2; t <= jab.StartupFrames + jab.ActiveFrames; t++)
        {
            var sim = new Sim(Moves);
            var states = Run(sim, new Dictionary<int, FighterInput> { [1] = Jab, [t] = Cross }, firstRecovery + 2);

            var fires = firstRecovery - t <= Moves.InputBufferFrames;
            Assert.True(fires, "with the shipped data the buffer always covers a jab's startup and active");
            for (var tick = 1; tick < firstRecovery; tick++)
            {
                Assert.Equal(FighterState.Jab, states[tick]);
            }

            Assert.Equal(FighterState.Cross, states[firstRecovery]);
        }
    }

    // AC3 (b), amended by playtest fix 1: the Cross of a One-Two chain (a flow punch) then a Jab (One-Two-Jab, a named follow-up): the jab fires on the cross's
    // first Recovery tick exactly when it is no more than bufferFrames old then; otherwise it waits for nothing but the reset and expires.
    [Fact]
    public void A_jab_pressed_during_a_one_two_cross_starts_on_the_first_recovery_tick_exactly_when_it_is_young_enough()
    {
        var cross = Moves.Get(FighterState.Cross);
        var jab = Moves.Get(FighterState.Jab);
        var crossStart = 1 + jab.StartupFrames + jab.ActiveFrames; // the cross cancels the jab on its first Recovery tick
        var skip = Moves.FlowSkipFrames;
        var firstRecovery = crossStart + cross.StartupFrames - skip + cross.ActiveFrames;
        var free = crossStart + cross.TotalFrames - skip + Moves.UnnamedResetFrames; // first tick that a non-named press could start
        var fired = new List<int>();
        for (var t = crossStart + 1; t <= firstRecovery - 1; t++)
        {
            var sim = new Sim(Moves);
            var states = Run(sim, new Dictionary<int, FighterInput> { [1] = Jab, [crossStart] = Cross, [t] = Jab }, free + 12);

            Assert.Equal(FighterState.Cross, states[crossStart]);
            for (var tick = crossStart; tick < firstRecovery; tick++)
            {
                Assert.Equal(FighterState.Cross, states[tick]); // never before the first Recovery tick
            }

            if (firstRecovery - t <= Moves.InputBufferFrames)
            {
                fired.Add(t);
                Assert.Equal(FighterState.Jab, states[firstRecovery]);
            }
            else
            {
                // Expired: nothing starts, the cross runs to its end and the fighter is idle after it.
                for (var tick = firstRecovery; tick < crossStart + cross.TotalFrames - skip; tick++)
                {
                    Assert.Equal(FighterState.Cross, states[tick]);
                }

                for (var tick = crossStart + cross.TotalFrames - skip; tick < states.Count; tick++)
                {
                    Assert.Equal(FighterState.Idle, states[tick]);
                }
            }
        }

        // With the shipped data (cross first Recovery tick is 9 ticks after its first tick) every press from its second tick on fires.
        Assert.Equal(crossStart + 1, fired[0]);
        Assert.Equal(firstRecovery - 1, fired[^1]);
    }

    // AC4: slip then punch.
    [Theory]
    [InlineData(FighterState.SlipLeft, FighterState.Jab)]
    [InlineData(FighterState.SlipLeft, FighterState.Cross)]
    [InlineData(FighterState.SlipRight, FighterState.Jab)]
    [InlineData(FighterState.SlipRight, FighterState.Cross)]
    public void A_punch_pressed_on_any_tick_of_a_slip_fires_on_max_of_press_and_the_first_counter_tick(FighterState slip, FighterState punch)
    {
        var def = Moves.Get(slip);
        var counter = 1 + def.StartupFrames + def.PunchCancelFromActiveFrame - 1;
        Assert.Equal(10, counter);
        for (var t = 2; t <= def.TotalFrames; t++)
        {
            var sim = new Sim(Moves);
            var expected = Math.Max(t, counter);
            var fires = expected - t <= Moves.InputBufferFrames;
            Assert.True(fires, $"press on slip tick {t} would be a dead press");
            var started = -1;
            Run(sim, new Dictionary<int, FighterInput> { [1] = Slip(slip), [t] = Sim.Press(punch) }, def.TotalFrames + 12, (tick, f) =>
            {
                if (started < 0 && f.State == punch)
                {
                    started = tick;
                    Assert.False(f.IsEvading);
                    Assert.Equal(EvadeSide.None, f.EvadeSide);
                }
            });

            Assert.Equal(expected, started);
        }
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void The_counter_punch_uses_the_stances_glove_on_its_first_tick(Stance stance)
    {
        foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            foreach (var punch in new[] { FighterState.Jab, FighterState.Cross })
            {
                var sim = new Sim(Moves);
                sim.Step(Slip(slip));
                sim.Step(Sim.Press(punch)); // tick 2, inside Startup
                sim.RunTo(9);
                Assert.Equal(slip, sim.Fighter.State);
                sim.Step();
                Assert.Equal(punch, sim.Fighter.State);

                var blend = PoseBlend.From(sim.Fighter, Moves, stance);
                var side = StanceRules.PunchSide(punch, stance);
                Assert.True((side == BodySide.Left ? blend.LeftExtend : blend.RightExtend) > 0);
                Assert.Equal(0, side == BodySide.Left ? blend.RightExtend : blend.LeftExtend);
                Assert.Equal(0, blend.Slip);
            }
        }
    }

    // AC5
    [Fact]
    public void Latest_press_wins_in_the_slot_so_only_the_cross_fires_after_a_jab_then_cross_during_slip_startup()
    {
        var sim = new Sim(Moves);
        var seen = new HashSet<FighterState>();
        var states = Run(sim, new Dictionary<int, FighterInput> { [1] = Slip(FighterState.SlipLeft), [2] = Jab, [3] = Cross }, 60, (_, f) => seen.Add(f.State));

        Assert.Equal(FighterState.Cross, states[10]);
        Assert.Equal(FighterState.SlipLeft, states[9]);
        Assert.DoesNotContain(FighterState.Jab, seen);
    }

    [Fact]
    public void A_slip_press_during_a_slip_never_starts_a_second_slip_from_it()
    {
        var def = Moves.Get(FighterState.SlipLeft);
        foreach (var second in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            // During Startup / Active the slot expires before the first slip is over: nothing else ever starts.
            var sim = new Sim(Moves);
            var seen = new List<(int, FighterState, int)>();
            Run(sim, new Dictionary<int, FighterInput> { [1] = Slip(FighterState.SlipLeft), [2] = Slip(second) }, def.TotalFrames + 20, (t, f) => seen.Add((t, f.State, f.PhaseFrame)));
            foreach (var (t, state, _) in seen)
            {
                Assert.Equal(t <= def.TotalFrames ? FighterState.SlipLeft : FighterState.Idle, state);
            }

            // Pressed on the slip's last tick, it starts on the next (free) tick: inside the buffer window.
            var late = new Sim(Moves);
            var states = Run(late, new Dictionary<int, FighterInput> { [1] = Slip(FighterState.SlipLeft), [def.TotalFrames] = Slip(second) }, def.TotalFrames + 3);
            Assert.Equal(FighterState.SlipLeft, states[def.TotalFrames]);
            Assert.Equal(second, states[def.TotalFrames + 1]);
            Assert.Equal(3, late.Fighter.PhaseFrame); // frame 3 of the new slip two ticks later
        }
    }

    // AC6
    [Fact]
    public void Slip_and_jab_on_the_same_tick_start_the_slip_and_the_jab_is_dropped_not_buffered()
    {
        var sim = new Sim(Moves);
        var seen = new HashSet<FighterState>();
        var presses = new Dictionary<int, FighterInput> { [1] = new FighterInput(SlipLeftPressed: true, JabPressed: true) };

        Run(sim, presses, Moves.Get(FighterState.SlipLeft).TotalFrames + 10, (_, f) => seen.Add(f.State));

        Assert.Contains(FighterState.SlipLeft, seen);
        Assert.DoesNotContain(FighterState.Jab, seen);
    }

    [Fact]
    public void The_same_tick_priority_holds_for_every_combination_of_presses_and_the_losers_are_dropped()
    {
        var order = new[] { FighterState.SlipLeft, FighterState.SlipRight, FighterState.Jab, FighterState.Cross };
        for (var mask = 1; mask < 16; mask++)
        {
            var input = new FighterInput(
                SlipLeftPressed: (mask & 1) != 0,
                SlipRightPressed: (mask & 2) != 0,
                JabPressed: (mask & 4) != 0,
                CrossPressed: (mask & 8) != 0);
            var winner = FighterState.Idle;
            for (var i = 0; i < 4 && winner == FighterState.Idle; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    winner = order[i];
                }
            }

            var sim = new Sim(Moves);
            var seen = new List<FighterState>();
            Run(sim, new Dictionary<int, FighterInput> { [1] = input }, 60, (_, f) =>
            {
                if (seen.Count == 0 || seen[^1] != f.State)
                {
                    seen.Add(f.State);
                }
            });

            Assert.Equal(new[] { winner, FighterState.Idle }, seen);
        }
    }

    // AC7
    [Fact]
    public void A_buffered_punch_keeps_the_body_level_of_its_press_tick()
    {
        // Pressed with L held, L released before it starts: Body.
        var sim = new Sim(Moves);
        sim.Step(Jab);
        sim.Step(Sim.Press(FighterState.Cross, body: true)); // tick 2, buffered
        while (sim.Fighter.State != FighterState.Cross)
        {
            sim.Step(default); // L released
        }

        Assert.Equal(PunchTarget.Body, sim.Fighter.Target);

        // Pressed with L up, L pressed before it starts: Head.
        var other = new Sim(Moves);
        other.Step(Jab);
        other.Step(Cross);
        while (other.Fighter.State != FighterState.Cross)
        {
            other.Step(new FighterInput(BodyHeld: true));
        }

        Assert.Equal(PunchTarget.Head, other.Fighter.Target);
    }

    [Fact]
    public void An_unbuffered_punch_takes_the_body_level_of_the_tick_it_starts()
    {
        var body = new Sim(Moves);
        body.Step(Sim.Press(FighterState.Jab, body: true));
        var head = new Sim(Moves);
        head.Step(Jab);

        Assert.Equal(PunchTarget.Body, body.Fighter.Target);
        Assert.Equal(PunchTarget.Head, head.Fighter.Target);
    }

    [Fact]
    public void Nothing_starts_before_it_is_legal_and_a_press_that_starts_at_once_leaves_nothing_in_the_slot()
    {
        // A cross pressed in the jab Startup is buffered; a fresh, legal jab press on the first Recovery tick starts at once and clears the slot.
        var jab = Moves.Get(FighterState.Jab);
        var firstRecovery = jab.StartupFrames + jab.ActiveFrames + 1;
        var sim = new Sim(Moves);
        var chainAtStart = 0;
        var frameAtStart = 0;
        var states = Run(sim, new Dictionary<int, FighterInput> { [1] = Jab, [3] = Cross, [firstRecovery] = Jab }, 60, (t, f) =>
        {
            if (t == firstRecovery)
            {
                chainAtStart = f.ChainLength;
                frameAtStart = f.PhaseFrame;
            }
        });

        // The fresh jab starts at once (and clears the slot): the buffered cross never fires.
        Assert.Equal(FighterState.Jab, states[firstRecovery]);
        Assert.Equal(2, chainAtStart); // jab then the fresh jab, one chain
        Assert.Equal(1 + Moves.FlowSkipFrames, frameAtStart); // a new Startup, shortened by the flow skip (Double Jab)
        for (var t = firstRecovery; t < states.Count; t++)
        {
            Assert.NotEqual(FighterState.Cross, states[t]);
        }
    }
}
