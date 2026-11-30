using System;

namespace Boxing.Core;

/// <summary>
/// The upper body's lean for one tick: YawDeg is the turn about the spine (cross turn plus slip turn), RollDeg the slip lean before the
/// facing sign is applied, DipH the slip dip as a fraction of H after the hips' share is taken off (positive = down).
/// </summary>
public readonly record struct UpperBodyPose(double YawDeg, double RollDeg, double DipH);

/// <summary>
/// Pure, deterministic smoothing of the upper-body lean (issue #14 playtest round 2). The raw lean comes from the <see cref="PoseBlend"/> every
/// tick, and a slip that is cancelled into a punch would drop it to the punch's lean in one tick. Each channel instead moves toward its raw
/// value by at most (its largest possible swing / <c>smoothing.upperBodyFrames</c>) per tick and never overshoots. Animation only.
/// </summary>
public sealed class UpperBodyLean
{
    private readonly VisualTuning _v;
    private readonly double _hipDropH;
    private readonly double _yawStep;
    private readonly double _rollStep;
    private readonly double _dipStep;
    private UpperBodyPose _now;

    public UpperBodyLean(FootworkTuning tuning, VisualTuning visual)
    {
        _v = visual;
        _hipDropH = tuning.Slip.HipDropH;
        var frames = (double)tuning.Smoothing.UpperBodyFrames;
        _yawStep = (visual.CrossTorsoTurnDeg + visual.SlipTurnDeg) / frames;
        _rollStep = 2 * visual.SlipLeanDeg / frames;
        _dipStep = (visual.SlipHeadDropH - _hipDropH) / frames;
    }

    /// <summary>The unsmoothed lean for a blend; <paramref name="hipDropH"/> is the share of the slip dip the hips already took (0 without footwork).</summary>
    public static UpperBodyPose Raw(PoseBlend pose, VisualTuning visual, double hipDropH)
    {
        var sign = pose.SlipSide == EvadeSide.Right ? 1.0 : pose.SlipSide == EvadeSide.Left ? -1.0 : 0.0;
        return new UpperBodyPose(
            (visual.CrossTorsoTurnDeg * pose.TorsoTurn) + (visual.SlipTurnDeg * pose.Slip * sign),
            visual.SlipLeanDeg * pose.Slip * sign,
            (visual.SlipHeadDropH - hipDropH) * pose.Slip);
    }

    /// <summary>Advances one tick toward the raw lean of <paramref name="pose"/> and returns the smoothed lean.</summary>
    public UpperBodyPose Step(PoseBlend pose)
    {
        var raw = Raw(pose, _v, _hipDropH);
        _now = new UpperBodyPose(
            Footwork.Slew(_now.YawDeg, raw.YawDeg, _yawStep),
            Footwork.Slew(_now.RollDeg, raw.RollDeg, _rollStep),
            Footwork.Slew(_now.DipH, raw.DipH, _dipStep));
        return _now;
    }
}
