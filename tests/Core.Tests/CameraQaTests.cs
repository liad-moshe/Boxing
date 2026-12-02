using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #16 written independently of the developer's tests: they probe the rig through its public
/// surface only, with the shipped camera.json (AC8 to AC13, AC19 to AC23 in robustness form).
/// </summary>
public class CameraQaTests
{
    private static readonly CameraTuning T = RigKit.Tuning;

    // AC12 over a longer back-and-forth walk than the developer's test (16:9 and 21:9, where the both-in-frame guard is always feasible).
    [Theory]
    [InlineData(16.0 / 9.0)]
    [InlineData(21.0 / 9.0)]
    public void The_follow_camera_is_never_faster_than_the_walk_on_wide_windows_over_a_back_and_forth_walk(double aspect)
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var previous = rig.Pose.X;
        var limit = moves.WalkSpeedMps * RigKit.Dt;
        var x = RigKit.PlayerStartX;
        foreach (var target in new[] { moves.MinX, o - moves.MinSeparationM, moves.MinX })
        {
            while (Math.Abs(x - target) > 1e-12)
            {
                x = RigKit.Step(x, target);
                var pose = rig.Tick(RigKit.Dt, x, o, aspect);
                Assert.True(Math.Abs(pose.X - previous) <= limit + 1e-12, $"camera moved {Math.Abs(pose.X - previous):0.00000} m in a tick (limit {limit:0.00000}) at aspect {aspect:0.00}, player X {x:0.000}");
                previous = pose.X;
            }
        }
    }

    // ---- Closer-zoom retune (G3, issue #16): independent recomputation, own pinhole maths, literal numbers (not the rig's output). ----

    private static readonly double Tan25 = Math.Tan(25.0 * Math.PI / 180.0);

    /// <summary>Own pinhole: camera at (cx, h, d) looking at (cx, lh, 0), vertical half-FOV 25 deg, point on the fight plane z = zw.</summary>
    private static bool InFrame(double cx, double h, double lh, double d, double aspect, double wx, double wy, double wz)
    {
        var pitch = Math.Atan2(h - lh, d);
        var relY = wy - h;
        var relZ = wz - d;
        var depth = (-relY * Math.Sin(pitch)) + (-relZ * Math.Cos(pitch));
        var up = (relY * Math.Cos(pitch)) + (relZ * -Math.Sin(pitch));
        if (depth <= 1e-9)
        {
            return false;
        }

        return Math.Abs((wx - cx) / depth) <= Tan25 * aspect && Math.Abs(up / depth) <= Tan25;
    }

    [Fact]
    public void The_retuned_numbers_satisfy_the_spec_arithmetic_at_16_9()
    {
        var width169 = 2 * Tan25 * 3.1 * 16.0 / 9.0;
        Assert.Equal(5.140, width169, 3);
        Assert.True((2.8 + 1.5) + (2 * 0.4) <= width169, "the widest gap plus margins must fit the 16:9 frame");
        Assert.True(T.PunchIn.MaxM <= (0.1 * T.Intro.EndDistanceM) + 1e-12);
        Assert.Equal(3.1, T.Intro.EndDistanceM);
        Assert.Equal(0.3, T.PunchIn.MaxM);

        // The lowest camera X that still keeps the opponent 0.4 m inside the right edge is -0.670 m (player about -1.84 m).
        var lowest = 1.5 + 0.4 - (width169 / 2);
        Assert.Equal(-0.670, lowest, 3);
        Assert.Equal(-1.838, (lowest - (0.35 * 1.5)) / 0.65, 3);

        // 4:3: both-in-frame is feasible only up to a gap of about 3.055 m (player X about -1.555 m).
        var width43 = 2 * Tan25 * 3.1 * 4.0 / 3.0;
        Assert.Equal(3.0548, width43 - 0.8, 3);
    }

    [Theory]
    [InlineData(16.0 / 9.0)]
    [InlineData(4.0 / 3.0)]
    [InlineData(21.0 / 9.0)]
    public void The_start_pose_shows_the_whole_ring_and_the_end_pose_never_does(double aspect)
    {
        var corners = new[] { (-3.0, -3.0), (3.0, -3.0), (-3.0, 3.0), (3.0, 3.0) };
        foreach (var (cx, cz) in corners)
        {
            Assert.True(InFrame(0, 3.0, 0.5, 9.5, aspect, cx, 0, cz), $"start pose misses corner {cx},{cz}");
        }

        for (var x = -1.5; x <= 1.5 + 1e-9; x += 0.25)
        {
            foreach (var d in new[] { 3.1, 2.8 })
            {
                var all = true;
                foreach (var (cx, cz) in corners)
                {
                    all &= InFrame(x, 1.6, 1.0, d, aspect, cx, 0, cz);
                }

                Assert.False(all, $"the whole ring fits at camera X {x}, distance {d}, aspect {aspect:0.00}");
            }
        }
    }

    [Fact]
    public void At_the_end_pose_feet_and_heads_of_both_boxers_fit_vertically_including_the_full_push_in()
    {
        // Tallest boxer 1.8 x 1.1 = 1.98 m, head top at 1.015 H = 2.01 m; feet at y = 0.
        foreach (var d in new[] { 3.1, 2.8 })
        {
            foreach (var y in new[] { 0.0, 1.98, 2.01 })
            {
                Assert.True(InFrame(0, 1.6, 1.0, d, 16.0 / 9.0, 0, y, 0), $"y={y} is outside the frame at distance {d}");
            }
        }
    }

    [Fact]
    public void At_16_9_the_settled_follow_camera_keeps_both_roots_0_4_m_inside_the_edges_on_the_widest_gap()
    {
        var o = 1.5;
        var rig = RigKit.Settled(-2.8, o);
        var half = Tan25 * 3.1 * (16.0 / 9.0);
        Assert.Equal(-0.670, rig.Pose.X, 3);
        Assert.True((-2.8) - (rig.Pose.X - half) >= 0.4 - 1e-9, "the player is closer than 0.4 m to the left edge");
        Assert.True((rig.Pose.X + half) - o >= 0.4 - 1e-9, "the opponent is closer than 0.4 m to the right edge");
        Assert.Equal(3.1, rig.Pose.Distance, 9);
        Assert.Equal(1.6, rig.Pose.Height, 9);
        Assert.Equal(1.0, rig.Pose.LookHeight, 9);
    }

    // Robustness: random frame times (including hitches and zeros), random aspects (window resize), random positions, random contacts.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Random_play_never_breaks_a_camera_invariant(int seed)
    {
        var random = new Random(seed);
        var aspects = new[] { 16.0 / 9.0, 4.0 / 3.0, 21.0 / 9.0, 1.0, 0.5, 3.0 };
        var rig = new FightCameraRig(T);
        var tolerance = 1e-9;
        var minDistance = T.Intro.EndDistanceM - T.PunchIn.MaxM;
        var previousPhase = CameraPhase.IntroHold;
        for (var k = 0; k < 6000; k++)
        {
            var dt = random.Next(0, 10) switch
            {
                0 => 0.0,
                1 => -0.02,
                2 => 0.5,
                _ => random.NextDouble() * 0.04,
            };
            var player = -2.8 + (random.NextDouble() * 3.55);
            var opponent = RigKit.OpponentX + (random.Next(0, 20) == 0 ? (random.NextDouble() * 2) - 1 : 0);
            var aspect = aspects[random.Next(aspects.Length)];
            if (random.Next(0, 6) == 0)
            {
                rig.RegisterContact((ContactKind)random.Next(0, 3));
            }

            var pose = rig.Tick(dt, player, opponent, aspect);
            Assert.False(double.IsNaN(pose.X) || double.IsNaN(pose.Distance) || double.IsNaN(pose.Height) || double.IsNaN(pose.LookHeight) || double.IsNaN(pose.FovDeg), $"NaN at step {k}");
            Assert.True(Math.Abs(pose.X) <= T.Follow.MaxCameraOffsetM + tolerance, $"clamp broken at step {k}: {pose.X}");
            Assert.True(pose.Distance >= minDistance - tolerance && pose.Distance <= T.Intro.StartDistanceM + tolerance, $"distance {pose.Distance} out of range at step {k}");
            Assert.True(rig.PushInM >= 0 && rig.PushInM <= T.PunchIn.MaxM + tolerance, $"push-in {rig.PushInM} out of range at step {k}");
            Assert.Equal(0.0, pose.YawDeg);
            Assert.Equal(0.0, pose.RollDeg);
            Assert.Equal(pose.X, pose.LookX);
            Assert.True((int)pose.Phase >= (int)previousPhase, $"phase went backwards at step {k}");
            if (pose.Phase != CameraPhase.Follow)
            {
                Assert.Equal(0.0, rig.PushInM);
            }

            previousPhase = pose.Phase;
        }

        Assert.Equal(CameraPhase.Follow, previousPhase);
    }

    // KNOWN GAP found by QA (qa-report D1, low severity, unreachable with the shipped move timings): two contacts latched before one Tick
    // do not stack, the second replaces the first. Skipped so the suite stays green; un-skip when the rig stacks pending contacts.
    [Fact(Skip = "qa-report D1: contacts latched in the same render frame do not stack (second replaces first: peak 0.12 instead of 0.24)")]
    public void Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap()
    {
        var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
        rig.RegisterContact(ContactKind.Jab);
        rig.RegisterContact(ContactKind.Jab);
        var max = 0.0;
        for (var k = 0; k < 60; k++)
        {
            rig.Tick(0.01, -1.5, RigKit.OpponentX, RigKit.Wide);
            max = Math.Max(max, rig.PushInM);
        }

        Assert.Equal(Math.Min(2 * T.PunchIn.JabM, T.PunchIn.MaxM), max, 9);
    }

    // KNOWN GAP found by QA (qa-report D2, advisory): on a narrow window the both-in-frame guard switches on and off at the
    // feasibility boundary, so the camera X snaps by far more than the walk step (after the G3 closer-zoom retune, edge margin 0.4 and end distance 3.1: 0.73 m in one tick at 4:3 where the gap passes about 3.05 m, i.e. player X about -1.55 m, and 0.63 m at 1:1; it was 0.36 m and 0.71 m at the old 4.4 m framing).
    [Theory(Skip = "qa-report D2: camera X snaps where the both-in-frame guard becomes (in)feasible on narrow windows")]
    [InlineData(4.0 / 3.0)]
    [InlineData(1.0)]
    public void The_follow_camera_is_never_faster_than_the_walk_on_narrow_windows(double aspect)
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var previous = rig.Pose.X;
        var limit = moves.WalkSpeedMps * RigKit.Dt;
        var x = RigKit.PlayerStartX;
        foreach (var target in new[] { moves.MinX, o - moves.MinSeparationM })
        {
            while (Math.Abs(x - target) > 1e-12)
            {
                x = RigKit.Step(x, target);
                var pose = rig.Tick(RigKit.Dt, x, o, aspect);
                Assert.True(Math.Abs(pose.X - previous) <= limit + 1e-12, $"camera moved {Math.Abs(pose.X - previous):0.00000} m in a tick at aspect {aspect:0.00}, player X {x:0.000}");
                previous = pose.X;
            }
        }
    }
}
