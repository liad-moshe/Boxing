using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #27 step 3: the move rules of the two uppercuts (AC32), their combinations and named-or-wait behaviour (AC36). The same-tick priority with eight presses (AC6),
/// the named-or-wait rule for every pair of the six punches (AC41 extended) and BodyHeld invariance (AC16) are in HookRulesTests, extended to all six punches.
/// </summary>
public class UppercutRulesTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private const FighterState LeadHook = FighterState.LeadHook;
    private const FighterState RearUppercut = FighterState.RearUppercut;
    private const FighterState LeadUppercut = FighterState.LeadUppercut;

    private static ContactKind KindOf(FighterState uppercut) => uppercut == FighterState.LeadUppercut ? ContactKind.LeadUppercut : ContactKind.RearUppercut;

    // ---- AC32 (as AC21) ----

    [Theory]
    [InlineData(FighterState.LeadUppercut, false)]
    [InlineData(FighterState.LeadUppercut, true)]
    [InlineData(FighterState.RearUppercut, false)]
    [InlineData(FighterState.RearUppercut, true)]
    public void An_uppercut_from_idle_follows_its_timeline_latches_its_target_and_reports_its_contact_once(FighterState uppercut, bool body)
    {
        var def = Moves.Get(uppercut);
        var sim = new Sim(Moves, def.ReachM - 0.05);
        var contacts = new List<(int Tick, ContactKind Kind)>();
        for (var tick = 1; tick <= def.TotalFrames; tick++)
        {
            sim.Step(tick == 1 ? Sim.Press(uppercut, body) : default);
            var f = sim.Fighter;
            Assert.Equal(uppercut, f.State);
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

        Assert.Equal(new[] { (def.StartupFrames + 1, KindOf(uppercut)) }, contacts);
        sim.Step();
        Assert.Equal(FighterState.Idle, sim.Fighter.State);
        Assert.Null(sim.Fighter.Target);
    }

    [Theory]
    [InlineData(FighterState.LeadUppercut, FighterState.LeadHook, FighterState.Jab)]
    [InlineData(FighterState.RearUppercut, FighterState.RearHook, FighterState.Cross)]
    public void An_uppercut_is_in_reach_up_to_its_own_reach_which_is_shorter_than_the_hook_and_the_straight_of_its_hand(FighterState uppercut, FighterState hook, FighterState straight)
    {
        var reach = Moves.Get(uppercut).ReachM;
        var inside = new Sim(Moves, reach);
        inside.Step(Sim.Press(uppercut));
        Assert.True(inside.Fighter.PunchInReach);

        var outside = new Sim(Moves, reach + 0.011);
        outside.Step(Sim.Press(uppercut));
        Assert.False(outside.Fighter.PunchInReach);
        for (var i = 0; i < Moves.Get(uppercut).TotalFrames; i++)
        {
            outside.Step();
            Assert.Equal(ContactKind.None, outside.Fighter.Contact);
        }

        // A gap the hook and the straight reach but the uppercut does not.
        Assert.True(Moves.Get(hook).ReachM > reach && Moves.Get(straight).ReachM > Moves.Get(hook).ReachM);
        foreach (var other in new[] { hook, straight })
        {
            var between = new Sim(Moves, (reach + Moves.Get(other).ReachM) / 2);
            between.Step(Sim.Press(other));
            Assert.True(between.Fighter.PunchInReach);
            var thrown = new Sim(Moves, (reach + Moves.Get(other).ReachM) / 2);
            thrown.Step(Sim.Press(uppercut));
            Assert.False(thrown.Fighter.PunchInReach);
        }
    }

    [Theory]
    [InlineData(FighterState.LeadUppercut)]
    [InlineData(FighterState.RearUppercut)]
    public void The_head_reach_check_is_asked_once_with_the_uppercuts_own_state_for_a_head_uppercut_and_never_for_a_body_uppercut(FighterState uppercut)
    {
        var gap = Moves.Get(uppercut).ReachM - 0.03;
        foreach (var answer in new[] { true, false })
        {
            var asked = new List<(FighterState State, double Gap)>();
            var sim = new Sim(Moves, gap);
            sim.Fighter.HeadReach = (state, g) =>
            {
                asked.Add((state, g));
                return answer;
            };
            sim.Step(Sim.Press(uppercut));
            Assert.Equal(new[] { (uppercut, gap) }, asked);
            Assert.Equal(answer, sim.Fighter.PunchWillLand);
            var contacts = 0;
            for (var i = 0; i < Moves.Get(uppercut).TotalFrames; i++)
            {
                sim.Step();
                contacts += sim.Fighter.Contact != ContactKind.None ? 1 : 0;
            }

            Assert.Equal(answer ? 1 : 0, contacts);

            var body = new Sim(Moves, gap);
            var bodyAsked = false;
            body.Fighter.HeadReach = (_, _) => bodyAsked = true;
            body.Step(Sim.Press(uppercut, body: true));
            Assert.False(bodyAsked);
            Assert.True(body.Fighter.PunchWillLand);
        }
    }

    [Fact]
    public void The_punch_side_of_an_uppercut_is_its_hands_side_in_both_stances()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            Assert.Equal(StanceRules.LeadSide(stance), StanceRules.PunchSide(FighterState.LeadUppercut, stance));
            Assert.Equal(StanceRules.RearSide(stance), StanceRules.PunchSide(FighterState.RearUppercut, stance));
        }

        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.LeadUppercut, Stance.Orthodox));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.LeadUppercut, Stance.Southpaw));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.RearUppercut, Stance.Orthodox));
        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.RearUppercut, Stance.Southpaw));
    }

    [Theory]
    [InlineData(FighterState.LeadUppercut)]
    [InlineData(FighterState.RearUppercut)]
    public void An_uppercut_can_be_cancelled_into_either_slip_and_a_slip_into_the_uppercut_at_its_counter_window(FighterState uppercut)
    {
        var def = Moves.Get(uppercut);
        foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            var s = new Sim(Moves);
            s.Step(Sim.Press(uppercut));
            s.RunTo(def.StartupFrames + def.ActiveFrames);
            s.Step(Sim.Press(slip));
            Assert.Equal(slip, s.Fighter.State);

            var slipDef = Moves.Get(slip);
            var counter = 1 + slipDef.StartupFrames + slipDef.PunchCancelFromActiveFrame - 1;
            var c = new Sim(Moves);
            c.Step(Sim.Press(slip));
            c.RunTo(counter - 1);
            c.Step(Sim.Press(uppercut));
            Assert.Equal(uppercut, c.Fighter.State);
            Assert.Equal(1, c.Fighter.PhaseFrame);
            Assert.Equal(1, c.Fighter.ChainLength);
            Assert.False(c.Fighter.IsEvading);
        }
    }

    [Theory]
    [InlineData(FighterState.LeadUppercut)]
    [InlineData(FighterState.RearUppercut)]
    public void An_uppercut_throws_out_of_the_held_guard_and_the_guard_comes_back(FighterState uppercut)
    {
        var sim = new Sim(Moves);
        sim.Step(new FighterInput(GuardHeld: true));
        sim.Step(Sim.Press(uppercut, guard: true));
        Assert.Equal(uppercut, sim.Fighter.State);
        Assert.False(sim.Fighter.IsBlocking);
        sim.RunTo(sim.Tick + Moves.Get(uppercut).TotalFrames - 1);
        Assert.Equal(uppercut, sim.Fighter.State);
        sim.Step(new FighterInput(GuardHeld: true));
        Assert.Equal(FighterState.GuardRaising, sim.Fighter.State);
    }

    // ---- AC36 ----

    private static List<string> NamesOf(params (FighterState Move, bool Body)[] punches) => Sim.Names(Sim.ThrowChain(Moves, punches).Reports).Select(n => n.Name).ToList();

    [Fact]
    public void The_uppercut_combinations_report_their_names_as_the_others_do()
    {
        Assert.Equal(new[] { "Body Uppercut, Hook to the Head" }, NamesOf((RearUppercut, true), (LeadHook, false)));
        Assert.Equal(new[] { "Hook, Body Uppercut, Hook" }, NamesOf((LeadHook, false), (RearUppercut, true), (LeadHook, false)));

        // Only the named targets form the combination: a head uppercut or a body hook after it is no name.
        Assert.Empty(NamesOf((RearUppercut, false), (LeadHook, false)));
        Assert.Empty(NamesOf((RearUppercut, true), (LeadHook, true)));
    }

    [Fact]
    public void A_name_comes_on_the_first_active_tick_of_the_completing_punch_and_on_no_other_tick()
    {
        var (reports, firstActive, _) = Sim.ThrowChain(Moves, (LeadHook, false), (RearUppercut, true), (LeadHook, false));
        Assert.Equal(new[] { firstActive[2] }, Sim.Names(reports).Select(n => n.Tick));
        Assert.Equal(3, firstActive.Count);
    }

    [Fact]
    public void Every_chained_uppercut_of_a_named_pair_is_a_flow_punch_and_the_hook_after_a_body_uppercut_too()
    {
        // Hook then body uppercut: named prefix of "Hook, Body Uppercut, Hook".
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(LeadHook));
        sim.RunTo(Moves.Get(LeadHook).StartupFrames + Moves.Get(LeadHook).ActiveFrames);
        sim.Step(Sim.Press(RearUppercut, body: true));
        Assert.Equal(RearUppercut, sim.Fighter.State);
        Assert.Equal(1 + Moves.FlowSkipFrames, sim.Fighter.PhaseFrame);
        Assert.Equal(2, sim.Fighter.ChainLength);

        // Body uppercut then hook to the head.
        var second = new Sim(Moves);
        second.Step(Sim.Press(RearUppercut, body: true));
        second.RunTo(Moves.Get(RearUppercut).StartupFrames + Moves.Get(RearUppercut).ActiveFrames);
        second.Step(Sim.Press(LeadHook));
        Assert.Equal(LeadHook, second.Fighter.State);
        Assert.Equal(1 + Moves.FlowSkipFrames, second.Fighter.PhaseFrame);
    }

    [Fact]
    public void A_head_uppercut_then_a_hook_does_not_cancel_and_the_hook_starts_after_the_uppercut_and_the_reset_as_a_first_punch()
    {
        var def = Moves.Get(RearUppercut);
        var free = def.TotalFrames + Moves.UnnamedResetFrames + 1;
        for (var t = Math.Max(2, free - Moves.InputBufferFrames); t <= free; t++)
        {
            var sim = new Sim(Moves);
            sim.Step(Sim.Press(RearUppercut));
            sim.RunTo(t - 1);
            sim.Step(Sim.Press(LeadHook));
            while (sim.Tick < free)
            {
                Assert.NotEqual(LeadHook, sim.Fighter.State);
                sim.Step();
            }

            Assert.Equal(LeadHook, sim.Fighter.State);
            Assert.Equal(1, sim.Fighter.PhaseFrame);
            Assert.Equal(1, sim.Fighter.ChainLength);
        }
    }

    [Fact]
    public void A_lead_uppercut_never_follows_a_lead_hand_punch_at_once_and_a_rear_hand_punch_into_it_needs_a_named_pair()
    {
        // No entry starts with (jab, leadUppercut) or (cross, leadUppercut): the hand rule alone would allow cross -> lead uppercut, the named rule does not.
        var cross = Moves.Get(FighterState.Cross);
        var sim = new Sim(Moves);
        sim.Step(Sim.Press(FighterState.Cross));
        sim.RunTo(cross.StartupFrames + cross.ActiveFrames);
        sim.Step(Sim.Press(LeadUppercut));
        Assert.Equal(FighterState.Cross, sim.Fighter.State);

        // With namedCancelsOnly off the hand rule decides: cross -> lead uppercut cancels, jab -> lead uppercut does not.
        var loose = TestData.MovesEdited(r => r["combo"]!["namedCancelsOnly"] = false);
        var a = new Sim(loose);
        a.Step(Sim.Press(FighterState.Cross));
        a.RunTo(cross.StartupFrames + cross.ActiveFrames);
        a.Step(Sim.Press(LeadUppercut));
        Assert.Equal(LeadUppercut, a.Fighter.State);

        var jab = loose.Get(FighterState.Jab);
        var b = new Sim(loose);
        b.Step(Sim.Press(FighterState.Jab));
        b.RunTo(jab.StartupFrames + jab.ActiveFrames);
        b.Step(Sim.Press(LeadUppercut));
        Assert.Equal(FighterState.Jab, b.Fighter.State);
    }
}
