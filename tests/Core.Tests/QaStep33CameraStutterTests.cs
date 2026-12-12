using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA for issue #33 (camera stutter when a punch lands). Independent of the developer's StutterKit: it drives <see cref="FightCameraRig"/>
/// directly with landing times, and compares against a copy of the OLD push-in formula (linear ramp over 0.04 s, then peak x (1 - u)^2 over 0.3 s)
/// computed inside this file, so before and after numbers come from the same landings and frame times.
/// Convention (same as the game): a landing registered at a physics tick is applied at the start of the next rendered frame.
/// </summary>
public class QaStep33CameraStutterTests
{
    private const double OldAttack = 0.04;
    private const double OldReturn = 0.3;

    private readonly ITestOutputHelper _out;

    public QaStep33CameraStutterTests(ITestOutputHelper output) => _out = output;

    private static readonly CameraTuning T = RigKit.Tuning;

    private sealed record Landing(double Time, ContactKind Kind);

    private static readonly (string Name, Landing[] Landings)[] Scenarios =
    {
        ("Jab", new[] { new Landing(0.1, ContactKind.Jab) }),
        ("Cross", new[] { new Landing(0.1, ContactKind.Cross) }),
        ("One-Two", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.233, ContactKind.Cross) }),
        ("One-Two-Hook 0.10/0.17 s", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.2, ContactKind.Cross), new Landing(0.37, ContactKind.LeadHook) }),
        ("Three landings 0.10 s apart", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.2, ContactKind.Cross), new Landing(0.3, ContactKind.RearHook) }),
        ("Three landings 0.17 s apart", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.27, ContactKind.Cross), new Landing(0.44, ContactKind.LeadUppercut) }),
        ("Burst of 4 jabs 0.1 s apart", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.2, ContactKind.Jab), new Landing(0.3, ContactKind.Jab), new Landing(0.4, ContactKind.Jab) }),
        ("Jab then cross during the fall", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.43, ContactKind.Cross) }),
        ("Jab then jab at the end of the fall", new[] { new Landing(0.1, ContactKind.Jab), new Landing(0.555, ContactKind.Jab) }),
    };

    public static IEnumerable<object[]> ScenarioIndexes()
    {
        for (var i = 0; i < Scenarios.Length; i++)
        {
            yield return new object[] { i };
        }
    }

    public static IEnumerable<object[]> ScenarioAndModel()
    {
        for (var i = 0; i < Scenarios.Length; i++)
        {
            for (var m = 0; m < FrameModelNames.Length; m++)
            {
                yield return new object[] { i, m };
            }
        }
    }

    private static readonly string[] FrameModelNames = { "30 fps", "60 fps", "144 fps", "jittered 60 fps" };

    private static double[] Frames(int model, double seconds)
    {
        var list = new List<double>();
        var rng = new Random(33);
        var total = 0.0;
        while (total < seconds)
        {
            var dt = model switch
            {
                0 => 1.0 / 30,
                1 => 1.0 / 60,
                2 => 1.0 / 144,
                _ => (1.0 / 60) * (1 + ((rng.NextDouble() * 0.5) - 0.25)),
            };
            list.Add(dt);
            total += dt;
        }

        return list.ToArray();
    }

    /// <summary>Copy of the old (main) push-in curve, for before/after comparison only.</summary>
    private sealed class OldPush
    {
        private double _start;
        private double _peak;
        private double _time = double.MaxValue;

        public double Amount(double t)
        {
            if (_peak <= 0)
            {
                return 0;
            }

            if (t < OldAttack)
            {
                return _start + ((_peak - _start) * (t / OldAttack));
            }

            var u = (t - OldAttack) / OldReturn;
            return u >= 1 - 1e-9 ? 0 : _peak * (1 - u) * (1 - u);
        }

        public void Contact(double magnitude)
        {
            var current = Amount(_time);
            _start = current;
            _peak = Math.Min(current + magnitude, T.PunchIn.MaxM);
            _time = 0;
        }

        public double Tick(double dt)
        {
            _time += dt;
            return Amount(_time);
        }
    }

    private static double Magnitude(ContactKind kind) => kind == ContactKind.Jab ? T.PunchIn.JabM : T.PunchIn.CrossM;

    /// <summary>Push-in per frame (index 0 is the rest value before the first frame) from the real rig and from the old formula.</summary>
    private static (double[] New, double[] Old, double[] Dts, CameraPose[] Poses) Simulate(Landing[] landings, double[] dts)
    {
        var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
        var old = new OldPush();
        var push = new double[dts.Length + 1];
        var oldPush = new double[dts.Length + 1];
        var poses = new CameraPose[dts.Length + 1];
        poses[0] = rig.Pose;
        var next = 0;
        var time = 0.0;
        for (var i = 0; i < dts.Length; i++)
        {
            while (next < landings.Length && landings[next].Time <= time + 1e-9)
            {
                rig.RegisterContact(landings[next].Kind);
                old.Contact(Magnitude(landings[next].Kind));
                next++;
            }

            var pose = rig.Tick(dts[i], -1.5, RigKit.OpponentX, RigKit.Wide);
            push[i + 1] = T.Intro.EndDistanceM - pose.Distance;
            oldPush[i + 1] = old.Tick(dts[i]);
            poses[i + 1] = pose;
            time += dts[i];
        }

        return (push, oldPush, dts, poses);
    }

    private readonly record struct Metrics(double MaxStepM, double MaxStepShare, double PeakSpeed, double MaxSpeedChange, double MaxAccel, int Reversals, double PeakPush, double DeepestDipM);

    private static Metrics Measure(double[] push, double[] dts)
    {
        var maxStep = 0.0;
        var peakSpeed = 0.0;
        var maxChange = 0.0;
        var maxAccel = 0.0;
        int reversals;
        var previousSpeed = 0.0;
        var previousDt = dts[0];
        var turning = new List<double>();
        var direction = 0;
        var extreme = 0.0;
        for (var i = 1; i < push.Length; i++)
        {
            var dt = dts[i - 1];
            var step = push[i] - push[i - 1];
            var speed = step / dt;
            maxStep = Math.Max(maxStep, Math.Abs(step));
            peakSpeed = Math.Max(peakSpeed, Math.Abs(speed));
            if (i > 1)
            {
                var change = Math.Abs(speed - previousSpeed);
                maxChange = Math.Max(maxChange, change);
                maxAccel = Math.Max(maxAccel, change / ((dt + previousDt) / 2));
            }

            // A direction change counts only when the camera turns back by more than 5 mm (a 0.04 mm wobble is not visible).
            if (direction == 0)
            {
                if (Math.Abs(push[i]) > Visible)
                {
                    direction = Math.Sign(push[i]);
                    extreme = push[i];
                }
            }
            else if (direction > 0)
            {
                if (push[i] > extreme)
                {
                    extreme = push[i];
                }
                else if (extreme - push[i] > Visible)
                {
                    turning.Add(extreme);
                    direction = -1;
                    extreme = push[i];
                }
            }
            else
            {
                if (push[i] < extreme)
                {
                    extreme = push[i];
                }
                else if (push[i] - extreme > Visible)
                {
                    turning.Add(extreme);
                    direction = 1;
                    extreme = push[i];
                }
            }

            previousSpeed = speed;
            previousDt = dt;
        }

        // turning[even] are tops, turning[odd] are the bottoms between two tops (the last bottom is the rest position and is not a dip).
        var dip = 0.0;
        for (var k = 1; k + 1 < turning.Count; k += 2)
        {
            dip = Math.Max(dip, turning[k - 1] - turning[k]);
        }

        reversals = turning.Count;
        return new Metrics(maxStep, maxStep / T.Intro.EndDistanceM, peakSpeed, maxChange, maxAccel, reversals, push.Max(), dip);
    }

    private const double Visible = 0.005;

    private static string Row(string name, string frames, Metrics m) =>
        $"{name,-38} {frames,-16} step {m.MaxStepM * 100,5:0.0} cm ({m.MaxStepShare * 100,4:0.00} %) peak speed {m.PeakSpeed,4:0.0} m/s  max speed change/frame {m.MaxSpeedChange,4:0.0} m/s  accel {m.MaxAccel,6:0} m/s2  turns {m.Reversals}  peak {m.PeakPush:0.000} m  interior dip {m.DeepestDipM * 1000:0.0} mm";

    // Before and after numbers (printed), plus the assertions on the new behaviour, for every scenario at every frame model.
    [Theory]
    [MemberData(nameof(ScenarioAndModel))]
    public void Landing_sequences_are_smooth_at_every_frame_rate(int scenario, int model)
    {
        var (name, landings) = Scenarios[scenario];
        var dts = Frames(model, 2.0);
        var (push, oldPush, _, _) = Simulate(landings, dts);
        var after = Measure(push, dts);
        var before = Measure(oldPush, dts);
        _out.WriteLine("BEFORE " + Row(name, FrameModelNames[model], before));
        _out.WriteLine("AFTER  " + Row(name, FrameModelNames[model], after));

        // Continuous speed: the finite-difference acceleration stays bounded (a speed jump would scale with 1 / frame time instead).
        Assert.True(after.MaxAccel <= 250, $"{name} @ {FrameModelNames[model]}: acceleration {after.MaxAccel:0} m/s2");

        // No snap: never more than 5 % of the camera distance in one frame, even at 30 fps (old code: up to 5.5 %); at 60 and 144 fps under 2 %.
        var limit = model == 0 ? 0.05 : 0.02;
        Assert.True(after.MaxStepShare <= limit, $"{name} @ {FrameModelNames[model]}: {after.MaxStepShare * 100:0.00} % of the distance in one frame");

        // Peaks and the cap are unchanged.
        Assert.True(after.PeakPush <= T.PunchIn.MaxM + 1e-9, $"{name}: over the cap, {after.PeakPush}");
        Assert.True(push.Min() >= -1e-12, $"{name}: the camera was pulled out past its rest distance");

        // Exact return to rest (and no leftover state).
        Assert.Equal(0.0, push[^1]);
        Assert.Equal(T.Intro.EndDistanceM, T.Intro.EndDistanceM - push[^1]);

        // One in-out cycle per combo when the punches land at most attack + hold (0.18 s) apart; the two fall scenarios may go in, out, in, out.
        var gapsInside = landings.Zip(landings.Skip(1), (a, b) => b.Time - a.Time).All(g => g <= T.PunchIn.AttackSeconds + T.PunchIn.HoldSeconds + 1e-9);
        if (gapsInside)
        {
            // At 30 fps a frame can sample the first punch just after its hold: a dip of a few millimetres (under 0.5 % of the distance) is allowed.
            Assert.True(after.Reversals <= 1 || after.DeepestDipM <= 0.015, $"{name} @ {FrameModelNames[model]}: {after.Reversals} direction changes, dip {after.DeepestDipM * 1000:0.0} mm");
        }
        else
        {
            Assert.True(after.Reversals <= 3, $"{name} @ {FrameModelNames[model]}: {after.Reversals} direction changes");
        }
    }

    [Theory]
    [MemberData(nameof(ScenarioIndexes))]
    public void Sampled_every_millisecond_the_speed_never_jumps(int scenario)
    {
        var (name, landings) = Scenarios[scenario];
        var dts = Enumerable.Repeat(0.001, 2000).ToArray();
        var (push, oldPush, _, _) = Simulate(landings, dts);
        var after = Measure(push, dts);
        var before = Measure(oldPush, dts);
        _out.WriteLine($"1 ms samples, {name}: BEFORE max speed change {before.MaxSpeedChange:0.00} m/s, AFTER {after.MaxSpeedChange:0.000} m/s");
        Assert.True(after.MaxSpeedChange <= 0.3, $"{name}: speed changed by {after.MaxSpeedChange:0.000} m/s within 1 ms");
    }

    [Theory]
    [InlineData(0.12)]
    [InlineData(0.2)]
    public void Single_punch_peaks_are_unchanged_at_every_frame_rate(double expectedPeak)
    {
        var kind = expectedPeak < 0.15 ? ContactKind.Jab : ContactKind.Cross;
        for (var model = 0; model < FrameModelNames.Length; model++)
        {
            var (push, _, _, _) = Simulate(new[] { new Landing(0.1, kind) }, Frames(model, 1.5));
            Assert.Equal(expectedPeak, push.Max(), 9);
        }
    }

    [Fact]
    public void A_one_two_reaches_exactly_the_cap_and_never_passes_it()
    {
        for (var model = 0; model < FrameModelNames.Length; model++)
        {
            var (push, _, _, _) = Simulate(Scenarios[2].Landings, Frames(model, 1.5));
            Assert.Equal(T.PunchIn.MaxM, push.Max(), 9);
        }

        var (burst, _, _, _) = Simulate(Scenarios[6].Landings, Frames(1, 1.5));
        Assert.Equal(T.PunchIn.MaxM, burst.Max(), 9);
    }

    // Randomised combos: 3 to 6 landings at 0.10 to 0.17 s apart, random punches and jittered frames.
    [Fact]
    public void Random_combos_are_one_push_and_one_return_without_kinks()
    {
        var rng = new Random(2026);
        var kinds = new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook, ContactKind.LeadUppercut, ContactKind.RearUppercut };
        var worstAccel = 0.0;
        var worstOldAccel = 0.0;
        for (var run = 0; run < 300; run++)
        {
            var count = 3 + rng.Next(4);
            var landings = new List<Landing>();
            var t = 0.1;
            for (var i = 0; i < count; i++)
            {
                landings.Add(new Landing(t, kinds[rng.Next(kinds.Length)]));
                t += 0.1 + (rng.NextDouble() * 0.07);
            }

            var dts = Frames(run % FrameModelNames.Length, 2.5);
            var (push, oldPush, _, _) = Simulate(landings.ToArray(), dts);
            var m = Measure(push, dts);
            worstAccel = Math.Max(worstAccel, m.MaxAccel);
            worstOldAccel = Math.Max(worstOldAccel, Measure(oldPush, dts).MaxAccel);
            Assert.True(m.Reversals <= 1 || m.DeepestDipM <= 0.015, $"run {run}: {m.Reversals} direction changes, dip {m.DeepestDipM * 1000:0.0} mm");
            Assert.True(m.MaxAccel <= 250, $"run {run}: acceleration {m.MaxAccel:0}");
            Assert.True(m.PeakPush <= T.PunchIn.MaxM + 1e-9);
            Assert.Equal(0.0, push[^1]);
        }

        _out.WriteLine($"300 random combos: worst finite-difference acceleration AFTER {worstAccel:0} m/s2, BEFORE {worstOldAccel:0} m/s2");
    }

    // A second landing at every millisecond of the first push (ramp, hold, fall), for every kind pair.
    [Fact]
    public void A_second_landing_at_any_millisecond_keeps_the_speed_continuous_and_inside_the_limits()
    {
        var kinds = new[] { ContactKind.Jab, ContactKind.Cross };
        var worst = 0.0;
        var worstGap = 0;
        foreach (var first in kinds)
        {
            foreach (var second in kinds)
            {
                for (var gapMs = 2; gapMs <= 700; gapMs += 4)
                {
                    var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
                    rig.RegisterContact(first);
                    var previous = 0.0;
                    var previousSpeed = 0.0;
                    var direction = 0;
                    var reversals = 0;
                    for (var ms = 2; ms <= 1200; ms += 2)
                    {
                        if (ms == gapMs)
                        {
                            rig.RegisterContact(second);
                        }

                        var p = T.Intro.EndDistanceM - rig.Tick(0.002, -1.5, RigKit.OpponentX, RigKit.Wide).Distance;
                        var speed = (p - previous) / 0.002;
                        if (ms > 2 && Math.Abs(speed - previousSpeed) > worst)
                        {
                            worst = Math.Abs(speed - previousSpeed);
                            worstGap = gapMs;
                        }

                        if (p > T.PunchIn.MaxM + 1e-9 || p < -1e-12)
                        {
                            Assert.Fail($"{first}+{second} gap {gapMs} ms at {ms} ms: push {p}");
                        }
                        if (Math.Abs(p - previous) > 1e-9)
                        {
                            var d = Math.Sign(p - previous);
                            if (direction != 0 && d != direction)
                            {
                                reversals++;
                            }

                            direction = d;
                        }

                        previous = p;
                        previousSpeed = speed;
                    }

                    Assert.True(reversals <= 3, $"{first}+{second} gap {gapMs} ms: {reversals} reversals");
                    Assert.Equal(0.0, previous);
                }
            }
        }

        _out.WriteLine($"worst 2 ms speed change over all pairs and gaps (first 0.002 s step of each, gaps 2 to 698 ms every 4 ms): {worst:0.000} m/s (gap {worstGap} ms)");
        Assert.True(worst <= 0.6, $"speed jumped by {worst:0.000} m/s");
    }

    // Nothing but the distance changes: X, height, look height, fov, phase and view angles are identical to a rig that never got a contact,
    // also while the player walks and the opponent stands.
    [Theory]
    [InlineData(0.4, false)]
    [InlineData(0.4, true)]
    public void Only_the_distance_differs_from_a_rig_without_landings(double startX, bool playerWalks)
    {
        var withHits = RigKit.Settled(startX, RigKit.OpponentX);
        var without = RigKit.Settled(startX, RigKit.OpponentX);
        var landings = Scenarios[5].Landings;
        var player = startX;
        var time = 0.0;
        var next = 0;
        var walk = TestData.Moves().WalkSpeedMps;
        var sawDifference = false;
        for (var i = 0; i < 180; i++)
        {
            while (next < landings.Length && landings[next].Time <= time + 1e-9)
            {
                withHits.RegisterContact(landings[next].Kind);
                next++;
            }

            if (playerWalks)
            {
                player = RigKit.Step(player, startX + 0.3, RigKit.Dt, walk);
            }

            var a = withHits.Tick(RigKit.Dt, player, RigKit.OpponentX, RigKit.Wide);
            var b = without.Tick(RigKit.Dt, player, RigKit.OpponentX, RigKit.Wide);
            time += RigKit.Dt;
            Assert.Equal(b.X, a.X, 12);
            Assert.Equal(b.Height, a.Height, 12);
            Assert.Equal(b.LookHeight, a.LookHeight, 12);
            Assert.Equal(b.FovDeg, a.FovDeg, 12);
            Assert.Equal(b.Phase, a.Phase);
            Assert.Equal(0.0, a.YawDeg);
            Assert.Equal(0.0, a.RollDeg);
            Assert.Equal(a.X, a.LookX);
            sawDifference |= Math.Abs(a.Distance - b.Distance) > 0.05;
        }

        Assert.True(sawDifference, "the push-in never showed");
        Assert.Equal(without.Pose, withHits.Pose);
    }

    // At punching range (1.1 m apart) the push-in never moves X, in 16:9, 4:3 and 21:9 windows.
    [Theory]
    [InlineData(1.7777777777777777)]
    [InlineData(1.3333333333333333)]
    [InlineData(2.3333333333333335)]
    public void At_punching_range_a_landing_never_moves_X_in_any_common_window(double aspect)
    {
        var withHits = RigKit.Settled(0.4, RigKit.OpponentX, aspect);
        var without = RigKit.Settled(0.4, RigKit.OpponentX, aspect);
        var landings = Scenarios[6].Landings;
        var next = 0;
        var time = 0.0;
        for (var i = 0; i < 150; i++)
        {
            while (next < landings.Length && landings[next].Time <= time + 1e-9)
            {
                withHits.RegisterContact(landings[next].Kind);
                next++;
            }

            var a = withHits.Tick(RigKit.Dt, 0.4, RigKit.OpponentX, aspect);
            var b = without.Tick(RigKit.Dt, 0.4, RigKit.OpponentX, aspect);
            time += RigKit.Dt;
            Assert.Equal(b.X, a.X, 12);
        }
    }

    // Measurement of the follow X slide: when the two boxers are far apart (the 3 m start gap) the both-in-frame limit is tight, and the closer
    // camera makes it move X a little. It is a property of the old rule too (same limit, same distance change); the fix only makes it smoother.
    [Fact]
    public void The_follow_X_slide_caused_by_the_push_in_at_the_far_start_gap_is_tiny_and_smooth()
    {
        var withHits = RigKit.Settled(-1.5, RigKit.OpponentX);
        var without = RigKit.Settled(-1.5, RigKit.OpponentX);
        var landings = Scenarios[3].Landings;
        var time = 0.0;
        var next = 0;
        var maxDiff = 0.0;
        var maxXStep = 0.0;
        var previousX = withHits.Pose.X;
        for (var i = 0; i < 180; i++)
        {
            while (next < landings.Length && landings[next].Time <= time + 1e-9)
            {
                withHits.RegisterContact(landings[next].Kind);
                next++;
            }

            var a = withHits.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide);
            var b = without.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide);
            time += RigKit.Dt;
            maxDiff = Math.Max(maxDiff, Math.Abs(a.X - b.X));
            maxXStep = Math.Max(maxXStep, Math.Abs(a.X - previousX));
            previousX = a.X;
        }

        _out.WriteLine($"X slide at the 3 m start gap: max X difference {maxDiff * 1000:0.0} mm, max X step per frame {maxXStep * 1000:0.0} mm");
        Assert.True(maxDiff <= 0.03, $"X moved by {maxDiff * 1000:0.0} mm");
        Assert.True(maxXStep <= 0.02, $"X stepped by {maxXStep * 1000:0.0} mm in one frame");
    }

    [Fact]
    public void Landings_before_the_intro_is_over_are_ignored()
    {
        var rig = new FightCameraRig(T);
        var plain = new FightCameraRig(T);
        var time = 0.0;
        while (time < RigKit.IntroSeconds - 0.05)
        {
            rig.RegisterContact(ContactKind.Cross);
            rig.RegisterContact(ContactKind.Jab);
            Assert.Equal(plain.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide), rig.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
            Assert.Equal(0.0, rig.PushInM);
            time += RigKit.Dt;
        }

        for (var i = 0; i < 200; i++)
        {
            Assert.Equal(plain.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide), rig.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
        }

        Assert.Equal(0.0, rig.PushInM);
    }

    [Fact]
    public void Reset_clears_the_push_and_its_speed()
    {
        var used = RigKit.Settled(-1.5, RigKit.OpponentX);
        used.RegisterContact(ContactKind.Cross);
        RigKit.Run(used, 0.05, -1.5, RigKit.OpponentX); // in the middle of the ramp, speed far from 0
        Assert.True(used.PushInM > 0);
        used.Reset();
        Assert.Equal(0.0, used.PushInM);

        var fresh = new FightCameraRig(T);
        Assert.Equal(fresh.Pose, used.Pose);

        // Play the same script on both: the old speed must not leak into the next push.
        var steps = (int)Math.Round((RigKit.IntroSeconds + 1.0) / RigKit.Dt);
        for (var i = 0; i < steps; i++)
        {
            Assert.Equal(fresh.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide), used.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
        }

        fresh.RegisterContact(ContactKind.Jab);
        used.RegisterContact(ContactKind.Jab);
        for (var i = 0; i < 60; i++)
        {
            Assert.Equal(fresh.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide), used.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
        }
    }

    [Fact]
    public void Reset_during_a_fall_leaves_no_trace()
    {
        var used = RigKit.Settled(-1.5, RigKit.OpponentX);
        used.RegisterContact(ContactKind.Jab);
        RigKit.Run(used, 0.3, -1.5, RigKit.OpponentX); // in the fall
        used.Reset();
        var fresh = new FightCameraRig(T);
        for (var i = 0; i < 400; i++)
        {
            if (i == 150)
            {
                used.RegisterContact(ContactKind.Cross);
                fresh.RegisterContact(ContactKind.Cross);
            }

            Assert.Equal(fresh.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide), used.Tick(RigKit.Dt, -1.5, RigKit.OpponentX, RigKit.Wide));
        }
    }

    [Fact]
    public void Hold_seconds_is_validated_and_named_in_the_error()
    {
        var missing = Assert.Throws<CameraDataException>(() => CameraTuning.Parse(TestData.CameraEdited(n => n["punchIn"]!.AsObject().Remove("holdSeconds"))));
        Assert.Contains("holdSeconds", missing.Message, StringComparison.Ordinal);

        var negative = Assert.Throws<CameraDataException>(() => CameraTuning.Parse(TestData.CameraEdited(n => n["punchIn"]!["holdSeconds"] = -0.001)));
        Assert.Contains("holdSeconds", negative.Message, StringComparison.Ordinal);

        var zero = CameraTuning.Parse(TestData.CameraEdited(n => n["punchIn"]!["holdSeconds"] = 0));
        Assert.Equal(0.0, zero.PunchIn.HoldSeconds);
    }

    [Fact]
    public void A_zero_hold_still_gives_a_continuous_push_in()
    {
        var tuning = CameraTuning.Parse(TestData.CameraEdited(n => n["punchIn"]!["holdSeconds"] = 0));
        var rig = new FightCameraRig(tuning);
        RigKit.Run(rig, RigKit.IntroSeconds + 3, -1.5, RigKit.OpponentX);
        rig.RegisterContact(ContactKind.Cross);
        var previous = 0.0;
        var previousSpeed = 0.0;
        var peak = 0.0;
        for (var ms = 1; ms <= 800; ms++)
        {
            var p = tuning.Intro.EndDistanceM - rig.Tick(0.002, -1.5, RigKit.OpponentX, RigKit.Wide).Distance;
            var speed = (p - previous) / 0.002;
            if (ms > 1)
            {
                Assert.True(Math.Abs(speed - previousSpeed) <= 0.6, $"speed jumped at tick {ms}");
            }

            peak = Math.Max(peak, p);
            previous = p;
            previousSpeed = speed;
        }

        Assert.Equal(tuning.PunchIn.CrossM, peak, 9);
        Assert.Equal(0.0, previous);
    }

    // The shipped file is what the game loads: the numbers the report claims.
    [Fact]
    public void The_shipped_peaks_cap_and_times_are_the_documented_ones()
    {
        Assert.Equal(0.12, T.PunchIn.JabM);
        Assert.Equal(0.2, T.PunchIn.CrossM);
        Assert.Equal(0.3, T.PunchIn.MaxM);
        Assert.Equal(0.1, T.PunchIn.AttackSeconds);
        Assert.Equal(0.08, T.PunchIn.HoldSeconds);
        Assert.Equal(0.3, T.PunchIn.ReturnSeconds);
        Assert.True(T.PunchIn.AttackSeconds + T.PunchIn.HoldSeconds >= 0.17, "a combo (0.1 to 0.17 s apart) must merge into one push");
    }
}
