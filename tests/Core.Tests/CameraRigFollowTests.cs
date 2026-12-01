using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

public class CameraRigFollowTests
{
    private static readonly CameraTuning T = RigKit.Tuning;
    private const double Dt = RigKit.Dt;

    private static double Blend(double p, double o) => (T.Follow.PlayerShare * p) + ((1 - T.Follow.PlayerShare) * o);

    // AC8
    [Fact]
    public void A_standing_player_settles_the_camera_at_the_share_blend_and_it_stops_moving()
    {
        var o = RigKit.OpponentX;
        foreach (var p in new[] { -2.8, -1.5, 0.0, 0.75 })
        {
            var rig = new FightCameraRig(T);
            var pose = RigKit.Run(rig, RigKit.IntroSeconds + (10 * T.Follow.SmoothSeconds), p, o);
            Assert.Equal(Blend(p, o), pose.X, 3);
            for (var k = 0; k < 60; k++)
            {
                var next = rig.Tick(Dt, p, o, RigKit.Wide);
                Assert.True(Math.Abs(next.X - pose.X) < 1e-6, $"camera drifted at p {p}");
                pose = next;
            }
        }
    }

    [Fact]
    public void After_a_walk_and_a_stop_the_camera_settles_and_stops_drifting()
    {
        var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
        var x = -1.5;
        for (var k = 0; k < 90; k++)
        {
            x = RigKit.Step(x, -2.8);
            rig.Tick(Dt, x, RigKit.OpponentX, RigKit.Wide);
        }

        var pose = RigKit.Run(rig, 20 * T.Follow.SmoothSeconds, x, RigKit.OpponentX);
        Assert.Equal(Blend(x, RigKit.OpponentX), pose.X, 3);
        var next = rig.Tick(Dt, x, RigKit.OpponentX, RigKit.Wide);
        Assert.True(Math.Abs(next.X - pose.X) < 1e-6);
    }

    [Fact]
    public void A_smaller_player_X_gives_a_smaller_camera_X()
    {
        var previous = double.NegativeInfinity;
        for (var p = -2.8; p <= 0.75 + 1e-9; p += 0.25)
        {
            var pose = RigKit.Run(new FightCameraRig(T), RigKit.IntroSeconds + 3.0, p, RigKit.OpponentX);
            Assert.True(pose.X > previous, $"camera X did not grow with player X at {p}");
            previous = pose.X;
        }
    }

    // AC9
    [Fact]
    public void A_one_metre_jump_is_covered_by_one_minus_e_inverse_after_one_time_constant_without_overshoot()
    {
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(-1.5, o);
        var x0 = rig.Pose.X;
        var move = T.Follow.PlayerShare * 1.0;
        var ticks = RigKit.Ticks(T.Follow.SmoothSeconds, Dt);
        var previous = x0;
        CameraPose pose = default;
        for (var k = 0; k < ticks; k++)
        {
            pose = rig.Tick(Dt, -0.5, o, RigKit.Wide);
            Assert.True(pose.X >= previous - 1e-12 && pose.X <= x0 + move + 1e-12, "overshoot or reversal");
            previous = pose.X;
        }

        Assert.Equal(move * (1 - Math.Exp(-1)), pose.X - x0, 6);
    }

    [Fact]
    public void The_same_second_in_60_or_30_steps_ends_at_the_same_X()
    {
        var o = RigKit.OpponentX;
        var fine = RigKit.Settled(-1.5, o);
        var coarse = RigKit.Settled(-1.5, o);
        var a = RigKit.Run(fine, 1.0, -0.5, o, dt: 1.0 / 60);
        var b = RigKit.Run(coarse, 1.0, -0.5, o, dt: 1.0 / 30);
        Assert.Equal(a.X, b.X, 6);
    }

    // AC10
    [Fact]
    public void The_camera_never_leaves_the_clamp_even_for_absurd_boxer_positions_in_any_phase()
    {
        var limit = T.Follow.MaxCameraOffsetM;
        foreach (var (p, o) in new[] { (-50.0, 50.0), (50.0, 50.0), (-50.0, -50.0), (50.0, -50.0), (-50.0, 1.5), (0.0, 50.0) })
        {
            foreach (var aspect in RigKit.Aspects)
            {
                var rig = new FightCameraRig(T);
                for (var k = 0; k < RigKit.Ticks(RigKit.IntroSeconds + 5.0, Dt); k++)
                {
                    var pose = rig.Tick(Dt, p, o, aspect);
                    Assert.True(Math.Abs(pose.X) <= limit + 1e-12, $"|X| = {pose.X} at tick {k} for p {p}, o {o}");
                }
            }
        }
    }

    // AC11
    public static IEnumerable<object[]> WalkAspects() => new[] { new object[] { RigKit.Wide }, new object[] { RigKit.UltraWide }, new object[] { RigKit.Standard } };

    /// <summary>The scripted Follow walk: ring.playerX to movement.minX, then to the minimum-separation point.</summary>
    private static IEnumerable<double> WalkPath(double minX, double maxX)
    {
        var x = RigKit.PlayerStartX;
        yield return x;
        foreach (var target in new[] { minX, maxX })
        {
            while (Math.Abs(x - target) > 1e-12)
            {
                x = RigKit.Step(x, target);
                yield return x;
            }
        }
    }

    [Theory]
    [MemberData(nameof(WalkAspects))]
    public void Both_boxers_stay_inside_the_frame_edges_while_the_frame_can_hold_them(double aspect)
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var checkedTicks = 0;
        foreach (var p in WalkPath(moves.MinX, o - moves.MinSeparationM))
        {
            var pose = rig.Tick(Dt, p, o, aspect);
            var width = RigKit.Width(pose, aspect);
            var gap = o - p;
            if (gap + (2 * T.Follow.EdgeMarginM) > width)
            {
                continue;
            }

            checkedTicks++;
            var half = (width / 2) - T.Follow.EdgeMarginM;
            Assert.True(Math.Abs(p - pose.X) <= half + 1e-9, $"player outside the frame margin at X {p}, aspect {aspect:0.00}");
            Assert.True(Math.Abs(o - pose.X) <= half + 1e-9, $"opponent outside the frame margin at player X {p}, aspect {aspect:0.00}");
            Assert.True(CameraProjection.IsInFrame(pose, aspect, p, 1.8, 0), "the player's head is out of frame");
            Assert.True(CameraProjection.IsInFrame(pose, aspect, o, 1.8, 0), "the opponent's head is out of frame");
        }

        Assert.True(checkedTicks > 100, "the check never ran");
        if (aspect > 1.7)
        {
            // At 16:9 and 21:9 the frame always fits the widest gap, so every tick was checked.
            Assert.Equal(WalkTickCount(moves.MinX, o - moves.MinSeparationM), checkedTicks);
        }
    }

    private static int WalkTickCount(double minX, double maxX)
    {
        var n = 0;
        foreach (var unused in WalkPath(minX, maxX))
        {
            n++;
        }

        return n;
    }

    // AC12
    [Theory]
    [MemberData(nameof(WalkAspects))]
    public void The_camera_follows_slower_than_the_walk_and_never_yaws_or_rolls(double aspect)
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var previous = rig.Pose.X;
        var limit = moves.WalkSpeedMps * Dt;
        foreach (var p in WalkPath(moves.MinX, o - moves.MinSeparationM))
        {
            var pose = rig.Tick(Dt, p, o, aspect);
            Assert.Equal(CameraPhase.Follow, pose.Phase);
            if (aspect > 1.7)
            {
                Assert.True(Math.Abs(pose.X - previous) <= limit + 1e-12, $"camera moved {Math.Abs(pose.X - previous)} in one tick");
            }

            Assert.Equal(pose.X, pose.LookX);
            Assert.Equal(0.0, pose.YawDeg);
            Assert.Equal(0.0, pose.RollDeg);
            previous = pose.X;
        }
    }

    // AC13
    [Fact]
    public void Reset_and_a_new_rig_both_start_the_intro_again()
    {
        var rig = RigKit.Settled(0.7, RigKit.OpponentX);
        Assert.Equal(CameraPhase.Follow, rig.Pose.Phase);
        rig.Reset();
        Assert.Equal(CameraPhase.IntroHold, rig.Pose.Phase);
        var after = rig.Tick(Dt, -1.5, RigKit.OpponentX, RigKit.Wide);
        var fresh = new FightCameraRig(T).Tick(Dt, -1.5, RigKit.OpponentX, RigKit.Wide);
        Assert.Equal(fresh, after);
        Assert.Equal(CameraPhase.IntroHold, after.Phase);

        // The smoothed X is re-seeded: the second life follows exactly like a fresh rig through the whole intro.
        var other = new FightCameraRig(T);
        other.Tick(Dt, -1.5, RigKit.OpponentX, RigKit.Wide);
        for (var k = 0; k < RigKit.Ticks(RigKit.IntroSeconds + 2.0, Dt); k++)
        {
            Assert.Equal(other.Tick(Dt, 0.7, RigKit.OpponentX, RigKit.Wide), rig.Tick(Dt, 0.7, RigKit.OpponentX, RigKit.Wide));
        }
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    public void A_zero_or_negative_delta_changes_nothing(double dt)
    {
        var rig = new FightCameraRig(T);
        RigKit.Run(rig, RigKit.IntroSeconds + 0.5, -1.5, RigKit.OpponentX);
        var before = rig.Pose;
        Assert.Equal(before, rig.Tick(dt, 0.7, RigKit.OpponentX, RigKit.Wide));
        Assert.Equal(before, rig.Pose);
        Assert.Equal(rig.Tick(Dt, -1.5, RigKit.OpponentX, RigKit.Wide), new FightCameraRig(T).Also(r => RigKit.Run(r, RigKit.IntroSeconds + 0.5, -1.5, RigKit.OpponentX)).Tick(Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
    }

    [Fact]
    public void A_five_second_hitch_counts_as_one_capped_tick()
    {
        var a = new FightCameraRig(T);
        var b = new FightCameraRig(T);
        Assert.Equal(b.Tick(T.Follow.MaxFrameDeltaSeconds, -1.5, RigKit.OpponentX, RigKit.Wide), a.Tick(5.0, -1.5, RigKit.OpponentX, RigKit.Wide));
        Assert.Equal(CameraPhase.IntroHold, a.Pose.Phase);

        RigKit.Run(a, 0.5, -1.5, RigKit.OpponentX);
        RigKit.Run(b, 0.5, -1.5, RigKit.OpponentX);
        Assert.Equal(b.Tick(T.Follow.MaxFrameDeltaSeconds, 0.7, RigKit.OpponentX, RigKit.Wide), a.Tick(5.0, 0.7, RigKit.OpponentX, RigKit.Wide));
    }

    [Fact]
    public void The_aspect_is_read_every_frame()
    {
        var rig = RigKit.Settled(-2.8, RigKit.OpponentX, RigKit.Wide);
        var wide = rig.Tick(Dt, -2.8, RigKit.OpponentX, RigKit.UltraWide);
        var narrow = rig.Tick(Dt, -2.8, RigKit.OpponentX, 1.0);
        // At aspect 1 the frame (5.1 m) cannot hold the 4.3 m gap plus margins, so the guard is skipped and the plain value is used.
        Assert.Equal(Blend(-2.8, RigKit.OpponentX), narrow.X, 2);
        Assert.Equal(Blend(-2.8, RigKit.OpponentX), wide.X, 2);
    }
}

internal static class ObjectExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
