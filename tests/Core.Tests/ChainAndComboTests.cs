using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 1, Part C: the cancel matrix (AC10), chains and the cap (AC11), the flow skip (AC12), combo names (AC13) and the BodyHeld invariance (AC16).</summary>
public class ChainAndComboTests
{
    private static readonly MoveSet Moves = TestData.Moves();

    /// <summary>The pre-fix step-1 rules (every cancelInto target cancels, no reset): the cap tests of AC11 and AC10 run on this copy.</summary>
    private static readonly MoveSet Old = TestData.MovesEdited(r =>
    {
        r["combo"]!["namedCancelsOnly"] = false;
        r["combo"]!["unnamedResetFrames"] = 0;
    });

    private static readonly FighterState Jab = FighterState.Jab;
    private static readonly FighterState Cross = FighterState.Cross;

    // ---- AC10: the cancel matrix ----

    private static readonly FighterState[] AllMoves = { FighterState.Jab, FighterState.Cross, FighterState.SlipLeft, FighterState.SlipRight };

    /// <summary>
    /// What may start from <paramref name="from"/> (thrown from Idle, so the chain is one punch long) on its cancel ticks. With <c>namedCancelsOnly</c> the
    /// hand rule is cut down to the named follow-ups (playtest fix 1): after a lone jab the jab and the cross, after a lone cross no punch at all.
    /// </summary>
    private static IEnumerable<FighterState> Allowed(FighterState from, bool named) => from switch
    {
        FighterState.Jab => new[] { FighterState.Jab, FighterState.Cross, FighterState.SlipLeft, FighterState.SlipRight },
        FighterState.Cross when named => new[] { FighterState.SlipLeft, FighterState.SlipRight },
        FighterState.Cross => new[] { FighterState.Jab, FighterState.SlipLeft, FighterState.SlipRight },
        _ => new[] { FighterState.Jab, FighterState.Cross },
    };

    /// <summary>Starts <paramref name="from"/> on tick 1 and presses <paramref name="press"/> on <paramref name="tick"/>; returns the state on that tick and its phase.</summary>
    private static (FighterState State, MovePhase Phase, int Frame) PressOnTick(MoveSet moves, FighterState from, FighterState press, int tick)
    {
        var sim = new Sim(moves);
        sim.Step(Sim.Press(from));
        sim.RunTo(tick - 1);
        sim.Step(Sim.Press(press));
        return (sim.Fighter.State, sim.Fighter.Phase, sim.Fighter.PhaseFrame);
    }

    [Theory]
    [InlineData(FighterState.Jab, true)]
    [InlineData(FighterState.Cross, true)]
    [InlineData(FighterState.SlipLeft, true)]
    [InlineData(FighterState.SlipRight, true)]
    [InlineData(FighterState.Jab, false)]
    [InlineData(FighterState.Cross, false)]
    [InlineData(FighterState.SlipLeft, false)]
    [InlineData(FighterState.SlipRight, false)]
    public void Exactly_the_named_matrix_moves_start_on_every_cancel_tick(FighterState from, bool named)
    {
        var moves = named ? Moves : Old;
        var def = moves.Get(from);
        var isSlip = from is FighterState.SlipLeft or FighterState.SlipRight;
        var firstOpen = 1 + def.StartupFrames + (isSlip ? def.PunchCancelFromActiveFrame - 1 : def.ActiveFrames);
        var allowed = Allowed(from, named).ToHashSet();
        for (var tick = 2; tick <= def.TotalFrames; tick++)
        {
            foreach (var press in AllMoves)
            {
                var (state, _, frame) = PressOnTick(moves, from, press, tick);
                var starts = tick >= firstOpen && allowed.Contains(press);
                if (starts)
                {
                    Assert.Equal(press, state);
                    Assert.True(frame >= 1 && frame <= 1 + moves.FlowSkipFrames, $"{from} -> {press} on tick {tick}: first tick must be startup frame 1 or the flow-skip frame");
                }
                else
                {
                    Assert.Equal(from, state); // ignored or buffered, never started now
                }
            }
        }
    }

    [Fact]
    public void After_a_jab_from_idle_the_jab_and_cross_cancel_after_a_cross_from_idle_neither_does()
    {
        var jab = Moves.Get(Jab);
        var cross = Moves.Get(Cross);

        Assert.Equal(Jab, PressOnTick(Moves, Jab, Jab, 1 + jab.StartupFrames + jab.ActiveFrames).State);
        Assert.Equal(Cross, PressOnTick(Moves, Jab, Cross, 1 + jab.StartupFrames + jab.ActiveFrames).State);
        Assert.Equal(Cross, PressOnTick(Moves, Cross, Jab, 1 + cross.StartupFrames + cross.ActiveFrames).State);
        Assert.Equal(MovePhase.Recovery, PressOnTick(Moves, Cross, Cross, 1 + cross.StartupFrames + cross.ActiveFrames).Phase);

        // The pre-fix rule: cross into jab did cancel, cross into cross never did.
        Assert.Equal(Jab, PressOnTick(Old, Cross, Jab, 1 + cross.StartupFrames + cross.ActiveFrames).State);
        Assert.Equal(Cross, PressOnTick(Old, Cross, Cross, 1 + cross.StartupFrames + cross.ActiveFrames).State);
    }

    // ---- AC11: chains and the cap ----

    private static Sim ChainTo(MoveSet moves, params FighterState[] punches)
    {
        var sim = new Sim(moves);
        sim.Step(Sim.Press(punches[0]));
        for (var i = 1; i < punches.Length; i++)
        {
            // Run until the last tick of the previous punch's Active, then press on the next (first Recovery) tick.
            while (!(sim.Fighter.State == punches[i - 1] && sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == moves.Get(punches[i - 1]).ActiveFrames))
            {
                sim.Step();
            }

            sim.Step(Sim.Press(punches[i]));
        }

        return sim;
    }

    [Fact]
    public void Chain_length_counts_cancelled_punches_up_to_the_cap()
    {
        var sim = new Sim(Old);
        sim.Step(Sim.Press(Jab));
        Assert.Equal(1, sim.Fighter.ChainLength);

        var punches = new[] { Jab, Cross, Jab, Cross };
        for (var length = 2; length <= Old.MaxChainLength; length++)
        {
            sim = ChainTo(Old, punches.Take(length).ToArray());
            Assert.Equal(punches[length - 1], sim.Fighter.State);
            Assert.Equal(length, sim.Fighter.ChainLength);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void At_the_cap_a_punch_press_does_not_cancel_and_is_buffered_for_the_free_tick(bool jabsOnly)
    {
        var punches = jabsOnly ? new[] { Jab, Jab, Jab, Jab } : new[] { Jab, Cross, Jab, Cross };
        var last = punches[^1];
        var def = Old.Get(last);
        var sim = ChainTo(Old, punches);
        Assert.Equal(Old.MaxChainLength, sim.Fighter.ChainLength);
        while (!(sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == def.ActiveFrames))
        {
            sim.Step();
        }

        // A jab pressed on the capped punch's first Recovery tick is refused as a cancel; the buffer keeps it only while it is young enough.
        sim.Step(Sim.Press(Jab));
        Assert.Equal(last, sim.Fighter.State);
        Assert.Equal(MovePhase.Recovery, sim.Fighter.Phase);
        Assert.Equal(1, sim.Fighter.PhaseFrame);
        var pressTick = sim.Tick;
        var freeTick = pressTick + def.RecoveryFrames; // the first tick after the punch
        while (sim.Tick < freeTick - 1)
        {
            sim.Step();
            Assert.Equal(last, sim.Fighter.State);
        }

        sim.Step();
        if (freeTick - pressTick <= Old.InputBufferFrames)
        {
            Assert.Equal(Jab, sim.Fighter.State);
            Assert.Equal(1, sim.Fighter.PhaseFrame); // the first punch of a new chain: no flow skip
            Assert.Equal(1, sim.Fighter.ChainLength);
        }
        else
        {
            Assert.Equal(FighterState.Idle, sim.Fighter.State);
        }
    }

    [Fact]
    public void The_shipped_data_lets_a_fifth_press_after_four_jabs_fire_but_not_after_a_four_punch_one_two()
    {
        // Jab recovery <= buffer: a press on its first Recovery tick starts on the free tick. Cross recovery > buffer: the same press expires.
        Assert.True(Old.Get(Jab).RecoveryFrames <= Old.InputBufferFrames);
        Assert.True(Old.Get(Cross).RecoveryFrames > Old.InputBufferFrames);
    }

    [Fact]
    public void A_press_in_the_last_ticks_of_the_capped_punch_starts_on_the_free_tick_as_chain_one()
    {
        var def = Old.Get(Cross);
        var sim = ChainTo(Old, Jab, Cross, Jab, Cross);
        while (!(sim.Fighter.Phase == MovePhase.Recovery && sim.Fighter.PhaseFrame == def.RecoveryFrames - Old.InputBufferFrames))
        {
            sim.Step();
        }

        sim.Step(Sim.Press(Jab)); // exactly bufferFrames ticks before the free tick: the oldest press that still fires
        for (var i = 0; i < Old.InputBufferFrames - 1; i++)
        {
            Assert.Equal(Cross, sim.Fighter.State);
            sim.Step();
        }

        Assert.Equal(Cross, sim.Fighter.State);
        sim.Step();
        Assert.Equal(Jab, sim.Fighter.State);
        Assert.Equal(1, sim.Fighter.PhaseFrame); // a new chain: no flow skip for its first punch
        Assert.Equal(1, sim.Fighter.ChainLength);
    }

    [Fact]
    public void A_slip_press_in_the_capped_punchs_recovery_still_starts_the_slip_and_ends_the_chain()
    {
        var sim = ChainTo(Old, Jab, Cross, Jab, Cross);
        while (!(sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == Old.Get(Cross).ActiveFrames))
        {
            sim.Step();
        }

        sim.Step(Sim.Press(FighterState.SlipRight));

        Assert.Equal(FighterState.SlipRight, sim.Fighter.State);
        Assert.Equal(0, sim.Fighter.ChainLength);
    }

    [Fact]
    public void Every_punch_start_from_idle_guard_or_a_slip_is_a_chain_of_one()
    {
        var idle = new Sim(Moves);
        idle.Step(Sim.Press(Cross));
        Assert.Equal(1, idle.Fighter.ChainLength);

        var guard = new Sim(Moves);
        guard.Step(new FighterInput(GuardHeld: true));
        guard.Step(Sim.Press(Jab, guard: true));
        Assert.Equal(1, guard.Fighter.ChainLength);

        var slip = new Sim(Moves);
        slip.Step(Sim.Press(FighterState.SlipLeft));
        Assert.Equal(0, slip.Fighter.ChainLength);
        slip.Step(Sim.Press(Jab));
        slip.RunTo(10);
        Assert.Equal(Jab, slip.Fighter.State);
        Assert.Equal(1, slip.Fighter.ChainLength);
    }

    // ---- AC12: the flow skip ----

    [Fact]
    public void A_cross_chained_onto_a_jab_skips_startup_frames_and_nothing_else_changes()
    {
        var jab = Moves.Get(Jab);
        var cross = Moves.Get(Cross);
        var chained = Sim.ThrowChain(Moves, (Jab, false), (Cross, false));
        var lone = new Sim(Moves);
        var loneActive = -1;
        lone.Step(Sim.Press(Cross));
        for (var i = 0; i < 40; i++)
        {
            if (lone.Fighter.Phase == MovePhase.Active && loneActive < 0)
            {
                loneActive = lone.Tick;
            }

            lone.Step();
        }

        var crossStart = 1 + jab.StartupFrames + jab.ActiveFrames; // the first Recovery tick of the jab
        Assert.Equal(crossStart + cross.StartupFrames - Moves.FlowSkipFrames, chained.FirstActive[1]);
        Assert.Equal(cross.StartupFrames + 1 - Moves.FlowSkipFrames, chained.FirstActive[1] - crossStart + 1);
        Assert.Equal(loneActive - Moves.FlowSkipFrames, chained.FirstActive[1] - crossStart + 1);

        // Active and Recovery lengths are unchanged.
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(Jab));
        sim.RunTo(crossStart - 1);
        sim.Step(Sim.Press(Cross));
        Assert.Equal(FighterState.Cross, sim.Fighter.State);
        Assert.Equal(MovePhase.Startup, sim.Fighter.Phase);
        Assert.Equal(1 + Moves.FlowSkipFrames, sim.Fighter.PhaseFrame);
        var counts = new Dictionary<MovePhase, int> { [MovePhase.Startup] = 1, [MovePhase.Active] = 0, [MovePhase.Recovery] = 0 };
        while (true)
        {
            sim.Step();
            if (sim.Fighter.State != FighterState.Cross)
            {
                break;
            }

            counts[sim.Fighter.Phase]++;
        }

        Assert.Equal(cross.StartupFrames - Moves.FlowSkipFrames, counts[MovePhase.Startup]);
        Assert.Equal(cross.ActiveFrames, counts[MovePhase.Active]);
        Assert.Equal(cross.RecoveryFrames, counts[MovePhase.Recovery]);
    }

    private static int FirstFrameOfSecondPunch(MoveSet moves, bool firstBody, FighterState first, FighterState second)
    {
        var sim = new Sim(moves);
        sim.Step(Sim.Press(first, firstBody));
        while (!(sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == moves.Get(first).ActiveFrames))
        {
            sim.Step();
        }

        sim.Step(Sim.Press(second));
        Assert.Equal(second, sim.Fighter.State);
        return sim.Fighter.PhaseFrame;
    }

    [Fact]
    public void The_skip_only_applies_when_the_chain_so_far_starts_a_combo_entry_with_its_targets()
    {
        // The cancel rule is switched off here so that every pair cancels: only the flow skip is under test (the named-cancel rule is in NamedOrWaitTests).
        var headOnly = TestData.MovesEdited(r =>
        {
            r["combos"]!["list"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject
            {
                ["name"] = "Head Jab, Cross",
                ["punches"] = new System.Text.Json.Nodes.JsonArray("jab:head", "cross"),
            });
            r["combo"]!["namedCancelsOnly"] = false;
        });

        Assert.Equal(1, FirstFrameOfSecondPunch(headOnly, firstBody: true, Jab, Cross)); // jab to the body: no entry
        Assert.Equal(1 + headOnly.FlowSkipFrames, FirstFrameOfSecondPunch(headOnly, firstBody: false, Jab, Cross));
        Assert.Equal(1, FirstFrameOfSecondPunch(headOnly, firstBody: false, Jab, Jab)); // jab, jab is no entry here
    }

    [Fact]
    public void A_chain_that_matches_no_entry_and_the_first_punch_of_any_chain_never_skip()
    {
        // Cross then jab is no entry in the step-1 list.
        Assert.Equal(1, FirstFrameOfSecondPunch(Old, false, Cross, Jab));

        // The first punch: from idle, from a slip, after a chain ended.
        var idle = new Sim(Moves);
        idle.Step(Sim.Press(Jab));
        Assert.Equal(1, idle.Fighter.PhaseFrame);

        var slip = new Sim(Moves);
        slip.Step(Sim.Press(FighterState.SlipLeft));
        slip.Step(Sim.Press(Cross));
        slip.RunTo(10);
        Assert.Equal(Cross, slip.Fighter.State);
        Assert.Equal(1, slip.Fighter.PhaseFrame);
    }

    // ---- AC13: combo names ----

    private static void AssertNames(IEnumerable<(FighterState, bool)> punches, params string[] expected)
    {
        var (reports, firstActive, _) = Sim.ThrowChain(Moves, punches.ToArray());
        var names = Sim.Names(reports);
        Assert.Equal(expected.Length, names.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], names[i].Name);
            Assert.Contains(names[i].Tick, firstActive); // the first Active tick of a punch, never any other tick
        }
    }

    [Fact]
    public void Every_step_one_entry_is_reported_on_the_first_active_tick_of_its_last_punch()
    {
        AssertNames(new[] { (Jab, false), (Cross, false) }, "One-Two");
        AssertNames(new[] { (Jab, false), (Jab, false) }, "Double Jab");
        AssertNames(new[] { (Jab, false), (Jab, false), (Cross, false) }, "Double Jab", "Double Jab, Cross");
        AssertNames(new[] { (Jab, true), (Cross, false) }, "Body Jab, Cross to the Head");
        AssertNames(new[] { (Jab, false), (Cross, false), (Jab, false) }, "One-Two", "One-Two-Jab");
        AssertNames(new[] { (Jab, false), (Jab, true) }, "Jab to the Head, Jab to the Body");
        AssertNames(new[] { (Jab, true), (Jab, false) }, "Jab to the Body, Jab to the Head");
        AssertNames(new[] { (Jab, false), (Cross, true), (Jab, false) }, "One-Two", "Jab, Cross to the Body, Jab");
    }

    [Fact]
    public void The_most_specific_entry_wins_and_a_body_cross_alone_still_reads_one_two()
    {
        var (reports, _, _) = Sim.ThrowChain(Moves, (Jab, false), (Cross, true));

        Assert.Equal(new[] { "One-Two" }, Sim.Names(reports).Select(n => n.Name));
        var body = Sim.ThrowChain(Moves, (Jab, true), (Cross, false));
        Assert.DoesNotContain(Sim.Names(body.Reports), n => n.Name == "One-Two");
        var twoJabs = Sim.ThrowChain(Moves, (Jab, false), (Jab, true));
        Assert.DoesNotContain(Sim.Names(twoJabs.Reports), n => n.Name == "Double Jab");
    }

    [Fact]
    public void Two_equally_specific_entries_report_the_earlier_one()
    {
        var moves = TestData.MovesWithCombos(("First", new[] { "jab:head", "cross" }), ("Second", new[] { "jab", "cross:head" }));

        var (reports, _, _) = Sim.ThrowChain(moves, (Jab, false), (Cross, false));

        Assert.Equal(new[] { "First" }, Sim.Names(reports).Select(n => n.Name));
    }

    [Fact]
    public void A_missing_punch_still_completes_a_combo_and_reports_no_contact()
    {
        var (reports, _, sim) = Sim.ThrowChain(Moves, (Jab, false), (Cross, false));

        Assert.Equal(new[] { "One-Two" }, Sim.Names(reports).Select(n => n.Name));
        Assert.Equal(ContactKind.None, sim.Fighter.Contact);
        Assert.False(sim.Fighter.PunchInReach);
    }

    [Fact]
    public void A_chain_broken_by_a_slip_or_by_going_idle_matches_again_from_its_next_punch()
    {
        // jab, slip, jab, cross: the second pair is a fresh One-Two.
        var sim = new Sim(Moves);
        var names = new List<string>();
        void Step(FighterInput input)
        {
            sim.Step(input);
            if (sim.Fighter.ComboName is { } n)
            {
                names.Add(n);
            }
        }

        Step(Sim.Press(Jab));
        while (sim.Fighter.Phase != MovePhase.Recovery)
        {
            Step(default);
        }

        Step(Sim.Press(FighterState.SlipLeft)); // jab recovery -> slip: ends the chain
        Step(Sim.Press(Jab));
        while (sim.Fighter.State != Jab)
        {
            Step(default);
        }

        while (!(sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == Moves.Get(Jab).ActiveFrames))
        {
            Step(default);
        }

        Step(Sim.Press(Cross));
        for (var i = 0; i < 40; i++)
        {
            Step(default);
        }

        Assert.Equal(new[] { "One-Two" }, names);

        // jab, idle, cross: no combo, even though the cross follows a jab in time.
        var idle = new Sim(Moves);
        idle.Step(Sim.Press(Jab));
        idle.RunTo(Moves.Get(Jab).TotalFrames + Moves.UnnamedResetFrames + 3); // past the reset: a late cross inside it would still be a One-Two
        Assert.Equal(FighterState.Idle, idle.Fighter.State);
        idle.Step(Sim.Press(Cross));
        for (var i = 0; i < 40; i++)
        {
            idle.Step();
            Assert.Null(idle.Fighter.ComboName);
        }
    }

    // ---- AC16: BodyHeld changes only the target ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void The_body_key_never_changes_the_move_timeline(int seed)
    {
        var rng = new Random(seed);
        var script = new List<FighterInput>();
        var body = false;
        for (var i = 0; i < 4000; i++)
        {
            if (rng.Next(6) == 0)
            {
                body = !body;
            }

            var press = rng.Next(14);
            script.Add(new FighterInput(
                MoveAxis: rng.Next(3) - 1,
                GuardHeld: (i / 90) % 5 == 4,
                JabPressed: press is 0 or 1 or 2,
                CrossPressed: press is 3 or 4,
                SlipLeftPressed: press == 5,
                SlipRightPressed: press == 6,
                BodyHeld: body));
        }

        var scripted = new Sim(Moves);
        var never = new Sim(Moves);
        foreach (var input in script)
        {
            scripted.Step(input);
            never.Step(input with { BodyHeld = false });
            var a = scripted.Fighter;
            var b = never.Fighter;
            Assert.Equal((b.X, b.State, b.Phase, b.PhaseFrame, b.IsBlocking, b.IsEvading, b.ChainLength), (a.X, a.State, a.Phase, a.PhaseFrame, a.IsBlocking, a.IsEvading, a.ChainLength));
        }
    }
}
