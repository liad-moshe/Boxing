using System;

namespace Boxing.Core;

/// <summary>
/// Pure state of the struck boxer's guard opening (issue #22, extra X3). Two channels, <see cref="HeadOpen"/> and <see cref="BodyOpen"/> (each 0 to 1,
/// sum never above 1). <see cref="Open"/> sets the goal for a struck part: each channel rises or falls from its current value to its goal over the
/// kind's attackFrames with an ease-out (fast start, a quick flinch), so a new Open at any moment never jumps and a switch of part cross-fades. The guard then holds while the
/// attacker is in a landing punch and holdFrames ticks after it, then both channels fall to exactly 0 over returnFrames with smoothstep. Call Open (if a landing
/// punch started) then <see cref="Step"/> once per tick.
/// </summary>
public sealed class GuardOpen
{
    private readonly GuardOpenTuning _t;
    private GuardOpenTiming _timing;
    private double _fromHead;
    private double _fromBody;
    private double _goalHead;
    private double _goalBody;
    private int _steps;
    private int _falseTicks;
    private bool _active;

    public GuardOpen(GuardOpenTuning tuning)
    {
        _t = tuning;
        _timing = tuning.Jab;
    }

    public double HeadOpen { get; private set; }

    public double BodyOpen { get; private set; }

    /// <summary>The goal for a struck part (Head and Neck open the head channel, Torso the body channel); restarts the rise from the current values.</summary>
    public void Open(ContactKind kind, StruckPart part)
    {
        _timing = _t.Timing(kind);
        (_fromHead, _fromBody) = (HeadOpen, BodyOpen);
        (_goalHead, _goalBody) = part == StruckPart.Torso ? (0.0, 1.0) : (1.0, 0.0);
        _steps = 0;
        _falseTicks = 0;
        _active = true;
    }

    /// <summary>Advances one tick; <paramref name="attackerInLandingPunch"/> keeps the guard open. The first step after Open is the first tick of the rise.</summary>
    public (double Head, double Body) Step(bool attackerInLandingPunch)
    {
        if (!_active)
        {
            return (0, 0);
        }

        _steps++;
        var attack = _timing.AttackFrames;
        if (_steps < attack)
        {
            var u = 1 - ((double)_steps / attack);
            var s = 1 - (u * u);
            HeadOpen = _fromHead + ((_goalHead - _fromHead) * s);
            BodyOpen = _fromBody + ((_goalBody - _fromBody) * s);
            return (HeadOpen, BodyOpen);
        }

        // The rise is over (this tick included); hold, then return. A true input only restarts the hold count while the hold lasts.
        _falseTicks = attackerInLandingPunch && _falseTicks <= _timing.HoldFrames + 1 ? 0 : _falseTicks + 1;
        var k = _falseTicks - _timing.HoldFrames - 1;
        if (k >= _timing.ReturnFrames)
        {
            (HeadOpen, BodyOpen, _active) = (0, 0, false);
        }
        else
        {
            var keep = k <= 0 ? 1.0 : 1 - Smooth((double)k / _timing.ReturnFrames);
            (HeadOpen, BodyOpen) = (_goalHead * keep, _goalBody * keep);
        }

        return (HeadOpen, BodyOpen);
    }

    private static double Smooth(double u) => u * u * (3 - (2 * u));
}

/// <summary>
/// The struck boxer's arm with the guard open (issue #22): the wrist target and elbow hint of the existing arm solve move by the open pose
/// (weighted by the head and body amounts) and the limbs keep their built lengths. In the struck boxer's own local frame; the shoulder never moves.
/// </summary>
public static class GuardOpenArm
{
    /// <summary>The solved elbow, wrist and glove centre.</summary>
    public readonly record struct Result(Vec3 Elbow, Vec3 Wrist, Vec3 Glove);

    /// <summary>The offsets (wrist target, elbow hint) at the given amounts. <paramref name="facing"/> is the struck boxer's own facing (+1 faces +X): the glove pulls back against it.</summary>
    public static (Vec3 Wrist, Vec3 Elbow) Offsets(ArmRest rest, double headOpen, double bodyOpen, GuardOpenTuning t, double h, double w, double facing)
    {
        var side = Math.Sign(rest.Wrist.Z);
        var wrist = new Vec3(0, 0, 0);
        var elbow = new Vec3(0, 0, 0);
        foreach (var (amount, pose) in new[] { (headOpen, t.Head), (bodyOpen, t.Body) })
        {
            var outward = side * pose.OutwardW * w;
            var up = pose.UpH * h;
            wrist += new Vec3(-facing * pose.BackH * h, up, outward) * amount;
            elbow += new Vec3(0, up * pose.ElbowUpShare, outward * pose.ElbowOutwardShare) * amount;
        }

        return (wrist, elbow);
    }

    public static Result Solve(ArmRest rest, double headOpen, double bodyOpen, GuardOpenTuning t, double h, double w, double facing)
    {
        var restDir = rest.Wrist - rest.Elbow;
        if (headOpen <= 0 && bodyOpen <= 0)
        {
            return new Result(rest.Elbow, rest.Wrist, rest.Wrist + (restDir * (rest.GloveOffset / restDir.Length)));
        }

        var (wristOffset, elbowOffset) = Offsets(rest, headOpen, bodyOpen, t, h, w, facing);
        var (elbow, wrist) = TwoBoneArm.Solve(rest.Shoulder, rest.Wrist + wristOffset, rest.UpperLength, rest.ForeLength, rest.Elbow + elbowOffset);
        var dir = wrist - elbow;
        return new Result(elbow, wrist, wrist + (dir * (rest.GloveOffset / dir.Length)));
    }
}
