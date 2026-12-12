using System;

namespace Boxing.Core;

/// <summary>
/// One foot's offsets from its built place. <paramref name="Forward"/> is metres along the boxer's facing; Lift is a fraction of H;
/// YawDeg is a rotation about the vertical axis (positive = the same sense as <see cref="PoseBlend.TorsoTurn"/> positive);
/// HeelLiftDeg raises the heel about the ball of the foot.
/// </summary>
public readonly record struct FootPose(double Forward, double Lift, double YawDeg, double HeelLiftDeg);

/// <summary>
/// The legs and pelvis for one tick. HipDrop and HipShiftForward are fractions of H (drop positive down, shift positive toward the opponent),
/// HipShiftSide is a fraction of W (positive = the boxer's own right), PelvisYawDeg is degrees. Feet are by anatomical side. All zero = the built stance.
/// </summary>
public readonly record struct FootworkPose(double HipDrop, double HipShiftForward, double HipShiftSide, double PelvisYawDeg, FootPose Left, FootPose Right);

/// <summary>
/// Pure, deterministic footwork (issue #14). Call <see cref="Step"/> once per physics tick per boxer. It works in lead / rear roles and
/// maps to left / right with <see cref="StanceRules.LeadSide"/>, so southpaw is exactly the mirror of orthodox.
/// </summary>
public sealed class Footwork
{
    private readonly FootworkTuning _t;
    private readonly Stance _stance;
    private readonly double _crossTorsoTurnDeg;
    private readonly double _punchTurnRangeDeg;
    private readonly double _w;

    private double _u;
    private int _dir;
    private double _k = 1;
    private double _m;

    // Smoothed channels (playtest fix, PR #15): each moves toward its target by at most full-scale / transitionFrames per tick.
    private double _shiftForward;
    private double _shiftSide;
    private double _pelvisYaw;
    private double _footYaw;
    private double _heelLift;

    internal static double Slew(double current, double target, double maxStep)
    {
        var delta = target - current;
        return Math.Abs(delta) <= maxStep ? target : current + (Math.Sign(delta) * maxStep);
    }

    /// <param name="crossTorsoTurnDeg">The cross turn: the unit of <see cref="PoseBlend.TorsoTurn"/>.</param>
    /// <param name="punchTurnRangeDeg">The full-scale punch turn the pelvis smoothing is a share of (largest turn one way + largest the other, see <see cref="VisualTuning.PunchTurnRangeDeg"/>); null = the cross turn alone.</param>
    public Footwork(FootworkTuning tuning, Stance stance, double crossTorsoTurnDeg, double? punchTurnRangeDeg = null)
    {
        _t = tuning;
        _stance = stance;
        _crossTorsoTurnDeg = crossTorsoTurnDeg;
        _punchTurnRangeDeg = punchTurnRangeDeg ?? crossTorsoTurnDeg;
        _w = tuning.Step.CycleDistanceM / (tuning.Step.CycleDistanceM + tuning.Step.MaxGapWideningM);
    }

    /// <summary>Stride phase 0..1 (0 when no stride is shown).</summary>
    public double StridePhase => _u;

    /// <summary>
    /// Advances one tick. <paramref name="walked"/> is the distance walked this tick along the facing (positive toward the opponent),
    /// <paramref name="tick"/> the free-running tick counter that drives the idle bounce.
    /// </summary>
    public FootworkPose Step(double walked, PoseBlend pose, int tick)
    {
        UpdateStride(walked);

        var lead = StanceRules.LeadSide(_stance);
        var leadExtend = lead == BodySide.Left ? pose.LeftExtend : pose.RightExtend;
        var rearExtend = lead == BodySide.Left ? pose.RightExtend : pose.LeftExtend;
        var guard = pose.Guard;
        var slip = pose.Slip;
        var slipSign = pose.SlipSide == EvadeSide.Right ? 1.0 : pose.SlipSide == EvadeSide.Left ? -1.0 : 0.0;

        // Stride: first-moving foot and second foot (root-relative offsets and lifts).
        var d = _t.Step.CycleDistanceM;
        var s = _dir;
        var u = _u;
        var s1 = Math.Min(u / _w, 1.0);
        var s2 = Math.Clamp((u - (1 - _w)) / _w, 0.0, 1.0);
        var first = s * d * (s1 - u) * _k;
        var second = s * d * (s2 - u) * _k;
        var firstShape = u < _w ? Math.Sin(Math.PI * u / _w) : 0.0;
        var secondShape = u > 1 - _w ? Math.Sin(Math.PI * (u - (1 - _w)) / _w) : 0.0;
        var firstLift = _t.Step.LiftH * _k * firstShape;
        var secondLift = _t.Step.LiftH * _k * secondShape;
        var forward = _dir >= 0;
        var leadFoot = _dir == 0 ? default : forward ? new FootPose(first, firstLift, 0, 0) : new FootPose(second, secondLift, 0, 0);
        var rearFoot = _dir == 0 ? default : forward ? new FootPose(second, secondLift, 0, 0) : new FootPose(first, firstLift, 0, 0);

        // Cross: the rear foot pivots on its ball. Targets are slew-limited (see Slew) so poses ease in instead of snapping.
        var mirror = StanceRules.MirrorSign(_stance);
        var frames = _t.Smoothing.TransitionFrames;
        _footYaw = Slew(_footYaw, mirror * _t.Cross.RearFootPivotDeg * rearExtend, _t.Cross.RearFootPivotDeg / frames);
        _heelLift = Slew(_heelLift, _t.Cross.RearHeelLiftDeg * rearExtend, _t.Cross.RearHeelLiftDeg / frames);
        rearFoot = rearFoot with { YawDeg = _footYaw, HeelLiftDeg = _heelLift };

        // Hips: bounce (scaled), guard, punch or slip, walking bob.
        var bounceScale = (1 - _m) * (1 - (guard * (1 - _t.Guard.BounceShare)));
        var period = _t.Idle.BouncePeriodFrames;
        var t = (((tick % period) + period) % period) / (double)period;
        var bounce = _t.Idle.BounceH * bounceScale * ((1 - Math.Cos(2 * Math.PI * t)) / 2);
        var bob = _t.Step.WalkBobH * _k * _m * (1 - Math.Max(firstShape, secondShape));
        var drop = bounce
            + (_t.Guard.CrouchH * guard)
            + (_t.Jab.HipDropH * leadExtend)
            + (_t.Cross.HipDropH * rearExtend)
            + (_t.Slip.HipDropH * slip)
            + bob;
        var hipShare = _t.Cross.HipTurnShare;
        _shiftForward = Slew(_shiftForward, (_t.Jab.HipShiftForwardH * leadExtend) + (_t.Cross.HipShiftForwardH * rearExtend), Math.Max(_t.Jab.HipShiftForwardH, _t.Cross.HipShiftForwardH) / frames);
        _shiftSide = Slew(_shiftSide, _t.Slip.HipShiftSideW * slip * slipSign, _t.Slip.HipShiftSideW / frames);
        _pelvisYaw = Slew(_pelvisYaw, hipShare * ((_crossTorsoTurnDeg * pose.TorsoTurn) + pose.HookTurnDeg), Math.Abs(hipShare * _punchTurnRangeDeg) / frames);
        var shiftForward = _shiftForward;
        var shiftSide = _shiftSide;
        var pelvisYaw = _pelvisYaw;

        var left = lead == BodySide.Left ? leadFoot : rearFoot;
        var right = lead == BodySide.Left ? rearFoot : leadFoot;
        return new FootworkPose(drop, shiftForward, shiftSide, pelvisYaw, left, right);
    }

    private void UpdateStride(double walked)
    {
        var step = 1.0 / _t.Step.SettleFrames;
        var dir = walked > 1e-12 ? 1 : walked < -1e-12 ? -1 : 0;
        _m = dir != 0 ? Math.Min(1, _m + step) : Math.Max(0, _m - step);

        if (dir != 0 && (_dir == 0 || _dir == dir))
        {
            _dir = dir;
            _k = Math.Min(1, _k + step);
            _u += Math.Abs(walked) / _t.Step.CycleDistanceM;
            while (_u >= 1)
            {
                _u -= 1;
            }

            return;
        }

        // Stopped, or turned around mid-stride: ease the shown stride back to the built stance, then reset.
        if (_dir != 0)
        {
            _k -= step;
            if (_k <= 1e-9)
            {
                _u = 0;
                _k = 1;
                _dir = 0;
            }
        }
    }
}

/// <summary>Keeps a leg within reach when the stance opens: the hips sink just enough.</summary>
public static class LegReach
{
    /// <summary>How far (metres, >= 0) the hip must drop so that the ankle is within <paramref name="maxLength"/> of it.</summary>
    public static double Sink(Vec3 hip, Vec3 ankle, double maxLength)
    {
        var dx = hip.X - ankle.X;
        var dz = hip.Z - ankle.Z;
        var dy = hip.Y - ankle.Y;
        var horizontalSquared = (dx * dx) + (dz * dz);
        var vertical = Math.Sqrt(Math.Max(0, (maxLength * maxLength) - horizontalSquared));
        return dy > vertical ? dy - vertical : 0.0;
    }
}
