using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>Global switch for the footwork animation. Off means the legs and pelvis stay exactly as built (the behaviour before issue #14).</summary>
public static class FootworkSwitch
{
    public static bool Enabled { get; set; } = true;
}

/// <summary>
/// Poses one boxer's legs, shorts and waistband from the pure <see cref="Footwork"/> (Boxing.Core). Thin adapter: Core decides the
/// numbers, this class moves the primitive parts. Both legs are solved with <see cref="TwoBoneArm"/> so thigh and shin keep their built
/// length. <see cref="Tick"/> returns the offset the upper body rides with (hip drop, shift and any extra sink to keep the legs in reach).
/// </summary>
public sealed class FighterFootwork
{
    private readonly Footwork _core;
    private readonly UpperBodyLean _lean;
    private readonly float _facing;
    private readonly float _height;
    private readonly float _width;
    private readonly Node3D _shorts;
    private readonly Node3D _waistband;
    private readonly Transform3D _shortsHome;
    private readonly Transform3D _waistbandHome;
    private readonly Leg _left;
    private readonly Leg _right;
    private readonly Vector3 _pelvisCentre;

    public FighterFootwork(Node3D root, FighterDef fighter, FighterRoster roster, MoveSet moves, FootworkTuning tuning, Stance stance, float facing)
    {
        _core = new Footwork(tuning, stance, moves.Visual.CrossTorsoTurnDeg, moves.Visual.PunchTurnRangeDeg);
        _lean = new UpperBodyLean(tuning, moves.Visual);
        _facing = facing;
        _height = (float)(roster.BaseHeight * fighter.Look.HeightScale);
        _width = (float)(roster.BaseWidth * fighter.Look.WidthScale);
        _shorts = root.GetNode<Node3D>("Shorts");
        _waistband = root.GetNode<Node3D>("Waistband");
        _shortsHome = _shorts.Transform;
        _waistbandHome = _waistband.Transform;
        _left = new Leg(root, "L");
        _right = new Leg(root, "R");
        _pelvisCentre = new Vector3(0f, (_left.Hip.Y + _right.Hip.Y) * 0.5f, 0f);
    }

    /// <summary>The Core footwork state (for tests and the smoke).</summary>
    public Footwork Core => _core;

    /// <summary>The smoothed upper-body lean of the last <see cref="Tick"/> (the animator poses the torso, shoulders and head with it).</summary>
    public UpperBodyPose Lean { get; private set; }

    /// <summary>Advances the footwork one tick and poses the lower body. Returns the translation the upper body must follow.</summary>
    public Vector3 Tick(double walked, PoseBlend blend, int tick)
    {
        var pose = _core.Step(walked, blend, tick);
        Lean = _lean.Step(blend);

        var drop = (float)pose.HipDrop * _height;
        var shift = new Vector3(_facing * (float)pose.HipShiftForward * _height, -drop, _facing * (float)pose.HipShiftSide * _width);
        var yaw = new Basis(Vector3.Up, Mathf.DegToRad((float)pose.PelvisYawDeg));

        var hipL = _pelvisCentre + (yaw * (_left.Hip - _pelvisCentre)) + shift;
        var hipR = _pelvisCentre + (yaw * (_right.Hip - _pelvisCentre)) + shift;
        var ankleL = _left.Target(pose.Left, _facing, _height);
        var ankleR = _right.Target(pose.Right, _facing, _height);

        // The stance opening (or a pivot) can put an ankle out of reach: sink the hips just enough so no leg stretches.
        var sink = Math.Max(
            LegReach.Sink(ToVec(hipL), ToVec(ankleL.Ankle), _left.MaxLength),
            LegReach.Sink(ToVec(hipR), ToVec(ankleR.Ankle), _right.MaxLength));
        var sinkVec = new Vector3(0f, -(float)sink, 0f);
        shift += sinkVec;

        _left.Pose(hipL + sinkVec, ankleL);
        _right.Pose(hipR + sinkVec, ankleR);

        var pelvis = new Transform3D(yaw, shift);
        _shorts.Transform = new Transform3D(pelvis.Basis * _shortsHome.Basis, _shortsHome.Origin + shift);
        _waistband.Transform = new Transform3D(pelvis.Basis * _waistbandHome.Basis, _waistbandHome.Origin + shift);
        return shift;
    }

    /// <summary>Puts the legs, shorts and waistband back to the exact built pose.</summary>
    public void Restore()
    {
        _shorts.Transform = _shortsHome;
        _waistband.Transform = _waistbandHome;
        _left.Restore();
        _right.Restore();
    }

    private static Vec3 ToVec(Vector3 v) => new(v.X, v.Y, v.Z);

    private static Vector3 ToVector(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    private readonly record struct FootTarget(Transform3D Foot, Vector3 Ankle);

    /// <summary>One leg's built geometry, read back from the primitive parts.</summary>
    private sealed class Leg
    {
        private readonly MeshInstance3D _upper;
        private readonly MeshInstance3D _lower;
        private readonly MeshInstance3D _foot;
        private readonly Transform3D _upperHome;
        private readonly Transform3D _lowerHome;
        private readonly Transform3D _footHome;
        private readonly float _upperLength;
        private readonly float _lowerLength;
        private readonly Vector3 _kneeHome;
        private readonly Vector3 _ankleHome;
        private readonly Vector3 _footSize;
        private readonly float _footLength;

        public Leg(Node3D root, string side)
        {
            _upper = root.GetNode<MeshInstance3D>("UpperLeg" + side);
            _lower = root.GetNode<MeshInstance3D>("LowerLeg" + side);
            _foot = root.GetNode<MeshInstance3D>("Foot" + side);
            _upperHome = _upper.Transform;
            _lowerHome = _lower.Transform;
            _footHome = _foot.Transform;
            _upperLength = ((CylinderMesh)_upper.Mesh).Height;
            _lowerLength = ((CylinderMesh)_lower.Mesh).Height;
            var upperHalf = _upperHome.Basis.Y.Normalized() * (_upperLength * 0.5f);
            var lowerHalf = _lowerHome.Basis.Y.Normalized() * (_lowerLength * 0.5f);
            Hip = _upperHome.Origin - upperHalf;
            _kneeHome = _upperHome.Origin + upperHalf;
            _ankleHome = _lowerHome.Origin + lowerHalf;
            _footSize = ((BoxMesh)_foot.Mesh).Size;
            _footLength = _footSize.X;
        }

        public Vector3 Hip { get; }

        /// <summary>Longest hip-to-ankle distance the solve allows (just under the sum of the limb lengths).</summary>
        public double MaxLength => (_upperLength + _lowerLength) * 0.999;

        /// <summary>The foot's pose and its ankle point for the Core foot offsets.</summary>
        public FootTarget Target(FootPose pose, float facing, float height)
        {
            var offset = new Vector3(facing * (float)pose.Forward, (float)pose.Lift * height, 0f);

            // Pivot about the ball of the foot (on the floor, a quarter foot ahead of the box centre): yaw about the vertical, then heel up.
            var centre = _footHome.Origin;
            var ball = new Vector3(centre.X + (facing * _footLength * 0.25f), 0f, centre.Z);
            var pitch = new Basis(new Vector3(0f, 0f, 1f), -facing * Mathf.DegToRad((float)pose.HeelLiftDeg));
            var rotation = new Basis(Vector3.Up, Mathf.DegToRad((float)pose.YawDeg)) * pitch;
            var foot = new Transform3D(rotation * _footHome.Basis, ball + (rotation * (centre - ball)) + offset);

            // Never below the floor: raise the whole foot (and its ankle) if a corner dips.
            var lowest = float.MaxValue;
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    ((i & 1) == 0 ? -1f : 1f) * _footSize.X * 0.5f,
                    ((i & 2) == 0 ? -1f : 1f) * _footSize.Y * 0.5f,
                    ((i & 4) == 0 ? -1f : 1f) * _footSize.Z * 0.5f);
                lowest = Math.Min(lowest, (foot * corner).Y);
            }

            var raise = lowest < -1e-5f ? -lowest : 0f;
            foot.Origin += new Vector3(0f, raise, 0f);
            var ankle = ball + (rotation * (_ankleHome - ball)) + offset + new Vector3(0f, raise, 0f);
            return new FootTarget(foot, ankle);
        }

        public void Pose(Vector3 hip, FootTarget target)
        {
            // The hint is the built knee carried along with the moved leg, so the knee keeps pointing the built way.
            var midHome = (Hip + _ankleHome) * 0.5f;
            var mid = (hip + target.Ankle) * 0.5f;
            var hint = _kneeHome + (mid - midHome);
            var (knee, ankle) = TwoBoneArm.Solve(ToVec(hip), ToVec(target.Ankle), _upperLength, _lowerLength, ToVec(hint));
            var kneeV = ToVector(knee);
            var ankleV = ToVector(ankle);
            _upper.Transform = FighterAnimator.Limb(hip, kneeV, _upperLength);
            _lower.Transform = FighterAnimator.Limb(kneeV, ankleV, _lowerLength);
            var foot = target.Foot;
            foot.Origin += ankleV - target.Ankle;
            _foot.Transform = foot;
        }

        public void Restore()
        {
            _upper.Transform = _upperHome;
            _lower.Transform = _lowerHome;
            _foot.Transform = _footHome;
        }
    }
}
