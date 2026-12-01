using System;
using Xunit;

namespace Boxing.Core.Tests;

public class CameraRigIntroTests
{
    private static readonly CameraTuning T = RigKit.Tuning;
    private const double Dt = RigKit.Dt;

    public static readonly object[][] AspectCases = { new object[] { 16.0 / 9.0 }, new object[] { 4.0 / 3.0 }, new object[] { 21.0 / 9.0 } };

    // AC3
    [Theory]
    [MemberData(nameof(AspectCases))]
    public void Hold_shows_the_start_pose_exactly_with_the_whole_ring_in_frame(double aspect)
    {
        foreach (var playerX in new[] { -2.8, RigKit.PlayerStartX, 0.75 })
        {
            var rig = new FightCameraRig(T);
            var ticks = RigKit.Ticks(T.Intro.HoldSeconds, Dt);
            for (var i = 0; i < ticks; i++)
            {
                var pose = rig.Tick(Dt, playerX, RigKit.OpponentX, aspect);
                Assert.Equal(CameraPhase.IntroHold, pose.Phase);
                Assert.Equal(0.0, pose.X);
                Assert.Equal(T.Intro.StartDistanceM, pose.Distance);
                Assert.Equal(T.Intro.StartHeightM, pose.Height);
                Assert.Equal(T.Intro.StartLookHeightM, pose.LookHeight);
                Assert.Equal(T.Intro.StartFovDeg, pose.FovDeg);
                Assert.True(RigKit.AllCornersInFrame(pose, aspect, T), $"a floor corner is out of frame at tick {i} aspect {aspect:0.00}");
            }
        }
    }

    // AC4
    [Fact]
    public void After_hold_and_zoom_the_pose_is_the_end_pose_in_Follow_and_closer_than_today()
    {
        var rig = new FightCameraRig(T);
        var pose = RigKit.Run(rig, RigKit.IntroSeconds + (3 * Dt), RigKit.PlayerStartX, RigKit.OpponentX);
        Assert.Equal(CameraPhase.Follow, pose.Phase);
        Assert.Equal(T.Intro.EndDistanceM, pose.Distance, 9);
        Assert.Equal(T.Intro.EndHeightM, pose.Height, 9);
        Assert.Equal(T.Intro.EndLookHeightM, pose.LookHeight, 9);
        Assert.Equal(T.Intro.EndFovDeg, pose.FovDeg, 9);
        Assert.True(pose.Distance < T.Baseline.DistanceM);
    }

    // AC5
    [Theory]
    [MemberData(nameof(AspectCases))]
    public void The_whole_ring_never_fits_in_the_zoomed_in_framing(double aspect)
    {
        var final = RigKit.Run(new FightCameraRig(T), RigKit.IntroSeconds + 1.0, RigKit.PlayerStartX, RigKit.OpponentX, aspect);
        var limit = T.Follow.MaxCameraOffsetM;
        for (var x = -limit; x <= limit + 1e-9; x += 0.25)
        {
            Assert.False(RigKit.AllCornersInFrame(final with { X = x }, aspect, T), $"all corners are in frame at camera X {x} aspect {aspect:0.00}");
        }
    }

    public static readonly object[][] EasingCases =
    {
        new object[] { CameraEasing.EaseOutCubic },
        new object[] { CameraEasing.Smoothstep },
        new object[] { CameraEasing.Linear },
    };

    private static CameraTuning WithEasing(CameraEasing easing, double endFov = 50) => CameraTuning.Parse(TestData.CameraEdited(n =>
    {
        n["intro"]!["easing"] = easing switch { CameraEasing.EaseOutCubic => "easeOutCubic", CameraEasing.Smoothstep => "smoothstep", _ => "linear" };
        n["intro"]!["endFovDeg"] = endFov;
    }));

    // AC6
    [Theory]
    [MemberData(nameof(EasingCases))]
    public void Distance_never_increases_and_hits_the_end_on_the_first_tick_at_or_after_hold_plus_zoom(CameraEasing easing)
    {
        var t = WithEasing(easing);
        var rig = new FightCameraRig(t);
        var previous = double.MaxValue;
        var reached = -1;
        var totalTicks = RigKit.Ticks(t.Intro.HoldSeconds + t.Intro.ZoomSeconds, Dt) + 20;
        var firstAtOrAfter = (int)Math.Ceiling(((t.Intro.HoldSeconds + t.Intro.ZoomSeconds) / Dt) - 1e-6);
        for (var k = 1; k <= totalTicks; k++)
        {
            var pose = rig.Tick(Dt, RigKit.PlayerStartX, RigKit.OpponentX, RigKit.Wide);
            Assert.True(pose.Distance <= previous + 1e-12, $"distance increased at tick {k}");
            Assert.True(pose.Distance >= t.Intro.EndDistanceM - 1e-12, $"distance below the end distance at tick {k}");
            previous = pose.Distance;
            if (reached < 0 && Math.Abs(pose.Distance - t.Intro.EndDistanceM) < 1e-9)
            {
                reached = k;
            }
        }

        Assert.Equal(firstAtOrAfter, reached);
    }

    [Theory]
    [MemberData(nameof(EasingCases))]
    public void At_the_midpoint_of_the_zoom_distance_equals_the_eased_value(CameraEasing easing)
    {
        var t = WithEasing(easing);
        var rig = new FightCameraRig(t);
        var midTicks = RigKit.Ticks(t.Intro.HoldSeconds + (t.Intro.ZoomSeconds / 2), Dt);
        CameraPose pose = default;
        for (var k = 0; k < midTicks; k++)
        {
            pose = rig.Tick(Dt, RigKit.PlayerStartX, RigKit.OpponentX, RigKit.Wide);
        }

        Assert.Equal(CameraPhase.IntroZoom, pose.Phase);
        var expected = t.Intro.StartDistanceM + ((t.Intro.EndDistanceM - t.Intro.StartDistanceM) * easing.Apply(0.5));
        Assert.Equal(expected, pose.Distance, 9);
    }

    // AC7
    [Theory]
    [MemberData(nameof(EasingCases))]
    public void No_value_pops_at_a_phase_boundary(CameraEasing easing)
    {
        var t = WithEasing(easing, endFov: 42); // a lens zoom too, so the fov channel is exercised
        var rig = new FightCameraRig(t);
        var intro = t.Intro;
        var slope = easing.MaxSlope();
        var previous = default(CameraPose);
        var first = true;
        for (var k = 0; k < RigKit.Ticks(intro.HoldSeconds + intro.ZoomSeconds, Dt) + 30; k++)
        {
            var pose = rig.Tick(Dt, RigKit.PlayerStartX, RigKit.OpponentX, RigKit.Wide);
            if (!first)
            {
                Assert.True(Math.Abs(pose.Distance - previous.Distance) <= (slope * Math.Abs(intro.EndDistanceM - intro.StartDistanceM) * Dt / intro.ZoomSeconds) + 1e-9, $"distance pop at tick {k}");
                Assert.True(Math.Abs(pose.Height - previous.Height) <= (slope * Math.Abs(intro.EndHeightM - intro.StartHeightM) * Dt / intro.ZoomSeconds) + 1e-9, $"height pop at tick {k}");
                Assert.True(Math.Abs(pose.LookHeight - previous.LookHeight) <= (slope * Math.Abs(intro.EndLookHeightM - intro.StartLookHeightM) * Dt / intro.ZoomSeconds) + 1e-9, $"look height pop at tick {k}");
                Assert.True(Math.Abs(pose.FovDeg - previous.FovDeg) <= (slope * Math.Abs(intro.EndFovDeg - intro.StartFovDeg) * Dt / intro.ZoomSeconds) + 1e-9, $"fov pop at tick {k}");
            }

            previous = pose;
            first = false;
        }
    }

    // The hold and zoom phases are visible to callers.
    [Fact]
    public void The_phase_walks_IntroHold_then_IntroZoom_then_Follow()
    {
        var rig = new FightCameraRig(T);
        Assert.Equal(CameraPhase.IntroHold, rig.Pose.Phase);
        var seen = new System.Collections.Generic.List<CameraPhase>();
        for (var k = 0; k < RigKit.Ticks(RigKit.IntroSeconds, Dt) + 5; k++)
        {
            var phase = rig.Tick(Dt, RigKit.PlayerStartX, RigKit.OpponentX, RigKit.Wide).Phase;
            if (seen.Count == 0 || seen[^1] != phase)
            {
                seen.Add(phase);
            }
        }

        Assert.Equal(new[] { CameraPhase.IntroHold, CameraPhase.IntroZoom, CameraPhase.Follow }, seen);
    }

    // During the zoom the camera slides toward the follow position (no jump when the zoom ends).
    [Fact]
    public void The_player_walking_during_the_hold_does_not_move_the_camera_but_the_zoom_slides_it_in()
    {
        var rig = new FightCameraRig(T);
        var x = RigKit.PlayerStartX;
        var maxHoldX = 0.0;
        var previousX = 0.0;
        var maxJump = 0.0;
        for (var k = 0; k < RigKit.Ticks(RigKit.IntroSeconds + 1.0, Dt); k++)
        {
            x = RigKit.Step(x, -2.8);
            var pose = rig.Tick(Dt, x, RigKit.OpponentX, RigKit.Wide);
            if (pose.Phase == CameraPhase.IntroHold)
            {
                maxHoldX = Math.Max(maxHoldX, Math.Abs(pose.X));
            }

            maxJump = Math.Max(maxJump, Math.Abs(pose.X - previousX));
            previousX = pose.X;
        }

        Assert.Equal(0.0, maxHoldX);
        // Continuous: at most the steepest slope of the easing times the largest followed X (about 1.5 m) per tick.
        Assert.True(maxJump < (CameraEasing.EaseOutCubic.MaxSlope() * 1.5 * Dt / T.Intro.ZoomSeconds) + 0.01, $"camera X jumped {maxJump}");
        Assert.True(previousX < -0.5, "after the intro the camera follows the walking player");
    }
}
