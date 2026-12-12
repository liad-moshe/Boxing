using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #27 step 3, AC33 and AC34: the uppercut's plan and pose (every pair, both uppercuts, both stances, both targets, every landing gap): contact, the bent arm, the
/// elbow hint, the chin aim, the dip-and-rise path with the legal floor, and the torso turn of AC35.
/// </summary>
public class UppercutGeometryTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly FighterState[] Uppercuts = { FighterState.LeadUppercut, FighterState.RearUppercut };
    private static readonly PunchTarget[] Targets = { PunchTarget.Head, PunchTarget.Body };

    private readonly ITestOutputHelper _output;

    public UppercutGeometryTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private readonly record struct Case(FighterDef Attacker, FighterDef Struck, FighterState Move, Stance Stance)
    {
        public string Who => $"{Attacker.Id}->{Struck.Id} {Move} {Stance}";

        public string Pair => $"{Attacker.Id}->{Struck.Id}";

        public double H => Roster.BaseHeight * Attacker.Look.HeightScale;

        public double Reach => Moves.Get(Move).ReachM;
    }

    private static IEnumerable<Case> Cases() =>
        from a in Roster.Fighters
        from s in Roster.Fighters
        from u in Uppercuts
        from st in new[] { Stance.Orthodox, Stance.Southpaw }
        select new Case(a, s, u, st);

    private static IEnumerable<double> Gaps(Case c)
    {
        for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(c.Reach * 100); cm++)
        {
            yield return cm / 100.0;
        }
    }

    private static (PunchContact Contact, ArmRest Arm, BodySurface Surface) Build(Case c)
    {
        var (arm, pivot) = PunchContactTests.Rest(c.Attacker, StanceRules.PunchSide(c.Move, c.Stance));
        var surface = BodySurface.Build(Roster.Body, c.Struck.Look, Roster.BaseHeight, Roster.BaseWidth);
        return (new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot), arm, surface);
    }

    /// <summary>The style of an uppercut: the plan is solved with the path off (Startup false), a pose with the path on in Startup and the plan's height.</summary>
    private static HookStyle Style(Case c, PunchContact contact, ArmRest arm, bool startup, PunchPlan? plan = null, StruckPose struck = default)
    {
        var style = HookStyle.ForUppercut(Moves.Visual, c.H, arm.UpperLength, contact.LegalFloorY(arm, struck), startup);
        return plan is { } p ? style.WithPlan(p) : style;
    }

    private static UpperState Upper(Case c) => new(PoseBlend.FullTurnDeg(c.Move, Moves.Visual, c.Stance), default);

    /// <summary>The pose blend and phase of every tick of an uppercut thrown at this gap, with the contact tick flagged.</summary>
    private static List<(double Amount, bool Contact, MovePhase Phase)> Ticks(Case c, double gap)
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var side = StanceRules.PunchSide(c.Move, c.Stance);
        var list = new List<(double, bool, MovePhase)>();
        for (var i = 0; i < Moves.Get(c.Move).TotalFrames; i++)
        {
            f.Tick(i == 0 ? Sim.Press(c.Move) : default);
            var p = PoseBlend.From(f, Moves, c.Stance);
            list.Add((side == BodySide.Left ? p.LeftExtend : p.RightExtend, f.Contact != ContactKind.None, f.Phase));
        }

        return list;
    }

    private static PunchPose PoseOf(Case c, PunchContact contact, ArmRest arm, PunchPlan plan, UpperState upper, double amount, MovePhase phase, double gap, bool clear = true) =>
        contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * amount, default, plan.AimDyM, clear ? new Clearance(gap, default) : null, Style(c, contact, arm, phase == MovePhase.Startup, plan));

    private static double Deviation(PunchPose p)
    {
        var a = p.Elbow - p.Shoulder;
        var b = p.Wrist - p.Elbow;
        return Math.Acos(Math.Clamp(a.Dot(b) / (a.Length * b.Length), -1, 1)) * 180 / Math.PI;
    }

    // AC33 (head reach floor of head-body AC17(a), printed per pair)
    [Fact]
    public void The_uppercut_head_reach_limit_leaves_a_window_above_the_closest_gap_and_is_printed_per_pair()
    {
        foreach (var c in Cases().Where(c => c.Stance == Stance.Orthodox))
        {
            var (contact, arm, _) = Build(c);
            var style = Style(c, contact, arm, false);
            var limit = contact.HeadReachLimit(arm, default, Upper(c), Moves.MinSeparationM, c.Reach, style);
            _output.WriteLine($"head reach {c.Pair} {c.Move}: limit {limit:0.00} m (reach {c.Reach:0.00} m)");
            Assert.True(limit >= Moves.MinSeparationM + Tuning.Aim.MinHeadWindowM - 1e-9, $"{c.Who}: head reach limit {limit:0.00} leaves no head window");
            foreach (var gap in Gaps(c))
            {
                Assert.Equal(gap > limit + 1e-9, contact.Plan(arm, gap, default, Upper(c), PunchTarget.Head, style).Capped);
            }
        }
    }

    // AC33: plan and pose at every tick of every landing uppercut; AC34: legal height and its margin, the aim height, the hint
    [Fact]
    public void Every_tick_of_every_landing_uppercut_stops_on_the_surface_keeps_the_arm_bent_the_hint_low_the_chin_aim_and_the_glove_above_the_torso_bottom()
    {
        var cases = 0;
        var worstElbow = double.MaxValue;
        var highestElbow = new Dictionary<PunchTarget, double> { [PunchTarget.Head] = double.MinValue, [PunchTarget.Body] = double.MinValue };
        var margins = new Dictionary<string, double>();
        var clamped = 0;
        foreach (var c in Cases())
        {
            var (contact, arm, surface) = Build(c);
            var upper = Upper(c);
            var limit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, c.Reach, Style(c, contact, arm, false));
            var rest = PunchContact.GloveCentre(arm, contact.Pose(arm, 0, 0, 1, 0, upper.YawDeg, default)).Y;
            var floor = surface.Span(StruckPart.Torso, default).Low;
            foreach (var target in Targets)
            {
                foreach (var gap in Gaps(c).Where(g => target == PunchTarget.Body || g <= limit + 1e-9))
                {
                    var who = $"{c.Who} {target} gap {gap:0.00}";
                    var plan = contact.Plan(arm, gap, default, upper, target, Style(c, contact, arm, false));
                    Assert.False(plan.Capped, $"{who}: a landing uppercut plan is capped");
                    Assert.Equal(target.Part(), plan.Part);
                    Assert.InRange(plan.LeanDeg, 0, Tuning.Contact.LeanInMaxDeg + 1e-9);
                    Assert.InRange(plan.Stretch, 0, Tuning.Contact.MaxArmStretch + 1e-9);
                    Assert.True(plan.Stretch == 0 || Math.Abs(plan.LeanDeg - Tuning.Contact.LeanInMaxDeg) < 1e-9, $"{who}: stretch before the lean is used up");

                    // Head-body AC6 with the uppercut's chin aim: at the aim height or slid toward the resting glove height (never below the body aim).
                    var (low, high) = surface.Span(target.Part(), default);
                    var preferred = contact.AimHeight(target, default, uppercut: true);
                    Assert.InRange(plan.GloveHeightM, low - 1e-6, high + 1e-6);
                    if (Math.Abs(plan.GloveHeightM - preferred) > Tuning.Aim.HeightToleranceM)
                    {
                        Assert.True(target == PunchTarget.Head ? plan.GloveHeightM > preferred : Math.Sign(plan.GloveHeightM - preferred) == Math.Sign(rest - preferred), $"{who}: the aim slid the wrong way");
                        Assert.True(target == PunchTarget.Head || plan.GloveHeightM > preferred, $"{who}: the body glove slid below its aim height");
                    }

                    foreach (var (amount, isContact, phase) in Ticks(c, gap))
                    {
                        var pose = PoseOf(c, contact, arm, plan, upper, amount, phase, gap);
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

                        // The elbow HINT is below the glove centre on every Active tick (a hint rule, not a bound on the solved elbow, which is only printed).
                        if (phase == MovePhase.Active)
                        {
                            Assert.True(pose.Hint.Y < centre.Y, $"{who}: the elbow hint is {pose.Hint.Y - centre.Y:0.000} m above the glove centre");
                        }

                        highestElbow[target] = Math.Max(highestElbow[target], pose.Elbow.Y - centre.Y);

                        // AC34 legal height: the glove's lowest point is at or above the torso bottom on every tick, for the body target and for the head target too.
                        var margin = centre.Y - arm.GloveRadius - floor;
                        Assert.True(margin >= -1e-9, $"{who}: the glove's lowest point is {-margin:0.0000} m below the torso bottom at blend {amount:0.00}");
                        if (target == PunchTarget.Body)
                        {
                            margins[c.Pair] = Math.Min(margins.GetValueOrDefault(c.Pair, double.MaxValue), margin);
                            clamped += margin < 1e-6 ? 1 : 0;
                        }
                    }

                    cases++;
                }
            }
        }

        Assert.True(cases > 300);
        _output.WriteLine($"smallest elbow deviation {worstElbow:0.0} deg (min {Moves.Visual.BentArmMinElbowDeg}); highest solved HEAD-uppercut elbow over the glove centre {highestElbow[PunchTarget.Head] * 100:0.00} cm; highest solved BODY-uppercut elbow over the glove centre {highestElbow[PunchTarget.Body] * 100:0.00} cm (printed, not asserted: the hint rule of the 2026-12-11 clarification)");
        foreach (var (pair, margin) in margins.OrderBy(m => m.Key))
        {
            _output.WriteLine($"legal height {pair}: smallest margin of the body uppercut glove's lowest point over the torso bottom {margin * 100:0.00} cm");
        }

        _output.WriteLine($"body-uppercut ticks held at the legal floor: {clamped}");
    }

    // AC34: the vertical path of every landing uppercut
    [Fact]
    public void The_glove_sinks_to_the_dip_height_at_the_dip_share_then_rises_to_the_plans_height_exactly_at_the_end_of_startup()
    {
        var share = Moves.Visual.UppercutDipShare;
        var floorHits = 0;
        var checkedPaths = 0;
        foreach (var c in Cases())
        {
            var (contact, arm, surface) = Build(c);
            var upper = Upper(c);
            var limit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, c.Reach, Style(c, contact, arm, false));
            var restY = PunchContact.RestGloveHeight(arm);
            foreach (var target in Targets)
            {
                foreach (var gap in Gaps(c).Where((g, i) => (target == PunchTarget.Body || g <= limit + 1e-9) && i % 2 == 0))
                {
                    var plan = contact.Plan(arm, gap, default, upper, target, Style(c, contact, arm, false));
                    var style = Style(c, contact, arm, true, plan);
                    var floorY = contact.LegalFloorY(arm, default);
                    var dip = UppercutPath.DipHeight(restY, plan.GloveHeightM, Moves.Visual.UppercutDipH * c.H, floorY);
                    floorHits += Math.Abs(dip - floorY) < 1e-12 ? 1 : 0;
                    Assert.True(dip >= floorY - 1e-12 && dip <= Math.Min(restY, plan.GloveHeightM), $"{c.Who} {target} gap {gap:0.00}: the dip height {dip:0.000} is outside the floor {floorY:0.000} and the start and end heights");

                    double Centre(double b, bool clear) => PunchContact.GloveCentre(arm, contact.Pose(arm, plan.TravelM, plan.Stretch, b, plan.LeanDeg, upper.YawDeg * b, default, plan.AimDyM, clear ? new Clearance(gap, default) : null, style)).Y;

                    // Dense blends including the dip share exactly, with and without the surface clearance.
                    var grid = Enumerable.Range(0, 101).Select(i => i / 100.0).Append(share).Distinct().OrderBy(b => b).ToList();
                    foreach (var clear in new[] { false, true })
                    {
                        var heights = grid.Select(b => (B: b, Y: Centre(b, clear))).ToList();
                        foreach (var (b, y) in heights.Where(h => h.B > 0 && h.B < 1))
                        {
                            var wanted = UppercutPath.GloveHeight(b, restY, plan.GloveHeightM, Moves.Visual.UppercutDipH * c.H, share, floorY);
                            Assert.True(Math.Abs(wanted - y) < 1e-6, $"{c.Who} {target} gap {gap:0.00} b {b:0.000} clear {clear}: want {wanted:0.0000} got {y:0.0000} (rest {restY:0.000} plan {plan.GloveHeightM:0.000} lean {plan.LeanDeg:0.0} stretch {plan.Stretch:0.000} travel {plan.TravelM:0.000})");
                        }

                        for (var i = 1; i < heights.Count; i++)
                        {
                            var (b, y) = heights[i];
                            var step = y - heights[i - 1].Y;
                            if (b <= share + 1e-12)
                            {
                                Assert.True(step <= 1e-6, $"{c.Who} {target} gap {gap:0.00}: the glove rises ({step:0.0000} m) at blend {b:0.00} before the dip share");
                            }
                            else
                            {
                                Assert.True(step >= -1e-6, $"{c.Who} {target} gap {gap:0.00}: the glove sinks ({step:0.0000} m) at blend {b:0.00} after the dip share");
                            }
                        }

                        Assert.Equal(dip, heights.First(h => Math.Abs(h.B - share) < 1e-12).Y, 1e-6);
                        Assert.Equal(dip, heights.Min(h => h.Y), 1e-6);
                    }

                    // Blend 0 is the rest pose; blend 1 is the plan.
                    Assert.Equal(restY, Centre(0, false), 1e-9);
                    Assert.Equal(plan.GloveHeightM, Centre(1, false), 1e-9);
                    checkedPaths++;
                }
            }
        }

        Assert.True(checkedPaths > 150);
        _output.WriteLine($"{checkedPaths} paths checked, {floorHits} of them with the dip held at the legal floor");
    }

    [Fact]
    public void The_path_is_arithmetic_a_smooth_dip_then_a_smooth_rise_and_the_dip_never_leaves_the_floor_or_the_start_and_end_heights()
    {
        // rest 1.40, plan 1.50, dip 0.10: lowest 1.30 at the share.
        Assert.Equal(1.30, UppercutPath.DipHeight(1.40, 1.50, 0.10, 1.00), 1e-12);
        Assert.Equal(1.40, UppercutPath.GloveHeight(0, 1.40, 1.50, 0.10, 0.4, 1.00), 1e-12);
        Assert.Equal(1.30, UppercutPath.GloveHeight(0.4, 1.40, 1.50, 0.10, 0.4, 1.00), 1e-12);
        Assert.Equal(1.50, UppercutPath.GloveHeight(1, 1.40, 1.50, 0.10, 0.4, 1.00), 1e-12);

        // The floor holds the dip up, and a floor above the start or end height never makes the glove rise before it sinks.
        Assert.Equal(1.35, UppercutPath.DipHeight(1.40, 1.50, 0.10, 1.35), 1e-12);
        Assert.Equal(1.40, UppercutPath.DipHeight(1.40, 1.50, 0.10, 1.45), 1e-12);
        Assert.Equal(1.0, UppercutPath.Smooth(2.0));
        Assert.Equal(0.5, UppercutPath.Smooth(0.5), 1e-12);
    }

    // AC35 (turn)
    [Fact]
    public void The_rear_uppercut_turns_like_the_cross_and_the_lead_uppercut_the_other_way_in_both_stances_and_nothing_swings_out()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            var sign = StanceRules.MirrorSign(stance);
            PoseBlend Full(FighterState uppercut)
            {
                var f = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
                f.Tick(Sim.Press(uppercut));
                for (var i = 0; i < Moves.Get(uppercut).StartupFrames; i++)
                {
                    f.Tick(default);
                }

                Assert.Equal(MovePhase.Active, f.Phase);
                return PoseBlend.From(f, Moves, stance);
            }

            var rear = Full(FighterState.RearUppercut);
            var lead = Full(FighterState.LeadUppercut);
            Assert.Equal(sign * Moves.Visual.RearUppercutTorsoTurnDeg, rear.HookTurnDeg, 1e-9);
            Assert.Equal(-sign * Moves.Visual.LeadUppercutTorsoTurnDeg, lead.HookTurnDeg, 1e-9);
            Assert.Equal(0.0, rear.TorsoTurn);
            Assert.Equal(0.0, rear.HookArc);
            Assert.Equal(0.0, lead.HookArc);
        }
    }

    [Fact]
    public void The_turn_scales_with_the_blend_and_an_uppercut_has_no_arc_in_any_phase()
    {
        var f = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
        f.Tick(Sim.Press(FighterState.RearUppercut));
        for (var i = 0; i < Moves.Get(FighterState.RearUppercut).TotalFrames; i++)
        {
            var p = PoseBlend.From(f, Moves, Stance.Orthodox);
            var amount = Math.Max(p.LeftExtend, p.RightExtend);
            Assert.Equal(0.0, p.HookArc);
            Assert.Equal(amount * Moves.Visual.RearUppercutTorsoTurnDeg, p.HookTurnDeg, 1e-9);
            f.Tick(default);
        }
    }
}
