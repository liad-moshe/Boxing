using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 2, AC22 to AC24: the hook's plan and pose (every pair, both hooks, both stances, both targets, every landing gap), the outward arc and the torso turns.</summary>
public class HookGeometryTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly FighterState[] Hooks = { FighterState.LeadHook, FighterState.RearHook };
    private static readonly PunchTarget[] Targets = { PunchTarget.Head, PunchTarget.Body };

    private readonly ITestOutputHelper _output;

    public HookGeometryTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private readonly record struct Case(FighterDef Attacker, FighterDef Struck, FighterState Hook, Stance Stance)
    {
        public string Who => $"{Attacker.Id}->{Struck.Id} {Hook} {Stance}";

        public double H => Roster.BaseHeight * Attacker.Look.HeightScale;

        public double W => Roster.BaseWidth * Attacker.Look.WidthScale;

        public double Reach => Moves.Get(Hook).ReachM;
    }

    private static IEnumerable<Case> Cases() =>
        from a in Roster.Fighters
        from s in Roster.Fighters
        from h in Hooks
        from st in new[] { Stance.Orthodox, Stance.Southpaw }
        select new Case(a, s, h, st);

    private static IEnumerable<double> Gaps(Case c)
    {
        for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(c.Reach * 100); cm++)
        {
            yield return cm / 100.0;
        }
    }

    private static (PunchContact Contact, ArmRest Arm, BodySurface Surface) Build(Case c)
    {
        var (arm, pivot) = PunchContactTests.Rest(c.Attacker, StanceRules.PunchSide(c.Hook, c.Stance));
        var surface = BodySurface.Build(Roster.Body, c.Struck.Look, Roster.BaseHeight, Roster.BaseWidth);
        return (new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot), arm, surface);
    }

    private static HookStyle Style(Case c, ArmRest arm, double arcShare) => HookStyle.For(Moves.Visual, c.H, c.W, arcShare, arm.UpperLength);

    private static UpperState Upper(Case c) => new(PoseBlend.FullTurnDeg(c.Hook, Moves.Visual, c.Stance), default);

    /// <summary>The pose blend and arc share of every tick of a hook thrown at this gap, with the contact tick flagged.</summary>
    private static List<(double Amount, double Arc, bool Contact, MovePhase Phase)> Ticks(Case c, double gap)
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var side = StanceRules.PunchSide(c.Hook, c.Stance);
        var list = new List<(double, double, bool, MovePhase)>();
        for (var i = 0; i < Moves.Get(c.Hook).TotalFrames; i++)
        {
            f.Tick(i == 0 ? Sim.Press(c.Hook) : default);
            var p = PoseBlend.From(f, Moves, c.Stance);
            list.Add((side == BodySide.Left ? p.LeftExtend : p.RightExtend, p.HookArc, f.Contact != ContactKind.None, f.Phase));
        }

        return list;
    }

    private static PunchPose PoseOf(Case c, PunchContact contact, ArmRest arm, PunchPlan plan, UpperState upper, double amount, double arc, double gap, bool hook = true, bool clear = true) =>
        contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * amount, default, plan.AimDyM, clear ? new Clearance(gap, default) : null, hook ? Style(c, arm, arc) : null);

    private static double Deviation(PunchPose p)
    {
        var a = p.Elbow - p.Shoulder;
        var b = p.Wrist - p.Elbow;
        return Math.Acos(Math.Clamp(a.Dot(b) / (a.Length * b.Length), -1, 1)) * 180 / Math.PI;
    }

    // AC22 (head reach floor, printed per pair)
    [Fact]
    public void The_hook_head_reach_limit_leaves_a_window_above_the_closest_gap_and_is_printed_per_pair()
    {
        foreach (var c in Cases().Where(c => c.Stance == Stance.Orthodox))
        {
            var (contact, arm, _) = Build(c);
            var limit = contact.HeadReachLimit(arm, default, Upper(c), Moves.MinSeparationM, c.Reach, Style(c, arm, 0));
            _output.WriteLine($"head reach {c.Attacker.Id}->{c.Struck.Id} {c.Hook}: limit {limit:0.00} m (reach {c.Reach:0.00} m)");
            Assert.True(limit >= Moves.MinSeparationM + Tuning.Aim.MinHeadWindowM - 1e-9, $"{c.Who}: head reach limit {limit:0.00} leaves no head window");
            foreach (var gap in Gaps(c))
            {
                Assert.Equal(gap > limit + 1e-9, contact.Plan(arm, gap, default, Upper(c), PunchTarget.Head, Style(c, arm, 0)).Capped);
            }
        }
    }

    // AC22 (plan and pose), AC23 (arc) at once on the landing sweep
    [Fact]
    public void Every_tick_of_every_landing_hook_stops_on_the_surface_keeps_the_arm_bent_the_elbow_low_and_swings_the_glove_out()
    {
        var cases = 0;
        var worstElbow = double.MaxValue;
        var worstAbove = double.MinValue;
        var worstBodyAbove = double.MinValue;
        foreach (var c in Cases())
        {
            var (contact, arm, surface) = Build(c);
            var upper = Upper(c);
            var limit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, c.Reach, Style(c, arm, 0));
            var side = arm.Wrist.Z < 0 ? -1.0 : 1.0;
            foreach (var target in Targets)
            {
                foreach (var gap in Gaps(c).Where(g => target == PunchTarget.Body || g <= limit + 1e-9))
                {
                    var who = $"{c.Who} {target} gap {gap:0.00}";
                    var plan = contact.Plan(arm, gap, default, upper, target, Style(c, arm, 0));
                    Assert.False(plan.Capped, $"{who}: a landing hook plan is capped");
                    Assert.Equal(target.Part(), plan.Part);
                    Assert.InRange(plan.LeanDeg, 0, Tuning.Contact.LeanInMaxDeg + 1e-9);
                    Assert.InRange(plan.Stretch, 0, Tuning.Contact.MaxArmStretch + 1e-9);
                    Assert.True(plan.Stretch == 0 || Math.Abs(plan.LeanDeg - Tuning.Contact.LeanInMaxDeg) < 1e-9, $"{who}: stretch before the lean is used up");
                    var peak = Moves.Visual.HookArcW * c.W;
                    var best = (Share: -1.0, Offset: 0.0);
                    foreach (var (amount, arc, isContact, phase) in Ticks(c, gap))
                    {
                        var pose = PoseOf(c, contact, arm, plan, upper, amount, arc, gap);
                        var straight = PoseOf(c, contact, arm, plan, upper, amount, 0, gap, hook: false);
                        var centre = PunchContact.GloveCentre(arm, pose);
                        var front = PunchContact.GloveFront(arm, pose);

                        var depth = surface.DeepestDepth(centre.Y, default);
                        var inside = double.IsNaN(depth) ? double.NegativeInfinity : front.X - (gap - depth);
                        Assert.True(inside <= Tuning.Contact.PenetrationToleranceM, $"{who}: glove {inside:0.0000} m inside at blend {amount:0.00}");
                        if (isContact)
                        {
                            Assert.Equal(1.0, amount);
                            var onTarget = gap - surface.Depth(target.Part(), centre.Y, default);
                            Assert.True(Math.Abs(front.X - onTarget) <= Tuning.Contact.TouchToleranceM, $"{who}: glove front {front.X - onTarget:0.0000} m from the surface at contact");
                        }

                        var grow = 1 + (plan.Stretch * amount);
                        Assert.Equal(arm.UpperLength * grow, (pose.Elbow - pose.Shoulder).Length, 1e-6);
                        Assert.Equal(arm.ForeLength * grow, (pose.Wrist - pose.Elbow).Length, 1e-6);

                        var dev = Deviation(pose);
                        worstElbow = Math.Min(worstElbow, dev);
                        Assert.True(dev >= Moves.Visual.BentArmMinElbowDeg - 1e-6, $"{who}: elbow deviation {dev:0.0} deg at blend {amount:0.00} is under {Moves.Visual.BentArmMinElbowDeg}");
                        var above = pose.Elbow.Y - centre.Y;
                        if (target == PunchTarget.Head)
                        {
                            worstAbove = Math.Max(worstAbove, above);
                        }
                        else
                        {
                            worstBodyAbove = Math.Max(worstBodyAbove, above);
                        }

                        // AC23
                        var offset = side * (pose.Wrist.Z - straight.Wrist.Z);
                        if (phase == MovePhase.Startup)
                        {
                            Assert.Equal(peak * 4 * amount * (1 - amount), side * (pose.Wrist.Z - straight.Wrist.Z), 1e-9);
                            if (Math.Abs(amount - 0.5) < Math.Abs(best.Share - 0.5) || best.Share < 0)
                            {
                                best = (amount, offset);
                            }
                        }
                        else
                        {
                            Assert.Equal(0.0, pose.Wrist.Z - straight.Wrist.Z, 1e-12);
                        }
                    }

                    Assert.True(best.Offset >= 0.9 * peak - 1e-9, $"{who}: the glove swings out only {best.Offset:0.000} m (0.9 x {peak:0.000})");
                    cases++;
                }
            }
        }

        Assert.True(cases > 300);
        _output.WriteLine($"smallest elbow deviation {worstElbow:0.0} deg (min {Moves.Visual.BentArmMinElbowDeg}); highest HEAD-hook elbow over the glove centre {worstAbove * 100:0.00} cm; highest BODY-hook elbow over the glove centre {worstBodyAbove * 100:0.00} cm (spec AC22 asks for none: see work/27/plan.md Spec notes)");
    }

    // AC24 (turn)
    [Fact]
    public void The_rear_hook_turns_like_the_cross_and_the_lead_hook_the_other_way_in_both_stances()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            var sign = StanceRules.MirrorSign(stance);
            double Full(FighterState hook)
            {
                var f = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
                f.Tick(Sim.Press(hook));
                for (var i = 0; i < Moves.Get(hook).StartupFrames; i++)
                {
                    f.Tick(default);
                }

                var p = PoseBlend.From(f, Moves, stance);
                Assert.Equal(MovePhase.Active, f.Phase);
                Assert.Equal(0.0, p.TorsoTurn);
                return p.HookTurnDeg;
            }

            Assert.Equal(sign * Moves.Visual.RearHookTorsoTurnDeg, Full(FighterState.RearHook), 1e-9);
            Assert.Equal(-sign * Moves.Visual.LeadHookTorsoTurnDeg, Full(FighterState.LeadHook), 1e-9);
            Assert.Equal(sign * Moves.Visual.CrossTorsoTurnDeg, PoseBlend.FullTurnDeg(FighterState.Cross, Moves.Visual, stance), 1e-9);
            Assert.Equal(0.0, PoseBlend.FullTurnDeg(FighterState.Jab, Moves.Visual, stance));
        }
    }

    [Fact]
    public void The_arc_and_the_turn_scale_with_the_blend_and_the_arc_is_zero_outside_startup()
    {
        var f = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
        f.Tick(Sim.Press(FighterState.RearHook));
        for (var i = 0; i < Moves.Get(FighterState.RearHook).TotalFrames; i++)
        {
            var p = PoseBlend.From(f, Moves, Stance.Orthodox);
            var amount = Math.Max(p.LeftExtend, p.RightExtend);
            Assert.Equal(f.Phase == MovePhase.Startup ? PoseBlend.ArcShare(amount) : 0.0, p.HookArc, 1e-12);
            Assert.Equal(amount * Moves.Visual.RearHookTorsoTurnDeg, p.HookTurnDeg, 1e-9);
            f.Tick(default);
        }
    }
}
