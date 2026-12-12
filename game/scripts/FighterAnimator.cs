using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Global switch for the landed-punch look (issue #21): the glove stopping on the struck body, the lean-in, the glove squash and the struck boxer's
/// hit reaction. Off gives exactly the poses from before the feature; the smoke uses it to compare runs. It changes nothing in the fight.
/// </summary>
public static class HitReactionSwitch
{
    public static bool Enabled { get; set; } = true;
}

/// <summary>The punching glove's squash for one tick: which glove, and its length along its axis as a share of the built length.</summary>
public readonly record struct GloveSquashState(BodySide Side, double Scale);

/// <summary>A landing punch or short head miss for the animator (issues #21, #24): the Core geometry, this tick's plan (full travel, lean, stretch and vertical aim; the animator scales them by the pose blend) and the surface clearance that keeps the glove out of the struck boxer.</summary>
public readonly record struct LandingPunch(PunchContact Contact, PunchPlan Plan, Clearance? Clearance = null, HookStyle? Hook = null);

/// <summary>
/// Poses the existing primitive boxer parts from a <see cref="PoseBlend"/> (guard, jab, cross, slips).
/// Code-driven only: no AnimationPlayer, no assets. The blend amounts come from Boxing.Core; the offsets come
/// from the data file's <see cref="VisualTuning"/>. At an all-zero blend every part is restored to the exact
/// pose it was built in. Parts are anatomical (<c>GloveL</c> is always the left glove); the stance decides which arm gets the cross's extra reach.
/// </summary>
public sealed class FighterAnimator
{
    // Parts that move rigidly with the upper body when it dips, leans or turns.
    private static readonly string[] UpperBodyParts = { "Head", "Hair", "Neck", "EyeL", "EyeR", "Nose", "Mouth", "Torso" };

    // The head group tips and turns on a hit; the neck stays with the torso.
    private static readonly bool[] IsHeadPart = { true, true, false, true, true, true, true, false };

    /// <summary>The punching shoulder drives forward by this fraction of the glove's extension.</summary>
    private const float ShoulderShare = 0.25f;

    private readonly MoveSet _moves;
    private readonly float _facing;
    private readonly float _height;
    private readonly float _width;
    private readonly float _pivotY;
    private readonly float _skullBaseY;
    private readonly (Node3D Node, Transform3D Home)[] _upper;
    private readonly Arm _left;
    private readonly Arm _right;
    private readonly float _leftExtraReach;
    private readonly float _rightExtraReach;

    public FighterAnimator(Node3D root, FighterDef fighter, FighterRoster roster, MoveSet moves, float facing, Stance stance)
    {
        _moves = moves;
        _facing = facing;
        _height = (float)(roster.BaseHeight * fighter.Look.HeightScale);
        _width = (float)(roster.BaseWidth * fighter.Look.WidthScale);
        _pivotY = root.GetNode<Node3D>("Waistband").Position.Y;
        _skullBaseY = (float)BodySurface.Build(roster.Body, fighter.Look, roster.BaseHeight, roster.BaseWidth).SkullBaseY;

        _upper = new (Node3D, Transform3D)[UpperBodyParts.Length];
        for (var i = 0; i < UpperBodyParts.Length; i++)
        {
            var node = root.GetNode<Node3D>(UpperBodyParts[i]);
            _upper[i] = (node, node.Transform);
        }

        // One punchExtendH serves both punches, so the cross's glove travels further by exactly its extra reach (metres).
        var crossExtra = (float)(moves.Get(FighterState.Cross).ReachM - moves.Get(FighterState.Jab).ReachM);
        var crossLeft = StanceRules.PunchSide(FighterState.Cross, stance) == BodySide.Left;
        _leftExtraReach = crossLeft ? crossExtra : 0f;
        _rightExtraReach = crossLeft ? 0f : crossExtra;
        _left = new Arm(root, "L");
        _right = new Arm(root, "R");
    }

    /// <summary>Height of the waist pivot the upper body leans about (the built waistband's height).</summary>
    public float PivotY => _pivotY;

    /// <summary>The built (guard) geometry of one arm, for the contact plan.</summary>
    public ArmRest RestArm(BodySide side) => (side == BodySide.Left ? _left : _right).ToRest();

    /// <param name="pose">Guard, punch and slip amounts.</param>
    /// <param name="upperOffset">Translation the whole upper body rides with (hip drop and shift from footwork); zero when footwork is off.</param>
    /// <param name="smoothedLean">Smoothed upper-body lean from footwork (slip dip already net of the hips' share); null when footwork is off, then the raw blend is used as on main.</param>
    /// <param name="landing">A punch that lands (issue #21): the glove stops on the struck body and the upper body leans in; null poses the punch as before.</param>
    /// <param name="reaction">The struck boxer's hit reaction (head tips and turns, upper body leans back and slides back); null for none.</param>
    /// <param name="squash">The punching glove's impact squash; null for none.</param>
    /// <param name="missLiftM">A punch that will not land (issue #24): the glove also moves up (or down) by this many metres at full blend, toward the height it would have aimed at.</param>
    /// <param name="punch">The punch being thrown (hooks and the cross reach differently from the jab when they miss); Idle for none.</param>
    /// <param name="missDip">The dip-and-rise path of a missing uppercut in Startup (issue #27 step 3); null for any other punch or phase.</param>
    public void Apply(PoseBlend pose, Vector3 upperOffset = default, UpperBodyPose? smoothedLean = null, LandingPunch? landing = null, ReactionPose? reaction = null, GloveSquashState? squash = null, double missLiftM = 0.0, FighterState punch = FighterState.Idle, UppercutShape? missDip = null)
    {
        var lean = smoothedLean ?? UpperBodyLean.Raw(pose, _moves.Visual, 0.0);
        var react = reaction ?? default;
        var reacting = react.HeadPitchDeg != 0 || react.HeadYawDeg != 0 || react.TorsoPitchDeg != 0 || react.RockBackH != 0;
        if (pose == default && upperOffset == Vector3.Zero && lean == default && landing is null && !reacting && squash is null)
        {
            Restore();
            return;
        }

        var fwd = new Vector3(_facing, 0f, 0f);

        // Upper-body transform: dip, then lean about the facing axis, then turn about the vertical (spine) axis; a contact lean-in (attacker)
        // or a hit lean-back (struck) pitches the whole thing about the waist, and the rock back slides it.
        var yaw = Mathf.DegToRad((float)lean.YawDeg);
        var roll = Mathf.DegToRad((float)lean.RollDeg * _facing);
        var rotation = new Basis(Vector3.Right, roll) * new Basis(Vector3.Up, yaw);
        var leanIn = landing is { } l ? l.Plan.LeanDeg * Math.Max(pose.LeftExtend, pose.RightExtend) : 0.0;
        var pitchDeg = (-_facing * leanIn) + (-react.AwayX * react.TorsoPitchDeg);
        if (pitchDeg != 0)
        {
            rotation = new Basis(Vector3.Back, Mathf.DegToRad((float)pitchDeg)) * rotation;
        }

        var pivot = new Vector3(0f, _pivotY, 0f);
        var dip = new Vector3(0f, -(float)lean.DipH * _height, 0f);
        var slide = new Vector3((float)(react.AwayX * react.RockBackH) * _height, 0f, 0f);
        var upper = new Transform3D(Basis.Identity, upperOffset + slide) * new Transform3D(rotation, pivot + dip - (rotation * pivot));

        var headMove = react.HeadPitchDeg != 0 || react.HeadYawDeg != 0;
        var headTurn = Basis.Identity;
        if (headMove)
        {
            headTurn = new Basis(Vector3.Back, Mathf.DegToRad((float)(-react.AwayX * react.HeadPitchDeg))) * new Basis(Vector3.Up, Mathf.DegToRad((float)(-_facing * react.HeadYawDeg)));
        }

        var head = new Transform3D(headTurn, new Vector3(0f, _skullBaseY, 0f) - (headTurn * new Vector3(0f, _skullBaseY, 0f)));
        for (var i = 0; i < _upper.Length; i++)
        {
            var (node, home) = _upper[i];
            node.Transform = headMove && IsHeadPart[i] ? upper * head * home : upper * home;
        }

        var extraLeft = MoveSet.IsPunch(punch) ? (float)(_moves.Get(punch).ReachM - _moves.Get(FighterState.Jab).ReachM) : _leftExtraReach;
        var extraRight = MoveSet.IsPunch(punch) ? extraLeft : _rightExtraReach;
        var arcM = punch is FighterState.LeadHook or FighterState.RearHook ? (float)(pose.HookArc * _moves.Visual.HookArcW * _width) : 0f;
        var hook = punch is FighterState.LeadHook or FighterState.RearHook;
        var uppercut = punch is FighterState.LeadUppercut or FighterState.RearUppercut;
        PoseArm(_left, (float)pose.LeftExtend, extraLeft, (float)pose.Guard, fwd, upper, landing, upperOffset, (float)missLiftM, hook, arcM, uppercut, missDip);
        PoseArm(_right, (float)pose.RightExtend, extraRight, (float)pose.Guard, fwd, upper, landing, upperOffset, (float)missLiftM, hook, arcM, uppercut, missDip);
        if (squash is { } s)
        {
            Squash(s.Side == BodySide.Left ? _left : _right, (float)s.Scale);
        }
    }

    private void Restore()
    {
        foreach (var (node, home) in _upper)
        {
            node.Transform = home;
        }

        _left.Restore();
        _right.Restore();
    }

    private void PoseArm(Arm arm, float extend, float extraReach, float guard, Vector3 fwd, Transform3D upper, LandingPunch? landing, Vector3 upperOffset, float missLift, bool hook, float arcM, bool uppercut, UppercutShape? missDip)
    {
        if (landing is { } hit && extend > 0f)
        {
            PoseLanding(arm, extend, hit, upper, upperOffset);
            return;
        }

        var v = _moves.Visual;

        // Guard (numbers from Core): glove up, pulled back toward the face and inward; the elbow follows by shares.
        var (gloveOffset, elbowOffset) = GuardMove.Offsets(v, _height, _width, guard);
        var inwardSign = -Math.Sign(arm.Wrist.Z);
        Vector3 ToNode(GuardOffset o) => new(_facing * (float)o.Forward, (float)o.Up, inwardSign * (float)o.Inward);
        var guardMove = ToNode(gloveOffset);

        // Punch: glove straight toward the opponent; the shoulder drives forward a little; the arm straightens.
        var punch = fwd * (((float)v.PunchExtendH * _height) + extraReach) * extend;

        var shoulder = arm.Shoulder + (punch * ShoulderShare);
        var side = arm.Wrist.Z < 0f ? -1f : 1f;
        var lift = missLift * extend;
        if (uppercut && missDip is { InStartup: true } dip && extend > 0f && extend < 1f)
        {
            // A missing uppercut still sinks and rises (Design U): the glove centre follows the dip-and-rise height from its rest height to where the miss would have aimed.
            var restY = (float)PunchContact.RestGloveHeight(arm.ToRest());
            lift = (float)UppercutPath.GloveHeight(extend, restY, restY + missLift, dip.DipM, dip.DipShare, dip.FloorY) - restY;
        }

        var wrist = arm.Wrist + guardMove + punch + new Vector3(0f, lift, side * arcM * (extend > 0f ? 1f : 0f));
        var elbow = arm.Elbow + ToNode(elbowOffset);
        if (guard > 0f)
        {
            // Keep both limbs at their built length: of the elbows that fit, take the one nearest the data's hint.
            var (fixedElbow, fixedWrist) = TwoBoneArm.Solve(ToVec(shoulder), ToVec(wrist), arm.UpperLength, arm.ForeLength, ToVec(elbow));
            elbow = new Vector3((float)fixedElbow.X, (float)fixedElbow.Y, (float)fixedElbow.Z);
            wrist = new Vector3((float)fixedWrist.X, (float)fixedWrist.Y, (float)fixedWrist.Z);
        }

        var straight = shoulder + ((wrist - shoulder) * (arm.UpperLength / (arm.UpperLength + arm.ForeLength)));
        if (hook && extend > 0f)
        {
            // A hook that misses: the elbow comes up and out to the glove's own side (both limbs keep their built length).
            var hint = elbow.Lerp(straight + new Vector3(0f, (float)_moves.Visual.HookElbowLiftH * _height, side * arm.UpperLength), extend);
            var (e, w) = TwoBoneArm.Solve(ToVec(shoulder), ToVec(wrist), arm.UpperLength, arm.ForeLength, ToVec(hint));
            elbow = ToVector(e);
            wrist = ToVector(w);
        }
        else if (uppercut && extend > 0f)
        {
            // An uppercut that misses: the elbow stays below the glove and close to the body (both limbs keep their built length).
            var hint = elbow.Lerp(new Vector3(shoulder.X, wrist.Y - arm.ForeLength, shoulder.Z), extend);
            var (e, w) = TwoBoneArm.Solve(ToVec(shoulder), ToVec(wrist), arm.UpperLength, arm.ForeLength, ToVec(hint));
            elbow = ToVector(e);
            wrist = ToVector(w);
        }
        else
        {
            elbow = elbow.Lerp(straight, extend);
        }

        var foreDir = (wrist - elbow).Normalized();
        var glovePos = wrist + (foreDir * arm.GloveOffset);

        // The glove turns with the forearm's change of direction.
        var restDir = (arm.Wrist - arm.Elbow).Normalized();
        var swing = restDir.Cross(foreDir);
        var delta = swing.LengthSquared() < 1e-10f ? Basis.Identity : new Basis(swing.Normalized(), restDir.AngleTo(foreDir));

        arm.ShoulderNode.Transform = new Transform3D(upper.Basis * arm.ShoulderRest.Basis, upper * shoulder);
        arm.UpperNode.Transform = Limb(upper * shoulder, upper * elbow, arm.UpperLength);
        arm.ForeNode.Transform = Limb(upper * elbow, upper * wrist, arm.ForeLength);
        arm.GloveNode.Transform = new Transform3D(upper.Basis * delta * arm.GloveRest.Basis, upper * glovePos);
    }

    /// <summary>
    /// The punching arm of a landing punch (issue #21), solved in Core in root coordinates: both limbs keep their built length times (1 + stretch),
    /// the glove travels as far as the struck surface needs, the shoulder rides the upper body.
    /// </summary>
    private void PoseLanding(Arm arm, float extend, LandingPunch hit, Transform3D upper, Vector3 upperOffset)
    {
        var plan = hit.Plan;
        var solved = hit.Contact.Pose(arm.ToRest(), plan.TravelM, plan.Stretch, extend, p => ToVec(upper * ToVector(p)), ToVec(upperOffset), plan.AimDyM, hit.Clearance, hit.Hook);
        var shoulder = ToVector(solved.Shoulder);
        var elbow = ToVector(solved.Elbow);
        var wrist = ToVector(solved.Wrist);
        var foreDir = ToVector(solved.ForeDir);

        var restDir = (arm.Wrist - arm.Elbow).Normalized();
        var swing = restDir.Cross(foreDir);
        var delta = swing.LengthSquared() < 1e-10f ? Basis.Identity : new Basis(swing.Normalized(), restDir.AngleTo(foreDir));

        arm.ShoulderNode.Transform = new Transform3D(upper.Basis * arm.ShoulderRest.Basis, shoulder);
        arm.UpperNode.Transform = Limb(shoulder, elbow, arm.UpperLength);
        arm.ForeNode.Transform = Limb(elbow, wrist, arm.ForeLength);
        arm.GloveNode.Transform = new Transform3D(delta * arm.GloveRest.Basis, wrist + (foreDir * arm.GloveOffset));
    }

    /// <summary>Squashes the glove along its own axis; its front point stays where it was.</summary>
    private static void Squash(Arm arm, float scale)
    {
        var t = arm.GloveNode.Transform;
        t.Origin += t.Basis.Y.Normalized() * (arm.GloveHalf * (1f - scale));
        t.Basis *= Basis.FromScale(new Vector3(1f, scale, 1f));
        arm.GloveNode.Transform = t;
    }

    private static Vec3 ToVec(Vector3 v) => new(v.X, v.Y, v.Z);

    private static Vector3 ToVector(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>A cylinder limb from <paramref name="from"/> to <paramref name="to"/>, stretched along its own axis from its built length.</summary>
    internal static Transform3D Limb(Vector3 from, Vector3 to, float restLength)
    {
        var dir = to - from;
        var length = dir.Length();
        var basis = FighterBuilder.Orient(dir / length) * Basis.FromScale(new Vector3(1f, length / restLength, 1f));
        return new Transform3D(basis, (from + to) * 0.5f);
    }

    /// <summary>One arm's built (rest) geometry, read back from the primitive limbs.</summary>
    private sealed class Arm
    {
        public Arm(Node3D root, string side)
        {
            ShoulderNode = root.GetNode<MeshInstance3D>("Shoulder" + side);
            UpperNode = root.GetNode<MeshInstance3D>("UpperArm" + side);
            ForeNode = root.GetNode<MeshInstance3D>("Forearm" + side);
            GloveNode = root.GetNode<MeshInstance3D>("Glove" + side);
            ShoulderRest = ShoulderNode.Transform;
            UpperRest = UpperNode.Transform;
            ForeRest = ForeNode.Transform;
            GloveRest = GloveNode.Transform;

            UpperLength = ((CylinderMesh)UpperNode.Mesh).Height;
            ForeLength = ((CylinderMesh)ForeNode.Mesh).Height;
            var upperHalf = UpperRest.Basis.Y.Normalized() * (UpperLength * 0.5f);
            var foreHalf = ForeRest.Basis.Y.Normalized() * (ForeLength * 0.5f);
            Shoulder = UpperRest.Origin - upperHalf;
            Elbow = UpperRest.Origin + upperHalf;
            Wrist = ForeRest.Origin + foreHalf;
            GloveOffset = (GloveRest.Origin - Wrist).Length();
            var gloveMesh = (SphereMesh)GloveNode.Mesh;
            GloveRadius = gloveMesh.Radius;
            GloveHalf = gloveMesh.Radius * GloveRest.Basis.Y.Length();
        }

        public MeshInstance3D ShoulderNode { get; }

        public MeshInstance3D UpperNode { get; }

        public MeshInstance3D ForeNode { get; }

        public MeshInstance3D GloveNode { get; }

        public Transform3D ShoulderRest { get; }

        public Transform3D UpperRest { get; }

        public Transform3D ForeRest { get; }

        public Transform3D GloveRest { get; }

        public float UpperLength { get; }

        public float ForeLength { get; }

        public Vector3 Shoulder { get; }

        public Vector3 Elbow { get; }

        public Vector3 Wrist { get; }

        public float GloveOffset { get; }

        /// <summary>The glove's radius, and its half length along the forearm (radius times the built stretch).</summary>
        public float GloveRadius { get; }

        public float GloveHalf { get; }

        public ArmRest ToRest() => new(ToVec(Shoulder), ToVec(Elbow), ToVec(Wrist), UpperLength, ForeLength, GloveOffset, GloveHalf, GloveRadius);

        public void Restore()
        {
            ShoulderNode.Transform = ShoulderRest;
            UpperNode.Transform = UpperRest;
            ForeNode.Transform = ForeRest;
            GloveNode.Transform = GloveRest;
        }
    }
}
