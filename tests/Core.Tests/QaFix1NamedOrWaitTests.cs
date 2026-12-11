using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA (issue #27, playtest fix 1, rule C7 "named or wait"): acceptance checks written from the spec's before/after table with the spec's own
/// numbers typed in (jab 5/2/7, cross 7/3/10, skip 1, reset 10, buffer 8), so they stay independent of the formulas in NamedOrWaitTests. They pin the
/// shipped values: if the data is retuned, these fail on purpose and the spec table must be updated with them.
/// </summary>
public class QaFix1NamedOrWaitTests
{
    private const FighterState Jab = FighterState.Jab;
    private const FighterState Cross = FighterState.Cross;

    private sealed record Row(int Tick, FighterState State, MovePhase Phase, int PhaseFrame, int Chain, string? Name, bool Evading, bool Started);

    private static List<Row> Run(MoveSet moves, int ticks, Func<int, FighterInput> script)
    {
        var sim = new Sim(moves);
        var rows = new List<Row>();
        Row? prev = null;
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(script(sim.Tick + 1));
            var f = sim.Fighter;
            var started = MoveSet.IsTimedMove(f.State)
                && (prev is null || prev.State != f.State || (f.Phase == MovePhase.Startup && prev.Phase != MovePhase.Startup));
            prev = new Row(sim.Tick, f.State, f.Phase, f.PhaseFrame, f.ChainLength, f.ComboName, f.IsEvading, started);
            rows.Add(prev);
        }

        return rows;
    }

    private static List<Row> StartRows(List<Row> rows) => rows.Where(r => r.Started).ToList();

    private static Func<int, FighterInput> At(params (int Tick, FighterInput Input)[] presses)
    {
        var map = presses.ToDictionary(p => p.Tick, p => p.Input);
        return t => map.TryGetValue(t, out var input) ? input : default;
    }

    private static FighterInput P(FighterState move, bool body = false, bool guard = false) => Sim.Press(move, body, guard);

    private static MoveSet Old() => TestData.MovesEdited(r =>
    {
        r["combo"]!["namedCancelsOnly"] = false;
        r["combo"]!["unnamedResetFrames"] = 0;
    });

    [Fact]
    public void Shipped_numbers_are_the_ones_the_spec_table_is_written_for()
    {
        var m = TestData.Moves();
        Assert.Equal((5, 2, 7), (m.Get(Jab).StartupFrames, m.Get(Jab).ActiveFrames, m.Get(Jab).RecoveryFrames));
        Assert.Equal((7, 3, 10), (m.Get(Cross).StartupFrames, m.Get(Cross).ActiveFrames, m.Get(Cross).RecoveryFrames));
        Assert.Equal((1, 8, 10, true, 4), (m.FlowSkipFrames, m.InputBufferFrames, m.UnnamedResetFrames, m.NamedCancelsOnly, m.MaxChainLength));
    }

    [Fact]
    public void The_five_mashes_of_the_spec_table_with_every_press_pressed_on_every_tick()
    {
        var m = TestData.Moves();

        // K only: a cross every 30 ticks, never faster.
        var k = StartRows(Run(m, 200, _ => P(Cross)));
        Assert.Equal(new[] { 1, 31, 61, 91, 121, 151 }, k.Select(r => r.Tick).Take(6));
        Assert.All(k, r => Assert.Equal((Cross, 1, 1), (r.State, r.PhaseFrame, r.Chain)));

        // J only: jab, jab (gap 7), pause, jab, jab; the third jab is 23 after the second.
        var j = StartRows(Run(m, 200, _ => P(Jab)));
        Assert.Equal(new[] { 1, 8, 31, 38, 61, 68 }, j.Select(r => r.Tick).Take(6));
        Assert.Equal(new[] { 1, 2, 1, 2, 1, 2 }, j.Select(r => r.Chain).Take(6));
        Assert.Equal(new[] { 1, 2, 1, 2, 1, 2 }, j.Select(r => r.PhaseFrame).Take(6));

        // J,K,J,K alternating (J on odd ticks): One-Two-Jab then the fourth punch (a cross) on tick 40 as a first punch.
        var jk = StartRows(Run(m, 200, t => t % 2 == 1 ? P(Jab) : P(Cross)));
        Assert.Equal(new[] { 1, 8, 17, 40 }, jk.Select(r => r.Tick).Take(4));
        Assert.Equal(new[] { Jab, Cross, Jab, Cross }, jk.Select(r => r.State).Take(4));
        Assert.Equal(new[] { 1, 2, 3, 1 }, jk.Select(r => r.Chain).Take(4));
        Assert.Equal(new[] { 1, 2, 2, 1 }, jk.Select(r => r.PhaseFrame).Take(4));

        // K then J as fast as possible: the jab waits for the whole cross (20) + the reset (10).
        var kj = StartRows(Run(m, 100, t => t == 1 ? P(Cross) : P(Jab)));
        Assert.Equal(new[] { 1, 31 }, kj.Select(r => r.Tick).Take(2));
        Assert.Equal((Jab, 1, 1), (kj[1].State, kj[1].PhaseFrame, kj[1].Chain));

        // The string over at tick 59 (spec table): the fourth punch started on 40 and is a cross of 20 ticks.
        var last = Run(m, 65, t => t % 2 == 1 ? P(Jab) : P(Cross));
        Assert.Equal(59, last.Last(r => r.State == Cross && r.Tick >= 40).Tick);
    }

    [Fact]
    public void Named_combos_keep_their_pre_fix_ticks_One_Two_Double_Jab_JJK_One_Two_Jab()
    {
        var m = TestData.Moves();
        var press = new Func<FighterState[], int[], List<Row>>((punches, ticks) =>
            Run(m, 60, At(punches.Select((p, i) => (ticks[i], P(p))).ToArray())));

        var oneTwo = press(new[] { Jab, Cross }, new[] { 1, 8 });
        Assert.Equal(new[] { 1, 8 }, StartRows(oneTwo).Select(r => r.Tick));
        Assert.Equal(2, StartRows(oneTwo)[1].PhaseFrame);
        Assert.Equal(26, oneTwo.Last(r => r.State == Cross).Tick);
        var named = oneTwo.First(r => r.Name != null);
        Assert.Equal(("One-Two", 14), (named.Name!, named.Tick)); // first Active tick of the cross started on tick 8 at frame 2

        var doubleJab = press(new[] { Jab, Jab }, new[] { 1, 8 });
        Assert.Equal(new[] { 1, 8 }, StartRows(doubleJab).Select(r => r.Tick));
        Assert.Equal("Double Jab", doubleJab.First(r => r.Name != null).Name);

        var jjk = press(new[] { Jab, Jab, Cross }, new[] { 1, 8, 14 });
        Assert.Equal(new[] { 1, 8, 14 }, StartRows(jjk).Select(r => r.Tick));
        Assert.Equal(new[] { "Double Jab", "Double Jab, Cross" }, jjk.Where(r => r.Name != null).Select(r => r.Name!));

        var jkj = press(new[] { Jab, Cross, Jab }, new[] { 1, 8, 17 });
        Assert.Equal(new[] { 1, 8, 17 }, StartRows(jkj).Select(r => r.Tick));
        Assert.Equal(29, jkj.Last(r => r.State == Jab).Tick);
        Assert.Equal(new[] { "One-Two", "One-Two-Jab" }, jkj.Where(r => r.Name != null).Select(r => r.Name!));
    }

    [Fact]
    public void A_late_named_follow_up_inside_the_ten_tick_reset_is_still_a_flow_punch_and_the_eleventh_is_not()
    {
        var m = TestData.Moves();

        // Jab on tick 1 is played to tick 14; the reset covers 15 to 24; 25 is the first free tick.
        for (var t = 15; t <= 26; t++)
        {
            var rows = Run(m, t + 40, At((1, P(Jab)), (t, P(Cross))));
            var cross = Assert.Single(rows, r => r.Started && r.State == Cross);
            Assert.Equal(t, cross.Tick);
            if (t <= 24)
            {
                Assert.Equal((2, 2), (cross.PhaseFrame, cross.Chain));
                Assert.Contains(rows, r => r.Name == "One-Two");
            }
            else
            {
                Assert.Equal((1, 1), (cross.PhaseFrame, cross.Chain));
                Assert.DoesNotContain(rows, r => r.Name != null);
            }
        }
    }

    [Fact]
    public void A_press_during_the_reset_starts_on_tick_31_when_made_on_tick_23_or_later_and_expires_before()
    {
        var m = TestData.Moves();
        for (var t = 2; t <= 32; t++)
        {
            foreach (var press in new[] { Cross, Jab })
            {
                var rows = Run(m, 90, At((1, P(Cross)), (t, P(press))));
                var later = rows.Where(r => r.Started && r.Tick > 1).Select(r => r.Tick).ToList();
                var expected = t is >= 23 and <= 31 ? new List<int> { Math.Max(t, 31) } : t == 32 ? new List<int> { 32 } : new List<int>();
                Assert.True(expected.SequenceEqual(later), $"cross, then {press} on tick {t}: got [{string.Join(",", later)}]");
            }
        }
    }

    [Theory]
    [InlineData(FighterState.SlipLeft)]
    [InlineData(FighterState.SlipRight)]
    public void A_slip_in_the_reset_clears_it_and_the_counter_is_on_slip_tick_10_as_from_a_cold_start(FighterState slip)
    {
        var m = TestData.Moves();
        foreach (var prior in new[] { Jab, Cross })
        {
            var total = prior == Jab ? 14 : 20;
            for (var d = 1; d <= 10; d++)
            {
                var s = total + d;
                var rows = Run(m, s + 50, At((1, P(prior)), (s, P(slip)), (s + 1, P(Cross))));
                var counter = Assert.Single(rows, r => r.Started && r.State == Cross && r.Tick > s);
                Assert.Equal(s + 9, counter.Tick); // slip tick 10
                Assert.Equal((1, 1), (counter.PhaseFrame, counter.Chain));
                Assert.False(counter.Evading);
            }

            // Cold start for comparison.
            var cold = Run(m, 60, At((1, P(slip)), (2, P(Cross))));
            Assert.Equal(10, Assert.Single(cold, r => r.Started && r.State == Cross).Tick);
        }
    }

    [Fact]
    public void A_punch_cancelled_into_a_slip_leaves_no_reset_and_a_slip_end_leaves_none_either()
    {
        var m = TestData.Moves();

        // Jab, slip cancels its first Recovery tick (8). The slip lasts 24 ticks (8..31). A jab pressed on 32 starts at once.
        var rows = Run(m, 60, At((1, P(Jab)), (8, P(FighterState.SlipLeft)), (32, P(Jab))));
        Assert.Equal(new[] { 32 }, rows.Where(r => r.Started && r.State == Jab && r.Tick > 1).Select(r => r.Tick));

        // A slip played to its end: no reset either.
        var plain = Run(m, 60, At((1, P(FighterState.SlipRight)), (25, P(Cross))));
        Assert.Equal(new[] { 25 }, plain.Where(r => r.Started && r.State == Cross).Select(r => r.Tick));
    }

    [Fact]
    public void Punch_from_guard_and_a_fresh_fighter_start_on_the_press_tick()
    {
        var m = TestData.Moves();
        var held = new FighterInput(GuardHeld: true);
        var rows = Run(m, 40, t => t == 1 ? held : t == 5 ? P(Jab, guard: true) : held);
        Assert.Equal(new[] { 5 }, StartRows(rows).Select(r => r.Tick));
        Assert.Equal((Jab, 1), (rows[4].State, rows[4].PhaseFrame));

        var same = Run(m, 10, t => t == 1 ? P(Cross, guard: true) : default);
        Assert.Equal(new[] { 1 }, StartRows(same).Select(r => r.Tick));
    }

    [Fact]
    public void Guard_held_after_a_punch_changes_nothing_unnamed_waits_named_starts()
    {
        var m = TestData.Moves();
        var held = new FighterInput(GuardHeld: true);

        // Cross from guard on tick 1, J pressed on tick 25 (guard held throughout): waits to tick 31.
        var rows = Run(m, 80, t => t == 1 ? P(Cross, guard: true) : t == 25 ? P(Jab, guard: true) : held);
        Assert.Equal(new[] { 1, 31 }, StartRows(rows).Select(r => r.Tick));

        // Jab from guard on 1, cross on 20 (inside the reset): flow punch at once.
        var named = Run(m, 80, t => t == 1 ? P(Jab, guard: true) : t == 20 ? P(Cross, guard: true) : held);
        var cross = Assert.Single(named, r => r.Started && r.State == Cross);
        Assert.Equal((20, 2, 2), (cross.Tick, cross.PhaseFrame, cross.Chain));
    }

    [Fact]
    public void Southpaw_stance_data_changes_no_tick_of_the_move_rules()
    {
        var orthodox = TestData.Moves();
        var southpaw = TestData.MovesEdited(r => r["stance"]!["default"] = "southpaw");
        for (var seed = 0; seed < 40; seed++)
        {
            var rng = new Random(seed);
            var inputs = new List<FighterInput>();
            for (var t = 0; t < 300; t++)
            {
                var roll = rng.Next(10);
                inputs.Add(roll switch
                {
                    0 => P(Jab, rng.Next(2) == 0),
                    1 => P(Cross, rng.Next(2) == 0),
                    2 => P(FighterState.SlipLeft),
                    3 => P(FighterState.SlipRight),
                    _ => default,
                });
            }

            var a = Run(orthodox, 300, t => inputs[t - 1]);
            var b = Run(southpaw, 300, t => inputs[t - 1]);
            Assert.Equal(a, b);
        }
    }

    [Fact]
    public void Body_key_decides_a_named_cancel_by_the_target_of_the_press_tick_even_when_buffered_or_late()
    {
        // Entry "jab, cross:body": the cross is named only with L held on its press tick.
        var m = TestData.MovesWithCombos(("Jab, Body Cross", new[] { "jab", "cross:body" }));

        // Pressed on tick 3 (still in the jab's startup, so buffered) with L held, L released at once: starts on the first Recovery tick (8) as a flow punch.
        var held = Run(m, 40, At((1, P(Jab)), (3, P(Cross, body: true))));
        var cross = Assert.Single(held, r => r.Started && r.State == Cross);
        Assert.Equal((8, 2, 2), (cross.Tick, cross.PhaseFrame, cross.Chain));

        // Pressed with L not held: not named, so it waits for tick 25; pressed on 3 it has expired by then (3 + 8 < 25): nothing starts.
        var head = Run(m, 60, At((1, P(Jab)), (3, P(Cross))));
        Assert.DoesNotContain(head, r => r.Started && r.State == Cross);

        // Pressed with L not held on tick 20: starts on tick 25 as a first punch (chain 1, no skip).
        var wait = Run(m, 60, At((1, P(Jab)), (20, P(Cross))));
        var late = Assert.Single(wait, r => r.Started && r.State == Cross);
        Assert.Equal((25, 1, 1), (late.Tick, late.PhaseFrame, late.Chain));

        // Inside the reset: with L held it starts at once and is a flow punch; without L it waits.
        var inReset = Run(m, 60, At((1, P(Jab)), (16, P(Cross, body: true))));
        var named = Assert.Single(inReset, r => r.Started && r.State == Cross);
        Assert.Equal((16, 2, 2), (named.Tick, named.PhaseFrame, named.Chain));
        var inResetHead = Run(m, 60, At((1, P(Jab)), (20, P(Cross))));
        Assert.Equal(25, Assert.Single(inResetHead, r => r.Started && r.State == Cross).Tick);
    }

    [Fact]
    public void The_shipped_list_names_the_same_chain_whatever_L_does_so_the_target_only_changes_the_name()
    {
        var m = TestData.Moves();

        // J(L), K: "Body Jab, Cross to the Head". J(L), K(L): the cross is a flow punch too, named "One-Two".
        var head = Run(m, 40, At((1, P(Jab, body: true)), (8, P(Cross))));
        Assert.Equal("Body Jab, Cross to the Head", head.First(r => r.Name != null).Name);
        var body = Run(m, 40, At((1, P(Jab, body: true)), (8, P(Cross, body: true))));
        Assert.Equal("One-Two", body.First(r => r.Name != null).Name);
        Assert.Equal(StartRows(head).Select(r => (r.Tick, r.PhaseFrame, r.Chain)), StartRows(body).Select(r => (r.Tick, r.PhaseFrame, r.Chain)));
    }

    [Fact]
    public void The_two_switches_work_independently_of_each_other()
    {
        MoveSet Edit(bool named, int reset) => TestData.MovesEdited(r =>
        {
            r["combo"]!["namedCancelsOnly"] = named;
            r["combo"]!["unnamedResetFrames"] = reset;
        });

        // Both off = the pre-fix rules: K,K gap 20; K,J jab on the cross's first Recovery tick (tick 11); J,J,J third jab on tick 14.
        var off = Old();
        Assert.Equal(new[] { 1, 21, 41 }, StartRows(Run(off, 100, _ => P(Cross))).Select(r => r.Tick).Take(3));
        var kjOld = StartRows(Run(off, 60, t => t == 1 ? P(Cross) : P(Jab)));
        Assert.Equal(new[] { 1, 11 }, kjOld.Select(r => r.Tick).Take(2));
        Assert.Equal(new[] { 1, 8, 14 }, StartRows(Run(off, 60, _ => P(Jab))).Select(r => r.Tick).Take(3));

        // Named only, no reset: the unnamed press waits for the whole punch (first free tick 21), no extra reset.
        var namedNoReset = Edit(true, 0);
        Assert.Equal(new[] { 1, 21 }, StartRows(Run(namedNoReset, 60, _ => P(Cross))).Select(r => r.Tick).Take(2));
        Assert.Equal(new[] { 1, 21 }, StartRows(Run(namedNoReset, 60, t => t == 1 ? P(Cross) : P(Jab))).Select(r => r.Tick).Take(2));

        // Reset only: the cross does not cancel into a jab by rule but the pre-fix cancel rule allows it (jab at 11), the double cross waits 30.
        var resetOnly = Edit(false, 10);
        Assert.Equal(new[] { 1, 31 }, StartRows(Run(resetOnly, 80, _ => P(Cross))).Select(r => r.Tick).Take(2));
        Assert.Equal(new[] { 1, 11 }, StartRows(Run(resetOnly, 60, t => t == 1 ? P(Cross) : P(Jab))).Select(r => r.Tick).Take(2));
    }

    [Fact]
    public void Hook_and_uppercut_data_stays_inert_in_the_shipped_files()
    {
        var m = TestData.Moves();
        var rng = new Random(99);
        var seen = new HashSet<FighterState>();
        var roster = TestData.Roster();
        var fighter = new PlayerFighter(m, roster.PlayerX, roster.OpponentX);
        for (var t = 0; t < 60_000; t++)
        {
            var roll = rng.Next(12);
            var input = roll switch
            {
                0 => P(Jab, rng.Next(2) == 0),
                1 => P(Cross, rng.Next(2) == 0),
                2 => P(FighterState.SlipLeft),
                3 => P(FighterState.SlipRight),
                _ => default,
            };
            fighter.Tick(input);
            seen.Add(fighter.State);
        }

        Assert.DoesNotContain(seen, s => s.ToString().Contains("Hook") || s.ToString().Contains("Uppercut"));
    }

    [Fact]
    public void A_new_game_after_a_punch_starts_with_no_reset()
    {
        var m = TestData.Moves();
        var roster = TestData.Roster();
        var first = new PlayerFighter(m, roster.PlayerX, roster.OpponentX);
        first.Tick(P(Cross));
        for (var i = 0; i < 19; i++)
        {
            first.Tick(default);
        }

        // A new PlayerFighter is what New Game and Escape construct: a press on its first tick starts at once.
        var fresh = new PlayerFighter(m, roster.PlayerX, roster.OpponentX);
        fresh.Tick(P(Cross));
        Assert.Equal((Cross, 1), (fresh.State, fresh.PhaseFrame));
    }
}
