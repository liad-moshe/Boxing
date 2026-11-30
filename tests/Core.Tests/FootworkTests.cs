using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

public class FootworkTests
{
    private const double Eps = 1e-9;

    private static readonly FootworkTuning T = TestData.Footwork();
    private static readonly double CrossTurn = TestData.Moves().Visual.CrossTorsoTurnDeg;
    private static readonly double W = T.Step.CycleDistanceM / (T.Step.CycleDistanceM + T.Step.MaxGapWideningM);

    public static IEnumerable<object[]> Stances() => new[] { new object[] { Stance.Orthodox }, new object[] { Stance.Southpaw } };

    private static Footwork Make(Stance stance) => new(T, stance, CrossTurn);

    private static FootPose Lead(FootworkPose p, Stance s) => StanceRules.LeadSide(s) == BodySide.Left ? p.Left : p.Right;

    private static FootPose Rear(FootworkPose p, Stance s) => StanceRules.LeadSide(s) == BodySide.Left ? p.Right : p.Left;

    private static double S1(double u) => Math.Min(u / W, 1.0);

    private static double S2(double u) => Math.Clamp((u - (1 - W)) / W, 0.0, 1.0);

    private static PoseBlend Guard(double g) => new(0, 0, 0, g, 0, EvadeSide.None);

    // ---- AC3, AC4: idle bounce and guard ----

    [Fact]
    public void Rest_pose_at_tick_zero_is_all_zero()
    {
        Assert.Equal(default, Make(Stance.Orthodox).Step(0, default, 0));
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Bounce_peaks_at_half_period_and_returns(Stance stance)
    {
        var fw = Make(stance);
        var period = T.Idle.BouncePeriodFrames;
        Assert.Equal(T.Idle.BounceH, fw.Step(0, default, period / 2).HipDrop, 9);
        Assert.Equal(default, fw.Step(0, default, period));
        var max = 0.0;
        for (var tick = 0; tick <= period * 3; tick++)
        {
            var p = fw.Step(0, default, tick);
            Assert.InRange(p.HipDrop, 0.0, T.Idle.BounceH + Eps);
            max = Math.Max(max, p.HipDrop);
            Assert.Equal(default, p.Left);
            Assert.Equal(default, p.Right);
            Assert.Equal(0.0, p.HipShiftForward);
            Assert.Equal(0.0, p.HipShiftSide);
            Assert.Equal(0.0, p.PelvisYawDeg);
        }

        Assert.Equal(T.Idle.BounceH, max, 9);
    }

    [Fact]
    public void Guard_sinks_the_hips_and_calms_the_bounce()
    {
        var half = T.Idle.BouncePeriodFrames / 2;
        var full = Make(Stance.Orthodox).Step(0, Guard(1), half).HipDrop;
        Assert.Equal(T.Guard.CrouchH + (T.Idle.BounceH * T.Guard.BounceShare), full, 9);
        var mid = Make(Stance.Orthodox).Step(0, Guard(0.5), half).HipDrop;
        Assert.Equal((T.Guard.CrouchH * 0.5) + (T.Idle.BounceH * (1 - (0.5 * (1 - T.Guard.BounceShare)))), mid, 9);
    }

    // ---- AC5, AC7: walking ----

    private static Footwork WalkTo(Stance stance, double distance, int direction, int ticks = 1)
    {
        var fw = Make(stance);
        for (var i = 0; i < ticks; i++)
        {
            fw.Step(direction * distance / ticks, default, 0);
        }

        return fw;
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Walking_one_cycle_returns_the_feet_and_follows_the_formulas(Stance stance)
    {
        var d = T.Step.CycleDistanceM;
        foreach (var steps in new[] { 1, 7, 45 })
        {
            var fw = Make(stance);
            for (var i = 0; i < steps; i++)
            {
                var p = fw.Step(d / steps, default, 0);
                var u = fw.StridePhase;
                if (i == steps - 1)
                {
                    Assert.Equal(0.0, Lead(p, stance).Forward, 9);
                    Assert.Equal(0.0, Rear(p, stance).Forward, 9);
                    continue;
                }

                Assert.Equal(d * (S1(u) - u), Lead(p, stance).Forward, 9);
                Assert.Equal(d * (S2(u) - u), Rear(p, stance).Forward, 9);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Lift_peaks_in_the_middle_of_each_swing(Stance stance)
    {
        var d = T.Step.CycleDistanceM;
        var a = Make(stance).Step(d * W / 2, default, 0);
        Assert.Equal(T.Step.LiftH, Lead(a, stance).Lift, 9);
        var b = Make(stance).Step(d * (1 - (W / 2)), default, 0);
        Assert.Equal(T.Step.LiftH, Rear(b, stance).Lift, 9);
        var start = Make(stance).Step(0.0001 * d, default, 0);
        Assert.True(Lead(start, stance).Lift < 1e-3);
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Forward_lead_foot_first_backward_rear_foot_first_and_feet_never_cross(Stance stance)
    {
        var d = T.Step.CycleDistanceM;
        var early = Make(stance).Step(0.02, default, 0);
        Assert.True(Lead(early, stance).Lift > 0 && Rear(early, stance).Lift == 0, "forward: lead swings first");
        var late = Make(stance).Step(d * 0.95, default, 0);
        Assert.True(Rear(late, stance).Lift > 0 && Lead(late, stance).Lift == 0, "forward: rear finishes last");

        var back = Make(stance).Step(-0.02, default, 0);
        Assert.True(Rear(back, stance).Lift > 0 && Lead(back, stance).Lift == 0, "backward: rear swings first");

        foreach (var direction in new[] { 1, -1 })
        {
            var fw = Make(stance);
            var widest = 0.0;
            for (var i = 0; i < 200; i++)
            {
                var q = fw.Step(direction * 0.01, default, 0);
                var gap = Lead(q, stance).Forward - Rear(q, stance).Forward;
                Assert.True(gap >= -Eps, "the feet crossed");
                Assert.True(gap <= T.Step.MaxGapWideningM + Eps, "the stance opened too far");
                widest = Math.Max(widest, gap);
            }

            Assert.Equal(T.Step.MaxGapWideningM, widest, 2);
            var exact = Make(stance).Step(direction * d * (1 - W), default, 0);
            Assert.Equal(T.Step.MaxGapWideningM, Lead(exact, stance).Forward - Rear(exact, stance).Forward, 9);
        }
    }

    [Fact]
    public void Same_distance_gives_the_same_pose_whatever_the_speed()
    {
        var moves = TestData.Moves();
        var fast = moves.WalkSpeedMps / moves.TickRate;
        var slow = fast * moves.GuardMoveSpeedMultiplier;
        var distance = fast * 20;
        var a = Make(Stance.Orthodox);
        FootworkPose pa = default;
        for (var i = 0; i < 20; i++)
        {
            pa = a.Step(fast, default, 0);
        }

        var b = Make(Stance.Orthodox);
        var left = distance;
        FootworkPose pb = default;
        while (left > 1e-12)
        {
            var move = Math.Min(slow, left);
            pb = b.Step(move, default, 0);
            left -= move;
        }

        Assert.Equal(pa.Left.Forward, pb.Left.Forward, 9);
        Assert.Equal(pa.Right.Forward, pb.Right.Forward, 9);
        Assert.Equal(pa.Left.Lift, pb.Left.Lift, 9);
        Assert.Equal(pa.Right.Lift, pb.Right.Lift, 9);
    }

    // ---- AC6: planted feet stay fixed in the world ----

    [Theory]
    [MemberData(nameof(Stances))]
    public void Planted_foot_does_not_slide(Stance stance)
    {
        foreach (var (direction, speed) in new[] { (1, 1.6 / 60), (-1, 1.6 / 60), (1, 0.4 * 1.6 / 60), (-1, 0.7 * 1.6 / 60) })
        {
            var fw = Make(stance);
            var prevU = 0.0;
            var prevLead = 0.0;
            var prevRear = 0.0;
            var planted = 0;
            for (var i = 0; i < 400; i++)
            {
                var p = fw.Step(direction * speed, default, 0);
                var u = fw.StridePhase;
                var lead = Lead(p, stance);
                var rear = Rear(p, stance);
                var first = direction > 0 ? lead : rear;
                var second = direction > 0 ? rear : lead;
                var prevFirst = direction > 0 ? prevLead : prevRear;
                var prevSecond = direction > 0 ? prevRear : prevLead;
                if (i > 0 && u >= prevU)
                {
                    if (u > W && prevU > W)
                    {
                        Assert.Equal(0.0, first.Lift);
                        Assert.True(Math.Abs(first.Forward - prevFirst + (direction * speed)) < 1e-6, "first foot slid");
                        planted++;
                    }

                    if (u < 1 - W && prevU < 1 - W)
                    {
                        Assert.Equal(0.0, second.Lift);
                        Assert.True(Math.Abs(second.Forward - prevSecond + (direction * speed)) < 1e-6, "second foot slid");
                        planted++;
                    }
                }

                prevU = u;
                prevLead = lead.Forward;
                prevRear = rear.Forward;
            }

            Assert.True(planted > 100);
        }
    }

    [Fact]
    public void A_boxer_that_does_not_move_never_steps()
    {
        var fw = Make(Stance.Orthodox);
        for (var tick = 0; tick < 2000; tick++)
        {
            var p = fw.Step(0, default, tick);
            Assert.Equal(default, p.Left);
            Assert.Equal(default, p.Right);
        }
    }

    // ---- AC9: settle ----

    [Theory]
    [MemberData(nameof(Stances))]
    public void Stopping_eases_the_feet_home_in_settle_frames(Stance stance)
    {
        foreach (var distance in new[] { 0.05, 0.2, 0.35, 0.5, 0.58 })
        {
            foreach (var direction in new[] { 1, -1 })
            {
                var fw = WalkTo(stance, distance, direction, 5);
                var prev = fw.Step(0, default, 0);
                for (var i = 1; i < T.Step.SettleFrames; i++)
                {
                    var p = fw.Step(0, default, 0);
                    Assert.True(Math.Abs(p.Left.Forward) <= Math.Abs(prev.Left.Forward) + Eps);
                    Assert.True(Math.Abs(p.Right.Forward) <= Math.Abs(prev.Right.Forward) + Eps);
                    Assert.True(p.Left.Lift <= prev.Left.Lift + Eps);
                    prev = p;
                }

                var last = fw.Step(0, default, 0);
                Assert.Equal(0.0, last.Left.Forward, 6);
                Assert.Equal(0.0, last.Right.Forward, 6);
                Assert.Equal(0.0, last.Left.Lift, 6);
                Assert.Equal(0.0, last.Right.Lift, 6);
                Assert.Equal(0.0, fw.StridePhase);
            }
        }
    }

    [Fact]
    public void Walking_again_during_the_settle_reverses_the_blend()
    {
        var fw = WalkTo(Stance.Orthodox, 0.3, 1, 5);
        var a = fw.Step(0, default, 0);
        var b = fw.Step(0, default, 0);
        Assert.True(Math.Abs(b.Left.Forward) < Math.Abs(a.Left.Forward));
        var c = fw.Step(0.0001, default, 0);
        Assert.True(Math.Abs(c.Left.Forward) > Math.Abs(b.Left.Forward));
    }

    [Fact]
    public void Idle_bounce_blends_out_while_walking_and_back_in_after()
    {
        var fw = Make(Stance.Orthodox);
        var half = T.Idle.BouncePeriodFrames / 2;
        var rest = fw.Step(0, default, half).HipDrop;
        for (var i = 0; i < T.Step.SettleFrames + 2; i++)
        {
            fw.Step(0.02, default, half);
        }

        Assert.Equal(0.0, fw.Step(0.02, default, half).HipDrop, 9);
        for (var i = 0; i < T.Step.SettleFrames + 2; i++)
        {
            fw.Step(0, default, half);
        }

        Assert.Equal(rest, fw.Step(0, default, half).HipDrop, 9);
    }

    // ---- AC11, AC12: weight shift ----

    [Theory]
    [MemberData(nameof(Stances))]
    public void Jab_shifts_weight_and_leaves_the_feet(Stance stance)
    {
        var lead = StanceRules.LeadSide(stance);
        var jab = new PoseBlend(lead == BodySide.Left ? 1 : 0, lead == BodySide.Right ? 1 : 0, 0, 0, 0, EvadeSide.None);
        var p = Held(Make(stance), jab);
        Assert.Equal(T.Jab.HipShiftForwardH, p.HipShiftForward, 9);
        Assert.Equal(T.Jab.HipDropH, p.HipDrop, 9);
        Assert.Equal(default, p.Left);
        Assert.Equal(default, p.Right);
        Assert.Equal(0.0, p.PelvisYawDeg);
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Cross_pivots_the_rear_foot_and_turns_the_pelvis_with_the_torso(Stance stance)
    {
        var sign = StanceRules.MirrorSign(stance);
        var rear = StanceRules.RearSide(stance);
        var cross = new PoseBlend(rear == BodySide.Left ? 1 : 0, rear == BodySide.Right ? 1 : 0, sign, 0, 0, EvadeSide.None);
        var p = Held(Make(stance), cross);
        var rearFoot = Rear(p, stance);
        var leadFoot = Lead(p, stance);
        Assert.Equal(sign * T.Cross.RearFootPivotDeg, rearFoot.YawDeg, 9);
        Assert.Equal(T.Cross.RearHeelLiftDeg, rearFoot.HeelLiftDeg, 9);
        Assert.Equal(0.0, leadFoot.YawDeg);
        Assert.Equal(0.0, leadFoot.HeelLiftDeg);
        Assert.Equal(0.0, rearFoot.Forward);
        Assert.Equal(sign * T.Cross.HipTurnShare * CrossTurn, p.PelvisYawDeg, 9);
        Assert.Equal(T.Cross.HipShiftForwardH, p.HipShiftForward, 9);
        Assert.Equal(T.Cross.HipDropH, p.HipDrop, 9);
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Slip_shifts_toward_the_own_side_in_both_stances(Stance stance)
    {
        var left = Held(Make(stance), new PoseBlend(0, 0, 0, 0, 1, EvadeSide.Left));
        var right = Held(Make(stance), new PoseBlend(0, 0, 0, 0, 1, EvadeSide.Right));
        Assert.Equal(-T.Slip.HipShiftSideW, left.HipShiftSide, 9);
        Assert.Equal(T.Slip.HipShiftSideW, right.HipShiftSide, 9);
        Assert.Equal(T.Slip.HipDropH, left.HipDrop, 9);
        Assert.Equal(default, left.Left);
        Assert.Equal(default, right.Right);
    }

    [Fact]
    public void Slip_dip_plus_hip_drop_keeps_the_head_drop_of_the_data()
    {
        var visual = TestData.Moves().Visual;
        var fw = Make(Stance.Orthodox);
        var p = fw.Step(0, new PoseBlend(0, 0, 0, 0, 1, EvadeSide.Left), 0);
        Assert.Equal(visual.SlipHeadDropH, p.HipDrop + fw.UpperDipH(visual.SlipHeadDropH, 1), 9);
        Assert.Equal(0.0, fw.UpperDipH(visual.SlipHeadDropH, 0), 9);
    }

    // ---- AC13: mirror ----

    [Fact]
    public void Southpaw_is_the_mirror_of_orthodox_over_a_mixed_script()
    {
        var orthodox = Make(Stance.Orthodox);
        var southpaw = Make(Stance.Southpaw);
        for (var tick = 0; tick < 600; tick++)
        {
            var walked = tick < 150 ? 0.02 : tick < 220 ? 0 : tick < 300 ? -0.015 : 0;
            var a = (tick % 40) / 40.0;
            var mode = (tick / 60) % 5;
            var ortho = mode switch
            {
                1 => new PoseBlend(a, 0, 0, 0, 0, EvadeSide.None),
                2 => new PoseBlend(0, a, a, 0, 0, EvadeSide.None),
                3 => new PoseBlend(0, 0, 0, a, 0, EvadeSide.None),
                4 => new PoseBlend(0, 0, 0, 0, a, tick % 2 == 0 ? EvadeSide.Left : EvadeSide.Right),
                _ => default,
            };
            var south = mode switch
            {
                1 => new PoseBlend(0, a, 0, 0, 0, EvadeSide.None),
                2 => new PoseBlend(a, 0, -a, 0, 0, EvadeSide.None),
                _ => ortho,
            };
            var o = orthodox.Step(walked, ortho, tick);
            var s = southpaw.Step(walked, south, tick);
            Assert.Equal(o.HipDrop, s.HipDrop, 9);
            Assert.Equal(o.HipShiftForward, s.HipShiftForward, 9);
            Assert.Equal(o.HipShiftSide, s.HipShiftSide, 9);
            Assert.Equal(-o.PelvisYawDeg, s.PelvisYawDeg, 9);
            AssertMirrored(o.Left, s.Right);
            AssertMirrored(o.Right, s.Left);
        }
    }

    private static void AssertMirrored(FootPose orthodox, FootPose southpaw)
    {
        Assert.Equal(orthodox.Forward, southpaw.Forward, 9);
        Assert.Equal(orthodox.Lift, southpaw.Lift, 9);
        Assert.Equal(-orthodox.YawDeg, southpaw.YawDeg, 9);
        Assert.Equal(orthodox.HeelLiftDeg, southpaw.HeelLiftDeg, 9);
    }

    // ---- AC21 to AC23: transition smoothing ----

    private static readonly int Frames = T.Smoothing.TransitionFrames;

    /// <summary>Holds one input for twice the transition time (tick 0 for the bounce) and returns the last pose (AC21).</summary>
    private static FootworkPose Held(Footwork fw, PoseBlend pose)
    {
        FootworkPose last = default;
        for (var i = 0; i < 2 * Frames; i++)
        {
            last = fw.Step(0, pose, 0);
        }

        return last;
    }

    private static PoseBlend Cross(Stance stance, double a)
    {
        var rear = StanceRules.RearSide(stance);
        return new PoseBlend(rear == BodySide.Left ? a : 0, rear == BodySide.Right ? a : 0, StanceRules.MirrorSign(stance) * a, 0, 0, EvadeSide.None);
    }

    private static PoseBlend Jab(Stance stance, double a)
    {
        var lead = StanceRules.LeadSide(stance);
        return new PoseBlend(lead == BodySide.Left ? a : 0, lead == BodySide.Right ? a : 0, 0, 0, 0, EvadeSide.None);
    }

    private static PoseBlend Slip(double a, EvadeSide side) => new(0, 0, 0, 0, a, side);

    private static void AssertStep(FootworkPose a, FootworkPose b, Stance stance)
    {
        var forwardLimit = Math.Max(T.Jab.HipShiftForwardH, T.Cross.HipShiftForwardH) / Frames;
        Assert.True(Math.Abs(b.HipShiftSide - a.HipShiftSide) <= (T.Slip.HipShiftSideW / Frames) + Eps, "sideways shift jumped");
        Assert.True(Math.Abs(b.HipShiftForward - a.HipShiftForward) <= forwardLimit + Eps, "forward shift jumped");
        Assert.True(Math.Abs(b.PelvisYawDeg - a.PelvisYawDeg) <= (T.Cross.HipTurnShare * CrossTurn / Frames) + Eps, "pelvis yaw jumped");
        Assert.True(Math.Abs(Rear(b, stance).YawDeg - Rear(a, stance).YawDeg) <= (T.Cross.RearFootPivotDeg / Frames) + Eps, "foot yaw jumped");
        Assert.True(Math.Abs(Rear(b, stance).HeelLiftDeg - Rear(a, stance).HeelLiftDeg) <= (T.Cross.RearHeelLiftDeg / Frames) + Eps, "heel lift jumped");
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Held_input_reaches_the_steady_state_after_the_transition_time(Stance stance)
    {
        var s = StanceRules.MirrorSign(stance);
        var cross = Held(Make(stance), Cross(stance, 1));
        Assert.Equal(s * T.Cross.RearFootPivotDeg, Rear(cross, stance).YawDeg, 9);
        Assert.Equal(T.Cross.RearHeelLiftDeg, Rear(cross, stance).HeelLiftDeg, 9);
        Assert.Equal(s * T.Cross.HipTurnShare * CrossTurn, cross.PelvisYawDeg, 9);
        Assert.Equal(T.Cross.HipShiftForwardH, cross.HipShiftForward, 9);
        Assert.Equal(T.Jab.HipShiftForwardH, Held(Make(stance), Jab(stance, 1)).HipShiftForward, 9);
        Assert.Equal(-T.Slip.HipShiftSideW, Held(Make(stance), Slip(1, EvadeSide.Left)).HipShiftSide, 9);
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void The_first_tick_of_a_full_cross_moves_each_channel_by_at_most_its_limit(Stance stance)
    {
        var p = Make(stance).Step(0, Cross(stance, 1), 0);
        AssertStep(default, p, stance);
        Assert.True(Math.Abs(p.PelvisYawDeg) > 0, "smoothing froze the pelvis");
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Slip_then_the_opposite_cross_changes_each_channel_slowly_and_ends_on_the_cross_pose(Stance stance)
    {
        foreach (var rampTicks in new[] { 1, 10 })
        {
            var fw = Make(stance);
            var prev = Held(fw, Slip(1, EvadeSide.Left));
            for (var i = 1; i <= 4 * Frames; i++)
            {
                var a = Math.Min(1.0, (double)i / rampTicks);
                var p = fw.Step(0, Cross(stance, a), 0);
                AssertStep(prev, p, stance);
                prev = p;
            }

            var target = Held(Make(stance), Cross(stance, 1));
            Assert.Equal(target.HipShiftSide, prev.HipShiftSide, 9);
            Assert.Equal(target.HipShiftForward, prev.HipShiftForward, 9);
            Assert.Equal(target.PelvisYawDeg, prev.PelvisYawDeg, 9);
            Assert.Equal(Rear(target, stance).YawDeg, Rear(prev, stance).YawDeg, 9);
            Assert.Equal(Rear(target, stance).HeelLiftDeg, Rear(prev, stance).HeelLiftDeg, 9);
        }
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Slip_right_then_jab_obeys_the_limits_and_never_overshoots(Stance stance)
    {
        var fw = Make(stance);
        var prev = Held(fw, Slip(1, EvadeSide.Right));
        for (var i = 0; i < 3 * Frames; i++)
        {
            var p = fw.Step(0, Jab(stance, 1), 0);
            AssertStep(prev, p, stance);
            Assert.InRange(p.HipShiftSide, -Eps, T.Slip.HipShiftSideW + Eps);
            Assert.True(p.HipShiftSide <= prev.HipShiftSide + Eps, "sideways shift moved the wrong way");
            Assert.InRange(p.HipShiftForward, -Eps, T.Jab.HipShiftForwardH + Eps);
            prev = p;
        }

        Assert.Equal(0.0, prev.HipShiftSide, 9);
        Assert.Equal(T.Jab.HipShiftForwardH, prev.HipShiftForward, 9);
    }

    [Theory]
    [MemberData(nameof(Stances))]
    public void Slip_side_flip_travels_the_full_distance_at_the_limited_rate(Stance stance)
    {
        var fw = Make(stance);
        var prev = Held(fw, Slip(1, EvadeSide.Left));
        var reached = -1;
        for (var i = 1; i <= 3 * Frames; i++)
        {
            var p = fw.Step(0, Slip(1, EvadeSide.Right), 0);
            AssertStep(prev, p, stance);
            Assert.InRange(p.HipShiftSide, -T.Slip.HipShiftSideW - Eps, T.Slip.HipShiftSideW + Eps);
            if (reached < 0 && Math.Abs(p.HipShiftSide - T.Slip.HipShiftSideW) < Eps)
            {
                reached = i;
            }

            prev = p;
        }

        Assert.InRange(reached, 1, 2 * Frames);
    }

    [Fact]
    public void Smoothing_leaves_hip_drop_and_walking_untouched()
    {
        var fw = Make(Stance.Orthodox);
        var p = fw.Step(0.1, Slip(1, EvadeSide.Left), 0);
        Assert.Equal(T.Slip.HipDropH, p.HipDrop, 9);
        Assert.True(Math.Abs(p.Left.Forward) > 0 || Math.Abs(p.Right.Forward) > 0);
    }

    // ---- leg reach ----

    [Fact]
    public void Leg_reach_sinks_the_hip_only_when_the_ankle_is_too_far()
    {
        var hip = new Vec3(0, 1.0, 0);
        Assert.Equal(0.0, LegReach.Sink(hip, new Vec3(0.1, 0.2, 0), 1.0));
        var sink = LegReach.Sink(hip, new Vec3(0.6, 0.2, 0), 0.9);
        var lowered = new Vec3(0, 1.0 - sink, 0);
        Assert.Equal(0.9, (lowered - new Vec3(0.6, 0.2, 0)).Length, 9);
    }
}
