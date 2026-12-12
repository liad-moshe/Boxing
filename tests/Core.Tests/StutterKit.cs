using System;
using System.Collections.Generic;

namespace Boxing.Core.Tests;

/// <summary>What the camera did on the rendered frames of one scripted fight (issue #33).</summary>
internal sealed record StutterMeasure(
    int Contacts,
    double MaxStepM,
    double MaxStepShare,
    double MaxVelocityJump,
    double PeakSpeed,
    int Reversals,
    double PeakM,
    double MaxXStepM);

/// <summary>A render-frame schedule: the list of frame times (seconds) the camera is ticked with.</summary>
internal sealed record FrameModel(string Name, double[] Dts);

/// <summary>
/// Deterministic driver for the camera-stutter tests: it throws a chain of punches with the real <see cref="PlayerFighter"/> at 60 ticks per second,
/// takes the tick of every landed punch, and feeds a <see cref="FightCameraRig"/> the way the game does: contacts are registered in the physics tick
/// and the rig ticks once per rendered frame (the frame times of a <see cref="FrameModel"/>).
/// </summary>
internal static class StutterKit
{
    private const double PhysicsDt = 1.0 / 60.0;

    public static CameraTuning Camera() => RigKit.Tuning;

    /// <summary>A hand of punches and the root gap at which they are thrown (so that all of them are in reach).</summary>
    public static readonly (string Name, (FighterState Move, bool Body)[] Punches, double Gap)[] Scenarios =
    {
        ("Jab", new[] { (FighterState.Jab, false) }, 1.0),
        ("Cross", new[] { (FighterState.Cross, false) }, 1.0),
        ("One-Two", new[] { (FighterState.Jab, false), (FighterState.Cross, false) }, 1.0),
        ("Double Jab", new[] { (FighterState.Jab, false), (FighterState.Jab, false) }, 1.0),
        ("One-Two-Hook", new[] { (FighterState.Jab, false), (FighterState.Cross, false), (FighterState.LeadHook, false) }, 0.8),
        ("Hook,Uppercut,Hook", new[] { (FighterState.LeadHook, false), (FighterState.RearUppercut, true), (FighterState.LeadHook, false) }, 0.8),
        ("Uppercut,Hook", new[] { (FighterState.RearUppercut, true), (FighterState.LeadHook, false) }, 0.8),
    };

    public static readonly FrameModel[] FrameModels =
    {
        new("60 fps", Fixed(1.0 / 60, 240)),
        new("144 fps", Fixed(1.0 / 144, 576)),
        new("30 fps", Fixed(1.0 / 30, 120)),
        new("60 jitter", Jittered(1.0 / 60, 240, 0.25)),
    };

    private static double[] Fixed(double dt, int count)
    {
        var steps = new double[count];
        Array.Fill(steps, dt);
        return steps;
    }

    private static double[] Jittered(double dt, int count, double share)
    {
        var steps = new double[count];
        var state = 12345u;
        for (var i = 0; i < count; i++)
        {
            state = (state * 1664525u) + 1013904223u;
            var unit = ((state >> 8) / (double)(1 << 24) * 2) - 1;
            steps[i] = dt * (1 + (share * unit));
        }

        return steps;
    }

    /// <summary>The (time in seconds, kind) of every landed punch of the chain, thrown with each press on the first Recovery tick of the punch before.</summary>
    public static List<(double Time, ContactKind Kind)> Contacts((FighterState Move, bool Body)[] punches, double gap)
    {
        var moves = TestData.Moves();
        var sim = new Sim(moves, gap);
        var list = new List<(double, ContactKind)>();
        var index = 0;
        var press = Sim.Press(punches[0].Move, punches[0].Body);
        for (var guard = 0; guard < 300; guard++)
        {
            sim.Step(press);
            press = default;
            var f = sim.Fighter;
            if (f.Contact != ContactKind.None)
            {
                list.Add((sim.Tick * PhysicsDt, f.Contact));
            }

            if (index + 1 < punches.Length && f.State == punches[index].Move && f.Phase == MovePhase.Active && f.PhaseFrame == moves.Get(f.State).ActiveFrames)
            {
                index++;
                press = Sim.Press(punches[index].Move, punches[index].Body);
            }

            if (f.State == FighterState.Idle && index + 1 >= punches.Length)
            {
                break;
            }
        }

        return list;
    }

    /// <summary>Settles a rig at the fight position, then runs the frames and measures the distance (and X) trace from the first punch's tick on.</summary>
    public static StutterMeasure Measure(CameraTuning tuning, (FighterState Move, bool Body)[] punches, double gap, double[] dts, bool aspect21 = false)
    {
        var trace = Trace(tuning, punches, gap, dts, out var xs, out var count);
        return Summarise(tuning, trace, xs, dts, count);
    }

    public static double[] Trace(CameraTuning tuning, (FighterState Move, bool Body)[] punches, double gap, double[] dts, out double[] xs, out int contactCount)
    {
        var o = RigKit.OpponentX;
        var p = o - gap;
        var rig = new FightCameraRig(tuning);
        RigKit.Run(rig, tuning.Intro.HoldSeconds + tuning.Intro.ZoomSeconds + (10 * tuning.Follow.SmoothSeconds), p, o);
        var contacts = Contacts(punches, gap);
        contactCount = contacts.Count;
        var next = 0;
        var time = 0.0;
        var distance = new double[dts.Length + 1];
        xs = new double[dts.Length + 1];
        distance[0] = rig.Pose.Distance;
        xs[0] = rig.Pose.X;

        // The first punch lands about 6 ticks after its press (press at physics tick 1); render frames start at time 0 with contacts at k / 60.
        for (var i = 0; i < dts.Length; i++)
        {
            time += dts[i];
            while (next < contacts.Count && contacts[next].Time <= time + 1e-9)
            {
                rig.RegisterContact(contacts[next].Kind);
                next++;
            }

            var pose = rig.Tick(dts[i], p, o, RigKit.Wide);
            distance[i + 1] = pose.Distance;
            xs[i + 1] = pose.X;
        }

        return distance;
    }

    public static StutterMeasure Summarise(CameraTuning tuning, double[] distance, double[] xs, double[] dts, int contacts)
    {
        var maxStep = 0.0;
        var maxShare = 0.0;
        var maxJump = 0.0;
        var peakSpeed = 0.0;
        var reversals = 0;
        var peak = 0.0;
        var maxX = 0.0;
        var lastVelocity = 0.0;
        var lastSign = 0;
        for (var i = 1; i < distance.Length; i++)
        {
            var step = distance[i] - distance[i - 1];
            var v = step / dts[i - 1];
            maxStep = Math.Max(maxStep, Math.Abs(step));
            maxShare = Math.Max(maxShare, Math.Abs(step) / distance[i - 1]);
            maxJump = Math.Max(maxJump, Math.Abs(v - lastVelocity));
            peakSpeed = Math.Max(peakSpeed, Math.Abs(v));
            peak = Math.Max(peak, tuning.Intro.EndDistanceM - distance[i]);
            maxX = Math.Max(maxX, Math.Abs(xs[i] - xs[i - 1]));
            var sign = Math.Abs(v) < 1e-6 ? 0 : Math.Sign(v);
            if (sign != 0)
            {
                if (lastSign != 0 && sign != lastSign)
                {
                    reversals++;
                }

                lastSign = sign;
            }

            lastVelocity = v;
        }

        return new StutterMeasure(contacts, maxStep, maxShare, maxJump, peakSpeed, reversals, peak, maxX);
    }
}
