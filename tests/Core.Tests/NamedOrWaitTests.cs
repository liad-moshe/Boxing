using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #27, playtest fix 1 (PR #28), rule C7 "named or wait": AC1 (the two new keys), AC40 (switched-off equivalence, named pairs untouched), AC41 (unnamed
/// follow-ups wait for the reset), AC42 (mashing), AC43 (named timings), AC44 (grace window), AC45 (slip, guard, new fighter) and AC46 (slip counter).
/// Every number is derived from the shipped data.
/// </summary>
public class NamedOrWaitTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterState Jab = FighterState.Jab;
    private static readonly FighterState Cross = FighterState.Cross;
    private static readonly int R = Moves.UnnamedResetFrames;
    private static readonly int B = Moves.InputBufferFrames;
    private static readonly int Skip = Moves.FlowSkipFrames;

    private readonly ITestOutputHelper _output;

    public NamedOrWaitTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>The pre-fix step-1 rules: every cancelInto target cancels, no reset.</summary>
    private static MoveSet OldRules() => TestData.MovesEdited(r =>
    {
        r["combo"]!["namedCancelsOnly"] = false;
        r["combo"]!["unnamedResetFrames"] = 0;
    });

    private static int Total(FighterState move) => Moves.Get(move).TotalFrames;

    /// <summary>One tick of a scripted run.</summary>
    private sealed record Row(int Tick, FighterState State, MovePhase Phase, int PhaseFrame, int Chain, bool Evading, string? Name, bool Started);

    private static List<Row> Run(MoveSet moves, int ticks, Func<int, FighterInput> script)
    {
        var sim = new Sim(moves);
        var rows = new List<Row>();
        Row? prev = null;
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(script(sim.Tick + 1));
            var f = sim.Fighter;
            var started = f.State != FighterState.Idle && MoveSet.IsTimedMove(f.State)
                && (prev is null || prev.State != f.State || (f.Phase == MovePhase.Startup && prev.Phase != MovePhase.Startup));
            prev = new Row(sim.Tick, f.State, f.Phase, f.PhaseFrame, f.ChainLength, f.IsEvading, f.ComboName, started);
            rows.Add(prev);
        }

        return rows;
    }

    private static List<int> Starts(List<Row> rows, FighterState move) =>
        rows.Where(r => r.Started && r.State == move).Select(r => r.Tick).ToList();

    private static Func<int, FighterInput> Presses(Dictionary<int, FighterInput> at) => t => at.TryGetValue(t, out var input) ? input : default;

    /// <summary>
    /// A prefix chain thrown as fast as allowed: the first punch on tick 1, each next on the first Recovery tick of the one before. Returns the script,
    /// the start tick of the last punch and the last tick it plays (played length = total minus the flow skip of a chained punch).
    /// </summary>
    private static (Dictionary<int, FighterInput> Script, int LastStart, int LastTick) Prefix(MoveSet moves, params FighterState[] punches)
    {
        var script = new Dictionary<int, FighterInput> { [1] = Sim.Press(punches[0]) };
        var start = 1;
        var skip = 0;
        for (var i = 1; i < punches.Length; i++)
        {
            start = Sim.FirstRecoveryTick(moves, punches[i - 1], start, skip);
            script[start] = Sim.Press(punches[i]);
            skip = moves.FlowSkipFrames;
        }

        return (script, start, start + moves.Get(punches[^1]).TotalFrames - skip - 1);
    }

    // ---- AC1: the two data keys ----

    [Fact]
    public void Shipped_file_yields_the_two_new_keys()
    {
        Assert.True(Moves.NamedCancelsOnly);
        Assert.Equal(10, Moves.UnnamedResetFrames);
    }

    public static IEnumerable<object[]> BadKeys()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        yield return Case("namedCancelsOnly", r => r["combo"]!.AsObject().Remove("namedCancelsOnly"));
        yield return Case("namedCancelsOnly", r => r["combo"]!["namedCancelsOnly"] = "true");
        yield return Case("namedCancelsOnly", r => r["combo"]!["namedCancelsOnly"] = 1);
        yield return Case("unnamedResetFrames", r => r["combo"]!.AsObject().Remove("unnamedResetFrames"));
        yield return Case("unnamedResetFrames", r => r["combo"]!["unnamedResetFrames"] = -1);
        yield return Case("unnamedResetFrames", r => r["combo"]!["unnamedResetFrames"] = 31);
        yield return Case("unnamedResetFrames", r => r["combo"]!["unnamedResetFrames"] = 10.5);
        yield return Case("unnamedResetFrames", r => r["combo"]!["unnamedResetFrames"] = "10");
    }

    [Theory]
    [MemberData(nameof(BadKeys))]
    public void A_bad_copy_throws_naming_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<MoveDataException>(() => TestData.MovesEdited(edit));

        Assert.Contains(key, ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    public void The_reset_accepts_its_range_limits(int frames)
    {
        Assert.Equal(frames, TestData.MovesEdited(r => r["combo"]!["unnamedResetFrames"] = frames).UnnamedResetFrames);
    }

    // ---- AC40: switched off = the pre-fix rules; named pairs untouched ----

    [Fact]
    public void Switched_off_a_mashed_cross_follows_the_cross_and_a_mashed_jab_cancels_it_as_before()
    {
        var old = OldRules();
        var cross = old.Get(Cross);

        var k = Run(old, 120, t => t == 1 || t > 1 ? Sim.Press(Cross) : default);
        Assert.Equal(new[] { 1, 1 + cross.TotalFrames, 1 + 2 * cross.TotalFrames }, Starts(k, Cross).Take(3));

        var j = Run(old, 60, t => t == 1 ? Sim.Press(Cross) : Sim.Press(Jab));
        Assert.Equal(new[] { Sim.FirstRecoveryTick(old, Cross, 1) }, Starts(j, Jab).Take(1));
    }

    public static IEnumerable<object[]> NamedChains()
    {
        yield return new object[] { new[] { (Jab, false), (Cross, false) } };
        yield return new object[] { new[] { (Jab, false), (Jab, false) } };
        yield return new object[] { new[] { (Jab, false), (Jab, false), (Cross, false) } };
        yield return new object[] { new[] { (Jab, true), (Cross, false) } };
        yield return new object[] { new[] { (Jab, false), (Cross, false), (Jab, false) } };
        yield return new object[] { new[] { (Jab, false), (Jab, true) } };
        yield return new object[] { new[] { (Jab, true), (Jab, false) } };
        yield return new object[] { new[] { (Jab, false), (Cross, true), (Jab, false) } };
    }

    [Theory]
    [MemberData(nameof(NamedChains))]
    public void Every_named_chain_is_tick_for_tick_what_the_switched_off_rules_give(IEnumerable<(FighterState, bool)> chain)
    {
        var punches = chain.ToArray();
        var shipped = Sim.ThrowChain(Moves, punches);
        var old = Sim.ThrowChain(OldRules(), punches);

        Assert.Equal(old.Reports, shipped.Reports);
        Assert.Equal(old.FirstActive, shipped.FirstActive);
        Assert.Equal(
            (old.Sim.Fighter.State, old.Sim.Fighter.Phase, old.Sim.Fighter.PhaseFrame, old.Sim.Fighter.ChainLength),
            (shipped.Sim.Fighter.State, shipped.Sim.Fighter.Phase, shipped.Sim.Fighter.PhaseFrame, shipped.Sim.Fighter.ChainLength));
    }

    // ---- AC41: an unnamed follow-up waits for the whole punch plus the reset ----

    public static IEnumerable<object[]> UnnamedCases()
    {
        yield return new object[] { new[] { Cross }, Cross };
        yield return new object[] { new[] { Cross }, Jab };
        yield return new object[] { new[] { Jab, Jab }, Jab };
        yield return new object[] { new[] { Jab, Cross, Jab }, Cross };
    }

    [Theory]
    [MemberData(nameof(UnnamedCases))]
    public void An_unnamed_press_starts_on_the_first_free_tick_when_it_is_young_enough_else_never(FighterState[] prefix, FighterState press)
    {
        var (script, lastStart, lastTick) = Prefix(Moves, prefix);
        var free = lastTick + R + 1; // F
        for (var t = lastStart + 1; t <= lastTick + R; t++)
        {
            var at = new Dictionary<int, FighterInput>(script) { [t] = Sim.Press(press) };
            var rows = Run(Moves, free + 60, Presses(at));
            var started = rows.Where(r => r.Started && r.Tick > lastStart).ToList();
            if (free - t <= B)
            {
                var only = Assert.Single(started);
                Assert.Equal(free, only.Tick);
                Assert.Equal(press, only.State);
                Assert.Equal(1, only.PhaseFrame);
                Assert.Equal(1, only.Chain);
            }
            else
            {
                Assert.Empty(started);
            }
        }
    }

    [Fact]
    public void With_the_shipped_numbers_a_cross_then_a_cross_or_jab_starts_on_tick_31_for_presses_from_tick_23()
    {
        Assert.Equal((20, 10, 8), (Total(Cross), R, B)); // the numbers the spec's sentence is written for
        foreach (var press in new[] { Cross, Jab })
        {
            for (var t = 2; t <= 30; t++)
            {
                var rows = Run(Moves, 80, tick => tick == 1 ? Sim.Press(Cross) : tick == t ? Sim.Press(press) : default);
                var second = rows.Where(r => r.Started && r.Tick > 1).Select(r => r.Tick).ToList();
                Assert.Equal(t >= 23 ? new List<int> { 31 } : new List<int>(), second);
            }
        }
    }

    // ---- AC42: a masher ----

    [Fact]
    public void Mashing_the_cross_key_throws_a_cross_every_total_plus_reset_ticks()
    {
        var rows = Run(Moves, 200, _ => Sim.Press(Cross));
        var period = Total(Cross) + R;

        Assert.Equal(Enumerable.Range(0, 6).Select(i => 1 + i * period), Starts(rows, Cross).Take(6));
        Assert.Empty(Starts(rows, Jab));
    }

    [Fact]
    public void Mashing_the_jab_key_throws_jab_jab_pause_jab_jab()
    {
        var rows = Run(Moves, 200, _ => Sim.Press(Jab));
        var second = Sim.FirstRecoveryTick(Moves, Jab, 1);
        var gap = Total(Jab) - Skip + R;
        var expected = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var start = 1 + i * (second - 1 + gap);
            expected.Add(start);
            expected.Add(start + second - 1);
        }

        Assert.Equal(expected, Starts(rows, Jab).Take(6));
        Assert.Equal(new[] { 1, 2, 1, 2, 1, 2 }, rows.Where(r => r.Started).Take(6).Select(r => r.Chain));
    }

    [Fact]
    public void Alternating_jab_and_cross_throws_one_two_jab_then_a_pause_and_a_new_string()
    {
        var rows = Run(Moves, 160, t => t % 2 == 1 ? Sim.Press(Jab) : Sim.Press(Cross));
        var started = rows.Where(r => r.Started).Take(5).ToList();
        var two = Sim.FirstRecoveryTick(Moves, Jab, 1);
        var three = Sim.FirstRecoveryTick(Moves, Cross, two, Skip);
        var thirdLast = three + Total(Jab) - Skip - 1;
        var free = thirdLast + R + 1;

        // The mashed presses land on the parity of the tick, so the string is J (tick 1), K (even tick), J (odd tick), then the pause.
        Assert.Equal(new[] { 1, two, three }, started.Take(3).Select(r => r.Tick));
        Assert.Equal(new[] { Jab, Cross, Jab }, started.Take(3).Select(r => r.State));
        Assert.Equal(new[] { 1, 2, 3 }, started.Take(3).Select(r => r.Chain));
        Assert.Equal(free, started[3].Tick);
        Assert.Equal(1, started[3].Chain);
        Assert.Equal(1, started[3].PhaseFrame);
        Assert.Equal(40, free); // the spec's table: the fourth punch starts on tick 40
    }

    [Fact]
    public void No_two_crosses_and_no_cross_then_unnamed_jab_start_closer_than_total_plus_reset_in_a_random_mash()
    {
        foreach (var seed in new[] { 1, 2, 3, 4, 5, 6 })
        {
            var rng = new Random(seed);
            var script = new Dictionary<int, FighterInput>();
            for (var t = 1; t <= 3000; t++)
            {
                var roll = rng.Next(4);
                if (roll == 1)
                {
                    script[t] = Sim.Press(Jab, body: rng.Next(2) == 0);
                }
                else if (roll == 2)
                {
                    script[t] = Sim.Press(Cross, body: rng.Next(2) == 0);
                }
            }

            var rows = Run(Moves, 3000, Presses(script));
            var starts = rows.Where(r => r.Started).ToList();
            for (var i = 1; i < starts.Count; i++)
            {
                var prev = starts[i - 1];
                var now = starts[i];
                if (now.State is FighterState.SlipLeft or FighterState.SlipRight || prev.State is FighterState.SlipLeft or FighterState.SlipRight)
                {
                    continue;
                }

                if (now.Chain >= 2)
                {
                    Assert.Equal(1 + Skip, now.PhaseFrame); // every cancel is a named follow-up, so a flow punch
                }
                else
                {
                    // A new chain: the previous punch played all its ticks (minus the skip of a chained one) and the reset passed.
                    var played = Total(prev.State) - (prev.PhaseFrame - 1);
                    Assert.True(now.Tick - prev.Tick >= played + R, $"seed {seed}: {prev.State} at {prev.Tick}, {now.State} at {now.Tick}");
                }
            }
        }
    }

    // ---- AC43: named chains keep their pre-fix timing ----

    [Fact]
    public void Named_chains_keep_their_timing_and_names()
    {
        var jabRecovery = Sim.FirstRecoveryTick(Moves, Jab, 1);
        var crossAfterJab = jabRecovery; // J, K: the cross starts on the jab's first Recovery tick
        var oneTwo = Run(Moves, 60, Presses(Prefix(Moves, Jab, Cross).Script));
        Assert.Equal(new[] { 1, crossAfterJab }, oneTwo.Where(r => r.Started).Select(r => r.Tick));
        Assert.Equal(1 + Skip, oneTwo.First(r => r.State == Cross).PhaseFrame);
        Assert.Equal(26, oneTwo.Last(r => r.State == Cross).Tick); // the whole chain is done in 26 ticks

        var doubleJab = Run(Moves, 60, Presses(Prefix(Moves, Jab, Jab).Script));
        Assert.Equal(new[] { 1, jabRecovery }, Starts(doubleJab, Jab));

        var jjk = Prefix(Moves, Jab, Jab, Cross);
        Assert.Equal(new[] { 1, jabRecovery, jjk.LastStart }, jjk.Script.Keys.OrderBy(k => k));
        Assert.Equal(new[] { 7, 6 }, new[] { jabRecovery - 1, jjk.LastStart - jabRecovery });

        var jkj = Prefix(Moves, Jab, Cross, Jab);
        Assert.Equal(new[] { 7, 9 }, new[] { jabRecovery - 1, jkj.LastStart - jabRecovery });
        var jkjRows = Run(Moves, 60, Presses(jkj.Script));
        Assert.Equal(29, jkjRows.Last(r => r.State == Jab).Tick); // the whole chain is done in 29 ticks
        Assert.Equal(new[] { 1, jabRecovery, jkj.LastStart }, jkjRows.Where(r => r.Started).Select(r => r.Tick));
        Assert.Equal(new[] { "One-Two", "One-Two-Jab" }, jkjRows.Where(r => r.Name is not null).Select(r => r.Name!));
    }

    // ---- AC44: the grace window ----

    [Fact]
    public void A_named_follow_up_during_the_reset_starts_at_once_as_a_flow_punch_and_after_it_as_a_first_punch()
    {
        var jabLast = Total(Jab);
        for (var t = jabLast + 1; t <= jabLast + R + 3; t++)
        {
            var rows = Run(Moves, t + 60, tick => tick == 1 ? Sim.Press(Jab) : tick == t ? Sim.Press(Cross) : default);
            var start = Assert.Single(rows, r => r.Started && r.State == Cross);
            if (t <= jabLast + R)
            {
                Assert.Equal(t, start.Tick);
                Assert.Equal(1 + Skip, start.PhaseFrame);
                Assert.Equal(2, start.Chain);
                Assert.Contains(rows, r => r.Name == "One-Two");
            }
            else
            {
                Assert.Equal(t, start.Tick);
                Assert.Equal(1, start.PhaseFrame);
                Assert.Equal(1, start.Chain);
                Assert.DoesNotContain(rows, r => r.Name is not null);
            }
        }
    }

    [Fact]
    public void A_named_jab_after_a_jab_in_the_reset_is_a_double_jab_and_a_late_jab_cross_jab_is_still_one_two_jab()
    {
        var jabLast = Total(Jab);
        var late = Run(Moves, 80, tick => tick == 1 ? Sim.Press(Jab) : tick == jabLast + 3 ? Sim.Press(Jab) : default);
        Assert.Contains(late, r => r.Name == "Double Jab");

        var (script, _, lastTick) = Prefix(Moves, Jab, Cross);
        script[lastTick + 4] = Sim.Press(Jab);
        var rows = Run(Moves, 100, Presses(script));
        Assert.Contains(rows, r => r.Name == "One-Two-Jab");
        Assert.Equal(3, rows.First(r => r.Name == "One-Two-Jab").Chain);
    }

    // ---- AC45: slip, guard, new fighter ----

    [Theory]
    [InlineData(FighterState.SlipLeft)]
    [InlineData(FighterState.SlipRight)]
    public void A_slip_pressed_during_the_reset_starts_at_once_and_clears_it_so_the_counter_is_on_time(FighterState slip)
    {
        var def = Moves.Get(slip);
        var firstCounter = def.StartupFrames + def.PunchCancelFromActiveFrame; // slip tick of the first counter tick
        foreach (var prior in new[] { Jab, Cross })
        {
            for (var d = 1; d <= R; d++)
            {
                var s = Total(prior) + d; // slip start tick
                var rows = Run(Moves, s + 60, tick => tick == 1 ? Sim.Press(prior) : tick == s ? Sim.Press(slip) : tick == s + 1 ? Sim.Press(Cross) : default);
                Assert.Equal(slip, rows[s - 1].State);
                var punch = Assert.Single(rows, r => r.Started && r.State == Cross && r.Tick > s);
                Assert.Equal(s + firstCounter - 1, punch.Tick);
                Assert.Equal(1, punch.Chain);
                Assert.Equal(1, punch.PhaseFrame);
            }
        }
    }

    [Fact]
    public void A_punch_cancelled_into_a_slip_starts_no_reset()
    {
        var recovery = Sim.FirstRecoveryTick(Moves, Cross, 1);
        var slip = Moves.Get(FighterState.SlipLeft);
        var slipEnd = recovery + slip.TotalFrames - 1;
        var rows = Run(Moves, slipEnd + 30, t => t == 1 ? Sim.Press(Cross) : t == recovery ? Sim.Press(FighterState.SlipLeft) : t == slipEnd + 1 ? Sim.Press(Jab) : default);

        Assert.Equal(FighterState.SlipLeft, rows[slipEnd - 1].State);
        Assert.Equal(slipEnd + 1, Starts(rows, Jab).Single()); // a jab on the first free tick: no reset ran
    }

    [Fact]
    public void A_single_punch_from_idle_or_a_new_fighter_starts_on_its_press_tick()
    {
        var rows = Run(Moves, 10, t => t == 3 ? Sim.Press(Cross) : default);

        Assert.Equal(new[] { 3 }, Starts(rows, Cross));
        Assert.Equal(new[] { 1 }, Starts(Run(Moves, 5, t => Sim.Press(Jab)), Jab));
    }

    [Fact]
    public void Guard_held_changes_nothing_an_unnamed_press_waits_and_a_named_one_starts_at_once()
    {
        // Cross from the guard, guard kept: the next jab is unnamed and waits until F.
        var free = Total(Cross) + R + 1;
        var rows = Run(Moves, free + 40, t => t == 1 ? Sim.Press(Cross, guard: true) : t == free - B ? Sim.Press(Jab, guard: true) : new FighterInput(GuardHeld: true));
        Assert.Equal(FighterState.Cross, rows[0].State);
        Assert.Equal(FighterState.GuardRaising, rows[Total(Cross)].State);
        Assert.Equal(new[] { free }, Starts(rows, Jab));

        // Jab from the guard, then a late cross inside the reset: named, starts at once as a flow punch.
        var t2 = Total(Jab) + 3;
        var named = Run(Moves, t2 + 40, t => t == 1 ? Sim.Press(Jab, guard: true) : t == t2 ? Sim.Press(Cross, guard: true) : new FighterInput(GuardHeld: true));
        var cross = Assert.Single(named, r => r.Started && r.State == Cross);
        Assert.Equal(t2, cross.Tick);
        Assert.Equal(1 + Skip, cross.PhaseFrame);
    }

    // ---- AC46: the slip counter is unchanged after a punch ----

    [Theory]
    [InlineData(FighterState.SlipLeft)]
    [InlineData(FighterState.SlipRight)]
    public void The_slip_counter_ticks_do_not_depend_on_a_punch_that_ended_just_before(FighterState slip)
    {
        var def = Moves.Get(slip);
        var counterRel = 1 + def.StartupFrames + def.PunchCancelFromActiveFrame - 1; // C in slip ticks
        foreach (var prior in new[] { Jab, Cross })
        {
            for (var d = 1; d <= R; d++)
            {
                var s = Total(prior) + d;
                for (var rel = 2; rel <= def.TotalFrames; rel++)
                {
                    foreach (var punch in new[] { Jab, Cross })
                    {
                        var press = s + rel - 1;
                        var rows = Run(Moves, s + def.TotalFrames + 40, t => t == 1 ? Sim.Press(prior) : t == s ? Sim.Press(slip) : t == press ? Sim.Press(punch) : default);
                        var expectedRel = Math.Max(rel, counterRel);
                        var start = Assert.Single(rows, r => r.Started && r.State == punch && r.Tick > s);
                        Assert.Equal(s + expectedRel - 1, start.Tick);
                        Assert.False(start.Evading);
                        Assert.Equal(EvadeSide.None, EvadeOf(rows, start.Tick, slip, s));
                    }
                }
            }
        }
    }

    private static EvadeSide EvadeOf(List<Row> rows, int tick, FighterState slip, int slipStart) =>
        rows[tick - 1].Evading ? (slip == FighterState.SlipLeft ? EvadeSide.Left : EvadeSide.Right) : EvadeSide.None;

    // ---- AC10 / AC12 amended: the target decides whether a cancel is named ----

    [Fact]
    public void A_target_that_matches_no_entry_does_not_cancel_and_waits_for_the_reset()
    {
        var headOnly = TestData.MovesWithCombos(("Head Jab, Cross", new[] { "jab:head", "cross" }));
        var recovery = Sim.FirstRecoveryTick(headOnly, Jab, 1);
        var free = Total(Jab) + headOnly.UnnamedResetFrames + 1;

        // Jab with L held, then cross on the first Recovery tick: no entry, so the cross waits (and is dropped if too old).
        var body = Run(headOnly, free + 40, t => t == 1 ? Sim.Press(Jab, body: true) : t == recovery ? Sim.Press(Cross) : default);
        var expectedStarts = free - recovery <= headOnly.InputBufferFrames ? new[] { free } : Array.Empty<int>();
        Assert.Equal(expectedStarts, Starts(body, Cross));
        foreach (var row in body.Where(r => r.Started && r.State == Cross))
        {
            Assert.Equal((1, 1), (row.PhaseFrame, row.Chain));
        }

        // Jab with L not held: the cross cancels at once and is a flow punch.
        var head = Run(headOnly, 40, t => t == 1 ? Sim.Press(Jab) : t == recovery ? Sim.Press(Cross) : default);
        var cross = Assert.Single(head, r => r.Started && r.State == Cross);
        Assert.Equal((recovery, 1 + headOnly.FlowSkipFrames), (cross.Tick, cross.PhaseFrame));

        // Switched off: the cross cancels at once as a plain chained punch (no entry, no skip).
        var off = TestData.MovesEdited(r =>
        {
            r["combos"]!["list"] = new JsonArray(new JsonObject { ["name"] = "Head Jab, Cross", ["punches"] = new JsonArray("jab:head", "cross") });
            r["combo"]!["namedCancelsOnly"] = false;
        });
        var plain = Run(off, 40, t => t == 1 ? Sim.Press(Jab, body: true) : t == recovery ? Sim.Press(Cross) : default);
        var chained = Assert.Single(plain, r => r.Started && r.State == Cross);
        Assert.Equal((recovery, 1, 2), (chained.Tick, chained.PhaseFrame, chained.Chain));
    }

    // ---- AC11 amended: the chain never grows past the longest entry ----

    [Fact]
    public void The_chain_never_grows_past_the_longest_entry_and_the_fourth_press_is_a_new_first_punch()
    {
        var longest = Moves.Combos.Entries.Where(e => e.Steps.All(s => s.State is not null)).Max(e => e.Steps.Count);
        var rows = Run(Moves, 300, t => t % 2 == 1 ? Sim.Press(Jab) : Sim.Press(Cross));

        Assert.True(rows.Max(r => r.Chain) <= longest);
        Assert.Equal(longest, rows.Max(r => r.Chain));
        foreach (var row in rows.Where(r => r.Started && r.Chain == 1))
        {
            Assert.Equal(1, row.PhaseFrame);
        }
    }

    [Fact]
    public void Switched_off_the_chain_reaches_the_cap()
    {
        var old = OldRules();
        var rows = Run(old, 200, t => t % 2 == 1 ? Sim.Press(Jab) : Sim.Press(Cross));

        Assert.Equal(old.MaxChainLength, rows.Max(r => r.Chain));
    }

    // ---- The before and after table of the spec, printed for the PR ----

    [Fact]
    public void Print_the_before_and_after_table()
    {
        int Gap(MoveSet m, FighterState a, FighterState b)
        {
            var rows = Run(m, 200, t => t == 1 ? Sim.Press(a) : Sim.Press(b));
            return Starts(rows, b).First(t => t > 1) - 1;
        }

        var old = OldRules();
        _output.WriteLine($"K,K: before {Gap(old, Cross, Cross)} after {Gap(Moves, Cross, Cross)}");
        _output.WriteLine($"K,J: before {Gap(old, Cross, Jab)} after {Gap(Moves, Cross, Jab)}");
        var third = Starts(Run(Moves, 100, _ => Sim.Press(Jab)), Jab);
        var thirdOld = Starts(Run(old, 100, _ => Sim.Press(Jab)), Jab);
        _output.WriteLine($"J,J,J: third jab gap before {thirdOld[2] - thirdOld[1]} after {third[2] - third[1]}");
        Assert.Equal(23, third[2] - third[1]);
        Assert.Equal(30, Gap(Moves, Cross, Cross));
        Assert.Equal(30, Gap(Moves, Cross, Jab));
    }
}
