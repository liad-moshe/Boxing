using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #27 step 2: the move rules for the two hooks (AC21), the same-tick priority with the hooks (AC6), named combinations and named-or-wait for
/// hook pairs (AC26, AC41 and AC16 extended) and BodyHeld invariance with hook scripts.
/// </summary>
public class HookRulesTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterState[] Hooks = { FighterState.LeadHook, FighterState.RearHook };
    private static readonly FighterState[] Punches =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    private static ContactKind KindOf(FighterState hook) => hook == FighterState.LeadHook ? ContactKind.LeadHook : ContactKind.RearHook;

    // ---- AC21 ----

    [Theory]
    [InlineData(FighterState.LeadHook, false)]
    [InlineData(FighterState.LeadHook, true)]
    [InlineData(FighterState.RearHook, false)]
    [InlineData(FighterState.RearHook, true)]
    public void A_hook_from_idle_follows_its_timeline_latches_its_target_and_reports_its_contact_once(FighterState hook, bool body)
    {
        var def = Moves.Get(hook);
        var sim = new Sim(Moves, def.ReachM - 0.05);
        var contacts = new List<(int Tick, ContactKind Kind)>();
        for (var tick = 1; tick <= def.TotalFrames; tick++)
        {
            sim.Step(tick == 1 ? Sim.Press(hook, body) : default);
            var f = sim.Fighter;
            Assert.Equal(hook, f.State);
            Assert.Equal(tick <= def.StartupFrames ? MovePhase.Startup : tick <= def.StartupFrames + def.ActiveFrames ? MovePhase.Active : MovePhase.Recovery, f.Phase);
            Assert.Equal(body ? PunchTarget.Body : PunchTarget.Head, f.Target);
            Assert.True(f.PunchInReach && f.PunchWillLand);
            Assert.Equal(1, f.ChainLength);
            Assert.Null(f.ComboName);
            if (f.Contact != ContactKind.None)
            {
                contacts.Add((tick, f.Contact));
            }
        }

        Assert.Equal(new[] { (def.StartupFrames + 1, KindOf(hook)) }, contacts);
        sim.Step();
        Assert.Equal(FighterState.Idle, sim.Fighter.State);
        Assert.Null(sim.Fighter.Target);
    }

    [Theory]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearHook)]
    public void A_hook_is_in_reach_up_to_its_own_reach_and_not_beyond(FighterState hook)
    {
        var reach = Moves.Get(hook).ReachM;
        var inside = new Sim(Moves, reach);
        inside.Step(Sim.Press(hook));
        Assert.True(inside.Fighter.PunchInReach);

        var outside = new Sim(Moves, reach + 0.011);
        outside.Step(Sim.Press(hook));
        Assert.False(outside.Fighter.PunchInReach);
        for (var i = 0; i < Moves.Get(hook).TotalFrames; i++)
        {
            outside.Step();
            Assert.Equal(ContactKind.None, outside.Fighter.Contact);
        }

        // A gap the (longer) jab reaches but the hook does not: the jab lands, the hook does not.
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        Assert.True(jabReach > reach);
        var between = new Sim(Moves, (reach + jabReach) / 2);
        between.Step(Sim.Press(FighterState.Jab));
        Assert.True(between.Fighter.PunchInReach);
        var hooked = new Sim(Moves, (reach + jabReach) / 2);
        hooked.Step(Sim.Press(hook));
        Assert.False(hooked.Fighter.PunchInReach);
    }

    [Theory]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearHook)]
    public void The_head_reach_check_is_asked_once_with_the_hooks_own_state_for_a_head_hook_and_never_for_a_body_hook(FighterState hook)
    {
        var gap = Moves.Get(hook).ReachM - 0.05;
        foreach (var answer in new[] { true, false })
        {
            var asked = new List<(FighterState State, double Gap)>();
            var sim = new Sim(Moves, gap);
            sim.Fighter.HeadReach = (state, g) =>
            {
                asked.Add((state, g));
                return answer;
            };
            sim.Step(Sim.Press(hook));
            Assert.Equal(new[] { (hook, gap) }, asked);
            Assert.Equal(answer, sim.Fighter.PunchWillLand);
            var contacts = 0;
            for (var i = 0; i < Moves.Get(hook).TotalFrames; i++)
            {
                sim.Step();
                contacts += sim.Fighter.Contact != ContactKind.None ? 1 : 0;
            }

            Assert.Equal(answer ? 1 : 0, contacts);

            var body = new Sim(Moves, gap);
            var bodyAsked = false;
            body.Fighter.HeadReach = (_, _) => bodyAsked = true;
            body.Step(Sim.Press(hook, body: true));
            Assert.False(bodyAsked);
            Assert.True(body.Fighter.PunchWillLand);
        }
    }

    [Fact]
    public void The_punch_side_is_the_lead_side_for_the_lead_hand_punches_and_the_rear_side_for_the_rear_hand_punches_in_both_stances()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            Assert.Equal(StanceRules.LeadSide(stance), StanceRules.PunchSide(FighterState.Jab, stance));
            Assert.Equal(StanceRules.LeadSide(stance), StanceRules.PunchSide(FighterState.LeadHook, stance));
            Assert.Equal(StanceRules.RearSide(stance), StanceRules.PunchSide(FighterState.Cross, stance));
            Assert.Equal(StanceRules.RearSide(stance), StanceRules.PunchSide(FighterState.RearHook, stance));
        }

        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.LeadHook, Stance.Orthodox));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.LeadHook, Stance.Southpaw));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.RearHook, Stance.Orthodox));
        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.RearHook, Stance.Southpaw));
        Assert.Throws<ArgumentException>(() => StanceRules.PunchSide(FighterState.SlipLeft, Stance.Orthodox));
    }

    // ---- AC6 extended ----

    [Fact]
    public void The_same_tick_priority_holds_for_every_combination_of_the_eight_presses_and_the_losers_are_dropped()
    {
        var order = new[] { FighterState.SlipLeft, FighterState.SlipRight, FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut };
        for (var mask = 1; mask < 256; mask++)
        {
            var input = new FighterInput(
                SlipLeftPressed: (mask & 1) != 0,
                SlipRightPressed: (mask & 2) != 0,
                JabPressed: (mask & 4) != 0,
                CrossPressed: (mask & 8) != 0,
                LeadHookPressed: (mask & 16) != 0,
                RearHookPressed: (mask & 32) != 0,
                LeadUppercutPressed: (mask & 64) != 0,
                RearUppercutPressed: (mask & 128) != 0);
            var winner = order[Enumerable.Range(0, 8).First(i => (mask & (1 << i)) != 0)];

            var sim = new Sim(Moves);
            var seen = new List<FighterState>();
            for (var tick = 1; tick <= 80; tick++)
            {
                sim.Step(tick == 1 ? input : default);
                if (seen.Count == 0 || seen[^1] != sim.Fighter.State)
                {
                    seen.Add(sim.Fighter.State);
                }
            }

            Assert.Equal(new[] { winner, FighterState.Idle }, seen);
        }
    }

    // ---- AC26 ----

    private static List<string> NamesOf(params (FighterState Move, bool Body)[] punches) => Sim.Names(Sim.ThrowChain(Moves, punches).Reports).Select(n => n.Name).ToList();

    private const FighterState Jab = FighterState.Jab;
    private const FighterState Cross = FighterState.Cross;
    private const FighterState LeadHook = FighterState.LeadHook;
    private const FighterState RearHook = FighterState.RearHook;

    [Fact]
    public void The_hook_combinations_report_their_names_as_the_step_one_ones_do()
    {
        Assert.Equal(new[] { "Jab, Hook" }, NamesOf((Jab, false), (LeadHook, false)));
        Assert.Equal(new[] { "One-Two", "One-Two-Hook" }, NamesOf((Jab, false), (Cross, false), (LeadHook, false)));
        Assert.Equal(new[] { "One-Two", "One-Two, Hook to the Body" }, NamesOf((Jab, false), (Cross, false), (LeadHook, true)));
        Assert.Equal(new[] { "Hook, Cross" }, NamesOf((LeadHook, false), (Cross, false)));
        Assert.Equal(new[] { "Double Hook" }, NamesOf((LeadHook, true), (LeadHook, false)));
    }

    [Fact]
    public void A_name_comes_on_the_first_active_tick_of_the_completing_hook_and_on_no_other_tick()
    {
        var (reports, firstActive, _) = Sim.ThrowChain(Moves, (Jab, false), (Cross, false), (LeadHook, false));
        var names = Sim.Names(reports);
        Assert.Equal(new[] { firstActive[1], firstActive[2] }, names.Select(n => n.Tick));
        Assert.Equal(3, firstActive.Count);
    }

    [Fact]
    public void A_hook_that_misses_still_completes_the_combination()
    {
        var again = new Sim(Moves, Moves.Get(LeadHook).ReachM + 0.2);
        again.Step(Sim.Press(Jab));
        again.RunTo(Moves.Get(Jab).StartupFrames + Moves.Get(Jab).ActiveFrames);
        again.Step(Sim.Press(LeadHook));
        for (var i = 0; i < 40; i++)
        {
            again.Step();
            Assert.Equal(ContactKind.None, again.Fighter.Contact);
            if (again.Fighter.ComboName is { } name)
            {
                Assert.Equal("Jab, Hook", name);
                return;
            }
        }

        Assert.Fail("the missing hook did not complete Jab, Hook");
    }

    /// <summary>The chain of the first punch plus each next punch pressed on the first Recovery tick of the one before (a cancel).</summary>
    private static int StartOfNamedFollowUp(FighterState first, FighterState second, bool firstBody, bool secondBody, out int frame, out int chain)
    {
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(first, firstBody));
        var def = Moves.Get(first);
        sim.RunTo(def.StartupFrames + def.ActiveFrames);
        sim.Step(Sim.Press(second, secondBody));
        var tick = sim.Tick;
        Assert.Equal(second, sim.Fighter.State);
        frame = sim.Fighter.PhaseFrame;
        chain = sim.Fighter.ChainLength;
        return tick;
    }

    [Fact]
    public void Every_chained_hook_of_a_named_pair_is_a_flow_punch_in_the_shipped_list()
    {
        foreach (var (first, second, fb, sb) in new[]
        {
            (Jab, LeadHook, false, false), (LeadHook, Cross, false, false), (LeadHook, LeadHook, true, false),
        })
        {
            var tick = StartOfNamedFollowUp(first, second, fb, sb, out var frame, out var chain);
            Assert.Equal(Moves.Get(first).StartupFrames + Moves.Get(first).ActiveFrames + 1, tick);
            Assert.Equal(1 + Moves.FlowSkipFrames, frame);
            Assert.Equal(2, chain);
        }

        // U after J, K (the third punch of One-Two-Hook) is a flow punch too.
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(Jab));
        sim.RunTo(Moves.Get(Jab).StartupFrames + Moves.Get(Jab).ActiveFrames);
        sim.Step(Sim.Press(Cross));
        sim.RunTo(sim.Tick + Moves.Get(Cross).StartupFrames - Moves.FlowSkipFrames + Moves.Get(Cross).ActiveFrames - 1);
        sim.Step(Sim.Press(LeadHook));
        Assert.Equal(LeadHook, sim.Fighter.State);
        Assert.Equal(1 + Moves.FlowSkipFrames, sim.Fighter.PhaseFrame);
        Assert.Equal(3, sim.Fighter.ChainLength);
    }

    // ---- Named or wait for every pair of punches (AC41 and AC10 extended) ----

    /// <summary>Whether some combo entry starts with <paramref name="first"/> then <paramref name="second"/> aimed at the given targets.</summary>
    private static bool EntryStartsWith(FighterState first, bool firstBody, FighterState second, bool secondBody) =>
        Moves.Combos.Entries.Any(e => e.Steps.Count >= 2
            && e.Steps[0].State == first && (e.Steps[0].Target is not { } t0 || (t0 == PunchTarget.Body) == firstBody)
            && e.Steps[1].State == second && (e.Steps[1].Target is not { } t1 || (t1 == PunchTarget.Body) == secondBody));

    public static IEnumerable<object[]> PunchPairs()
    {
        foreach (var a in Punches)
        {
            foreach (var b in Punches)
            {
                foreach (var ab in new[] { false, true })
                {
                    foreach (var bb in new[] { false, true })
                    {
                        yield return new object[] { a, b, ab, bb };
                    }
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(PunchPairs))]
    public void A_pair_that_starts_a_combo_entry_and_obeys_the_hand_rule_cancels_at_once_every_other_pair_waits_for_the_reset(FighterState a, FighterState b, bool aBody, bool bBody)
    {
        var def = Moves.Get(a);
        var named = EntryStartsWith(a, aBody, b, bBody) && Moves.Get(a).CancelInto.Contains(b);
        var firstRecovery = 1 + def.StartupFrames + def.ActiveFrames;

        // Pressed on the first Recovery tick.
        var cancel = new Sim(Moves);
        cancel.Step(Sim.Press(a, aBody));
        cancel.RunTo(firstRecovery - 1);
        cancel.Step(Sim.Press(b, bBody));
        Assert.Equal(firstRecovery, cancel.Tick);
        if (named)
        {
            Assert.Equal(b, cancel.Fighter.State);
            Assert.Equal(1 + Moves.FlowSkipFrames, cancel.Fighter.PhaseFrame);
            Assert.Equal(2, cancel.Fighter.ChainLength);
            return;
        }

        Assert.Equal(a, cancel.Fighter.State);
        Assert.Equal(MovePhase.Recovery, cancel.Fighter.Phase);

        // Unnamed: pressed within the buffer window of the first free tick F, it starts exactly on F as a new chain of length 1 at PhaseFrame 1.
        var free = def.TotalFrames + Moves.UnnamedResetFrames + 1;
        bool Started(Sim s) => s.Tick > def.StartupFrames && s.Fighter.Phase == MovePhase.Startup && Sim.IsPunch(s.Fighter.State);
        for (var t = Math.Max(2, free - Moves.InputBufferFrames); t <= free; t++)
        {
            var sim = new Sim(Moves);
            sim.Step(Sim.Press(a, aBody));
            sim.RunTo(t - 1);
            sim.Step(Sim.Press(b, bBody));
            while (sim.Tick < free)
            {
                Assert.False(Started(sim), $"{a} then {b}: started on tick {sim.Tick}, before the first free tick {free}");
                sim.Step();
            }

            Assert.Equal(free, sim.Tick);
            Assert.True(Started(sim));
            Assert.Equal(b, sim.Fighter.State);
            Assert.Equal(1, sim.Fighter.PhaseFrame);
            Assert.Equal(1, sim.Fighter.ChainLength);
            Assert.Equal(bBody ? PunchTarget.Body : PunchTarget.Head, sim.Fighter.Target);
        }

        // Too early (older than the buffer on tick F): the press expired and nothing starts.
        var early = new Sim(Moves);
        early.Step(Sim.Press(a, aBody));
        early.RunTo(free - Moves.InputBufferFrames - 2);
        early.Step(Sim.Press(b, bBody));
        while (early.Tick < free + 5)
        {
            early.Step();
            Assert.False(Started(early));
        }
    }

    [Fact]
    public void The_target_decides_whether_the_second_hook_of_a_double_hook_cancels()
    {
        var def = Moves.Get(LeadHook);
        var firstRecovery = 1 + def.StartupFrames + def.ActiveFrames;

        FighterState StateAfter(bool firstBody, bool secondBody)
        {
            var sim = new Sim(Moves);
            sim.Step(Sim.Press(LeadHook, firstBody));
            sim.RunTo(firstRecovery - 1);
            sim.Step(Sim.Press(LeadHook, secondBody));
            return sim.Fighter.Phase == MovePhase.Recovery ? FighterState.Idle : sim.Fighter.State;
        }

        Assert.Equal(LeadHook, StateAfter(firstBody: true, secondBody: false)); // Double Hook
        Assert.Equal(FighterState.Idle, StateAfter(firstBody: false, secondBody: false)); // still in the first hook's recovery
        Assert.Equal(FighterState.Idle, StateAfter(firstBody: true, secondBody: true));
        Assert.Equal(FighterState.Idle, StateAfter(firstBody: false, secondBody: true));
    }

    [Fact]
    public void A_named_hook_follow_up_pressed_late_inside_the_reset_starts_at_once_as_a_flow_punch()
    {
        // J then U: U pressed 4 ticks after the jab ended is a named follow-up and starts at once, a flow punch (grace window).
        var jab = Moves.Get(Jab);
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(Jab));
        sim.RunTo(jab.TotalFrames + 4 - 1);
        sim.Step(Sim.Press(LeadHook));
        Assert.Equal(LeadHook, sim.Fighter.State);
        Assert.Equal(1 + Moves.FlowSkipFrames, sim.Fighter.PhaseFrame);
        Assert.Equal(2, sim.Fighter.ChainLength);
    }

    [Fact]
    public void A_hook_that_ends_uncancelled_starts_the_reset_and_a_cross_after_it_waits_unless_named()
    {
        // U then K (Hook, Cross) is named: pressed inside the reset it starts at once. I then K is not named: it waits for the reset.
        var hook = Moves.Get(LeadHook);
        var named = new Sim(Moves);
        named.Step(Sim.Press(LeadHook));
        named.RunTo(hook.TotalFrames + 2);
        named.Step(Sim.Press(Cross));
        Assert.Equal(Cross, named.Fighter.State);
        Assert.Equal(2, named.Fighter.ChainLength);

        var rear = Moves.Get(RearHook);
        var unnamed = new Sim(Moves);
        unnamed.Step(Sim.Press(RearHook));
        unnamed.RunTo(rear.TotalFrames + 2);
        unnamed.Step(Sim.Press(Cross));
        Assert.NotEqual(Cross, unnamed.Fighter.State);
        unnamed.RunTo(rear.TotalFrames + Moves.UnnamedResetFrames);
        Assert.NotEqual(Cross, unnamed.Fighter.State);
        unnamed.Step();
        Assert.Equal(Cross, unnamed.Fighter.State);
        Assert.Equal(1, unnamed.Fighter.PhaseFrame);
        Assert.Equal(1, unnamed.Fighter.ChainLength);
    }

    [Theory]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearHook)]
    public void Every_hook_can_be_cancelled_into_either_slip_and_a_slip_into_either_hook_at_its_counter_window(FighterState hook)
    {
        var def = Moves.Get(hook);
        foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            var s = new Sim(Moves);
            s.Step(Sim.Press(hook));
            s.RunTo(def.StartupFrames + def.ActiveFrames);
            s.Step(Sim.Press(slip));
            Assert.Equal(slip, s.Fighter.State);

            var slipDef = Moves.Get(slip);
            var counter = 1 + slipDef.StartupFrames + slipDef.PunchCancelFromActiveFrame - 1;
            var c = new Sim(Moves);
            c.Step(Sim.Press(slip));
            c.RunTo(counter - 1);
            c.Step(Sim.Press(hook));
            Assert.Equal(hook, c.Fighter.State);
            Assert.Equal(1, c.Fighter.PhaseFrame);
            Assert.Equal(1, c.Fighter.ChainLength);
            Assert.False(c.Fighter.IsEvading);
        }
    }

    // ---- AC16 extended: BodyHeld changes only the target ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void With_suffix_free_combos_the_body_key_never_changes_the_timeline_of_a_script_with_hooks(int seed)
    {
        // Every entry without :head / :body: the target cannot decide a flow skip, a name or a named follow-up, so every tick is identical.
        var moves = TestData.MovesWithCombos(
            ("One-Two", new[] { "jab", "cross" }),
            ("Double Jab", new[] { "jab", "jab" }),
            ("Jab, Hook", new[] { "jab", "leadHook" }),
            ("One-Two-Hook", new[] { "jab", "cross", "leadHook" }),
            ("Hook, Cross", new[] { "leadHook", "cross" }),
            ("Double Hook", new[] { "leadHook", "leadHook" }),
            ("Hook, Rear Uppercut", new[] { "leadHook", "rearUppercut" }),
            ("Rear Uppercut, Hook", new[] { "rearUppercut", "leadHook" }),
            ("Cross, Lead Uppercut", new[] { "cross", "leadUppercut" }));
        var rng = new Random(seed);
        var body = false;
        var scripted = new Sim(moves);
        var never = new Sim(moves);
        for (var i = 0; i < 4000; i++)
        {
            if (rng.Next(6) == 0)
            {
                body = !body;
            }

            var press = rng.Next(24);
            var input = new FighterInput(
                MoveAxis: rng.Next(3) - 1,
                GuardHeld: (i / 90) % 5 == 4,
                JabPressed: press is 0 or 1 or 2,
                CrossPressed: press is 3 or 4,
                SlipLeftPressed: press == 5,
                SlipRightPressed: press == 6,
                LeadHookPressed: press is 7 or 8 or 9,
                RearHookPressed: press is 10 or 11,
                LeadUppercutPressed: press is 12 or 13 or 14,
                RearUppercutPressed: press is 15 or 16,
                BodyHeld: body);
            scripted.Step(input);
            never.Step(input with { BodyHeld = false });
            var a = scripted.Fighter;
            var b = never.Fighter;
            Assert.Equal((b.X, b.State, b.Phase, b.PhaseFrame, b.IsBlocking, b.IsEvading, b.ChainLength, b.ComboName), (a.X, a.State, a.Phase, a.PhaseFrame, a.IsBlocking, a.IsEvading, a.ChainLength, a.ComboName));
        }
    }
}
