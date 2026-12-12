using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #31: the rig advances by the frame time it is given. The headless smoke measures the peak push-in on each ticked frame, so the same
/// contact gives a different measured peak for different frame schedules. These tests pin that dependence (the reason the smoke ticks the
/// camera with a fixed step) and that a fixed step always gives the same measurement.
/// </summary>
public class CameraFrameTimeTests
{
    private static readonly CameraTuning T = RigKit.Tuning;
    private const double P = -1.5;

    /// <summary>The largest push-in seen on any returned pose after one landed contact, when frames take <paramref name="steps"/> seconds in turn.</summary>
    private static double MeasuredPeak(ContactKind kind, params double[] steps)
    {
        var rig = RigKit.Settled(P, RigKit.OpponentX);
        rig.RegisterContact(kind);
        var peak = 0.0;
        foreach (var dt in steps)
        {
            var pose = rig.Tick(dt, P, RigKit.OpponentX, RigKit.Wide);
            peak = Math.Max(peak, T.Intro.EndDistanceM - pose.Distance);
        }

        return peak;
    }

    [Fact]
    public void The_measured_peak_barely_depends_on_the_frame_schedule()
    {
        // Issue #33: the push-in holds its peak for holdSeconds, so every frame schedule samples the full peak (before it, the 0.04 s ramp was
        // sampled at about 0.93 of the peak at 60 Hz and a 0.1 s hitch frame skipped the top).
        var jab = T.PunchIn.JabM;
        Assert.Equal(jab, MeasuredPeak(ContactKind.Jab, Enumerate(RigKit.Dt, 30)), 9);
        Assert.Equal(jab, MeasuredPeak(ContactKind.Jab, Enumerate(1.0 / 144, 90)), 9);
        Assert.Equal(jab, MeasuredPeak(ContactKind.Jab, Enumerate(1.0 / 30, 15)), 9);
        Assert.Equal(jab, MeasuredPeak(ContactKind.Jab, Enumerate(T.Follow.MaxFrameDeltaSeconds, 5)), 9);
    }

    [Theory]
    [InlineData(ContactKind.Jab)]
    [InlineData(ContactKind.Cross)]
    public void A_fixed_step_always_measures_the_same_peak_within_the_smoke_tolerance(ContactKind kind)
    {
        var peak = kind == ContactKind.Jab ? T.PunchIn.JabM : T.PunchIn.CrossM;
        var first = MeasuredPeak(kind, Enumerate(RigKit.Dt, 30));
        var second = MeasuredPeak(kind, Enumerate(RigKit.Dt, 30));
        Assert.Equal(first, second);
        Assert.True(Math.Abs(first - peak) <= 0.02, $"{kind}: fixed 1/60 s step measures {first:0.0000} m, the smoke accepts {peak} +- 0.02");
    }

    private static double[] Enumerate(double dt, int count)
    {
        var steps = new double[count];
        Array.Fill(steps, dt);
        return steps;
    }
}
