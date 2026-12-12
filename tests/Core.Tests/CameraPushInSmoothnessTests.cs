using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #33: "when a punch lands, the camera stutters". The push-in is driven with the real fighter's contact times (a jab, a cross and combos of
/// jabs, crosses, hooks and uppercuts, at 60 ticks per second) and sampled per rendered frame at 60, 144 and 30 frames per second and with a jittered
/// 60 fps. The stutter is measured as (a) velocity kinks (the camera speed jumping in a single instant), (b) several in-and-out pulses in one combo
/// and (c) a snap (a big share of the distance in one frame). The camera X never moves on a landing (the fighters stand still while punching).
/// </summary>
public class CameraPushInSmoothnessTests
{
    private readonly ITestOutputHelper _out;

    public CameraPushInSmoothnessTests(ITestOutputHelper output) => _out = output;

    private static readonly CameraTuning T = RigKit.Tuning;

    public static IEnumerable<object[]> AllScenarios()
    {
        for (var i = 0; i < StutterKit.Scenarios.Length; i++)
        {
            yield return new object[] { i };
        }
    }

    public static IEnumerable<object[]> AllScenariosAndFrames()
    {
        for (var i = 0; i < StutterKit.Scenarios.Length; i++)
        {
            for (var f = 0; f < StutterKit.FrameModels.Length; f++)
            {
                yield return new object[] { i, f };
            }
        }
    }

    private static StutterMeasure Run(int scenario, double[] dts)
    {
        var (_, punches, gap) = StutterKit.Scenarios[scenario];
        return StutterKit.Measure(T, punches, gap, dts);
    }

    // (a) The camera speed never jumps: sampled every millisecond, the speed changes by only a little between two samples.
    [Theory]
    [MemberData(nameof(AllScenarios))]
    public void The_push_in_speed_has_no_kink(int scenario)
    {
        var dts = new double[1500];
        Array.Fill(dts, 0.001);
        var m = Run(scenario, dts);
        _out.WriteLine($"{StutterKit.Scenarios[scenario].Name}: max speed change between 1 ms samples {m.MaxVelocityJump:0.00} m/s");
        Assert.True(m.MaxVelocityJump <= 0.35, $"{StutterKit.Scenarios[scenario].Name}: the push-in speed jumped by {m.MaxVelocityJump:0.00} m/s within 1 ms");
    }

    // (b) One combo is one push in and one way back, not a pulse per punch.
    [Theory]
    [MemberData(nameof(AllScenariosAndFrames))]
    public void A_combo_is_one_push_in_and_one_return(int scenario, int frame)
    {
        var model = StutterKit.FrameModels[frame];
        var m = Run(scenario, model.Dts);
        _out.WriteLine($"{StutterKit.Scenarios[scenario].Name} @ {model.Name}: reversals {m.Reversals}");
        Assert.True(m.Reversals <= 1, $"{StutterKit.Scenarios[scenario].Name} @ {model.Name}: the push-in changed direction {m.Reversals} times");
    }

    // (c) No snap: at 60 fps the camera never covers more than 2 percent of its distance in one frame, and never moves faster than 3.5 m/s.
    [Theory]
    [MemberData(nameof(AllScenarios))]
    public void The_push_in_does_not_snap_at_60_fps(int scenario)
    {
        var m = Run(scenario, StutterKit.FrameModels[0].Dts);
        _out.WriteLine($"{StutterKit.Scenarios[scenario].Name}: max step {m.MaxStepM * 100:0.0} cm = {m.MaxStepShare * 100:0.00} % of the distance, peak speed {m.PeakSpeed:0.00} m/s");
        Assert.True(m.MaxStepShare <= 0.02, $"{StutterKit.Scenarios[scenario].Name}: {m.MaxStepShare * 100:0.00} % of the distance in one frame");
        Assert.True(m.PeakSpeed <= 3.5, $"{StutterKit.Scenarios[scenario].Name}: {m.PeakSpeed:0.00} m/s");
    }

    // Hypothesis 3 of the report: a landing never moves the camera sideways (fighters stand still while punching), at any frame rate.
    [Theory]
    [MemberData(nameof(AllScenariosAndFrames))]
    public void A_landing_never_moves_the_camera_sideways(int scenario, int frame)
    {
        var m = Run(scenario, StutterKit.FrameModels[frame].Dts);
        Assert.Equal(0.0, m.MaxXStepM, 9);
    }

    // The push-in stays small and quick: never past the cap, and back to zero well inside a second after the last contact.
    [Theory]
    [MemberData(nameof(AllScenarios))]
    public void The_push_in_stays_small_and_is_gone_within_a_second_of_the_last_contact(int scenario)
    {
        var (_, punches, gap) = StutterKit.Scenarios[scenario];
        var contacts = StutterKit.Contacts(punches, gap);
        var dts = new double[240];
        Array.Fill(dts, 1.0 / 60);
        var trace = StutterKit.Trace(T, punches, gap, dts, out _, out _);
        var lastContact = contacts[^1].Time;
        for (var i = 1; i < trace.Length; i++)
        {
            var push = T.Intro.EndDistanceM - trace[i];
            Assert.True(push <= T.PunchIn.MaxM + 1e-9, $"over the cap at frame {i}");
            if (i / 60.0 >= lastContact + 0.8)
            {
                Assert.True(push < 1e-9, $"still pushed in {i / 60.0 - lastContact:0.00} s after the last contact");
            }
        }
    }

    // A second contact at any moment of the first push (ramp, hold, fall) keeps the speed continuous and never passes the cap.
    [Theory]
    [InlineData(ContactKind.Jab, ContactKind.Jab)]
    [InlineData(ContactKind.Cross, ContactKind.Jab)]
    [InlineData(ContactKind.Jab, ContactKind.Cross)]
    [InlineData(ContactKind.Cross, ContactKind.Cross)]
    public void A_second_contact_at_any_moment_never_kinks_the_speed(ContactKind first, ContactKind second)
    {
        const double Step = 0.001;
        var o = RigKit.OpponentX;
        for (var gapMs = 5; gapMs <= 700; gapMs += 5)
        {
            var rig = RigKit.Settled(-1.5, o);
            rig.RegisterContact(first);
            var previous = rig.Pose.Distance;
            var previousSpeed = 0.0;
            for (var ms = 1; ms <= 1500; ms++)
            {
                if (ms == gapMs)
                {
                    rig.RegisterContact(second);
                }

                var pose = rig.Tick(Step, -1.5, o, RigKit.Wide);
                var speed = (pose.Distance - previous) / Step;
                Assert.True(Math.Abs(speed - previousSpeed) <= 0.35, $"{first} then {second} {gapMs} ms later: the speed jumped by {Math.Abs(speed - previousSpeed):0.00} m/s at {ms} ms");
                Assert.True(T.Intro.EndDistanceM - pose.Distance <= T.PunchIn.MaxM + 1e-9, $"over the cap at {ms} ms");
                Assert.True(pose.Distance <= T.Intro.EndDistanceM + 1e-9, $"pulled out past the rest distance at {ms} ms");
                previous = pose.Distance;
                previousSpeed = speed;
            }
        }
    }
}
