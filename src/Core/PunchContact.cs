using System;

namespace Boxing.Core;

/// <summary>
/// One arm as built (the guard stance), in the boxer's local coordinates: shoulder, elbow and wrist points, the limb lengths, the distance from
/// the wrist to the glove centre, the glove's half length along the forearm and its radius.
/// </summary>
public readonly record struct ArmRest(Vec3 Shoulder, Vec3 Elbow, Vec3 Wrist, double UpperLength, double ForeLength, double GloveOffset, double GloveHalfLength, double GloveRadius);

/// <summary>The upper body at full punch blend before the contact lean: the cross turn (degrees about the spine) and the footwork offset.</summary>
public readonly record struct UpperState(double YawDeg, Vec3 Offset);

/// <summary>Where a landing punch ends: the struck part (always the player's target part), the glove travel (m), the forward lean (degrees), the limb stretch (fraction) and the vertical glove move toward the aim height (m, issue #24), each at full blend. Capped: the glove cannot touch (it ends short of the surface by more than the touch tolerance, never inside it).</summary>
public readonly record struct PunchPlan(StruckPart Part, double TravelM, double LeanDeg, double Stretch, bool Capped, double AimDyM = 0)
{
    /// <summary>The amounts at a pose blend: each is its full value times the blend (no timing of its own).</summary>
    public PunchPlan At(double blend) => this with { TravelM = TravelM * blend, LeanDeg = LeanDeg * blend, Stretch = Stretch * blend, AimDyM = AimDyM * blend };
}

/// <summary>The solved arm in the attacker's root coordinates: shoulder, elbow, wrist, the unit forearm direction and how far the surface clearance drew the glove back (m).</summary>
public readonly record struct PunchPose(Vec3 Shoulder, Vec3 Elbow, Vec3 Wrist, Vec3 ForeDir, double DrawBackM = 0);

/// <summary>The struck boxer as it stands this tick, for the surface clearance of a pose (head-body-punches.md Design 3b): the root gap and its posed upper body.</summary>
public readonly record struct Clearance(double Gap, StruckPose Struck);

/// <summary>
/// Pure geometry of a landing punch (issue #21). The glove stops on the struck boxer's body: the reach is made up in order by (1) the shoulder
/// drive and cross turn, (2) the elbow straightening, (3) a forward lean about the waist (at most <c>contact.leanInMaxDeg</c>), (4) a uniform
/// stretch of both limbs (at most <c>contact.maxArmStretch</c>). The limbs keep their built lengths times (1 + stretch). All amounts scale with
/// the existing pose blend. Works in the attacker's local coordinates; forward is +X times <c>facing</c>.
/// </summary>
public sealed class PunchContact
{
    private const double ShoulderShare = 0.25;
    private const double Epsilon = 1e-9;

    private const int SlideSteps = 12;

    private readonly ContactTuning _t;
    private readonly AimTuning _aim;
    private readonly BodySurface _struck;
    private readonly double _facing;
    private readonly double _pivotY;

    /// <param name="aim">Where on the chosen part the glove aims (issue #24).</param>
    /// <param name="struck">The struck boxer's surface profile.</param>
    /// <param name="facing">+1 if the attacker faces +X, -1 if -X.</param>
    /// <param name="pivotY">Height of the waist pivot the attacker leans about.</param>
    public PunchContact(ContactTuning tuning, AimTuning aim, BodySurface struck, double facing, double pivotY)
    {
        _t = tuning;
        _aim = aim;
        _struck = struck;
        _facing = facing;
        _pivotY = pivotY;
    }

    /// <summary>
    /// The attacker's arm at a blend, in root coordinates. Travel and stretch scale with <paramref name="blend"/>. The shoulder (and the rest elbow
    /// that steers the bend) ride the upper body through <paramref name="carry"/> (turn, lean about the waist, offset); the glove travels straight
    /// at the target along its own lane (<paramref name="wristOffset"/> only, plus the vertical move <paramref name="aimDyM"/> x blend toward the aim
    /// height), so the turn and the lean carry the shoulder in without swinging or tipping the glove. The elbow is the one nearest the straightening hint.
    /// </summary>
    public PunchPose Pose(ArmRest arm, double travelM, double stretch, double blend, Func<Vec3, Vec3> carry, Vec3 wristOffset, double aimDyM = 0, Clearance? clearance = null)
    {
        var pose = BuildPose(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, 0);
        if (clearance is not { } c || blend <= 0)
        {
            return pose;
        }

        // Surface clearance (head-body-punches.md Design 3b): the glove front may not be further forward than the surface at the glove's current
        // height (less the plan's short-of-surface margin). If it is, the wrist is drawn back by the excess (at most aim.maxDrawBackM) and the arm re-solved.
        var back = 0.0;
        for (var pass = 0; pass < 8; pass++)
        {
            var depth = _struck.DeepestDepth(GloveCentre(arm, pose).Y, c.Struck);
            if (double.IsNaN(depth))
            {
                break;
            }

            var excess = (_facing * GloveFront(arm, pose).X) - (c.Gap - depth - (_t.TouchToleranceM * 0.8));
            if (excess <= Epsilon || back >= _aim.MaxDrawBackM)
            {
                break;
            }

            back = Math.Min(back + excess, _aim.MaxDrawBackM);
            pose = BuildPose(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, back);
        }

        return pose with { DrawBackM = back };
    }

    private PunchPose BuildPose(ArmRest arm, double travelM, double stretch, double blend, Func<Vec3, Vec3> carry, Vec3 wristOffset, double aimDyM, double drawBackM)
    {
        var fwd = new Vec3(_facing, 0, 0);
        var grow = 1 + (stretch * blend);
        var shoulder = carry(arm.Shoulder + (fwd * (ShoulderShare * travelM * blend)));
        var wrist = arm.Wrist + (fwd * ((travelM * blend) - drawBackM)) + wristOffset + new Vec3(0, aimDyM * blend, 0);
        var straight = shoulder + ((wrist - shoulder) * (arm.UpperLength / (arm.UpperLength + arm.ForeLength)));
        var restElbow = carry(arm.Elbow);
        var (elbow, solved) = TwoBoneArm.Solve(shoulder, wrist, arm.UpperLength * grow, arm.ForeLength * grow, restElbow + ((straight - restElbow) * blend));
        var dir = solved - elbow;
        return new PunchPose(shoulder, elbow, solved, dir * (1.0 / dir.Length));
    }

    /// <summary>The arm for an upper body turned <paramref name="yawDeg"/>, leaned <paramref name="leanDeg"/> x blend and moved by <paramref name="offset"/>.</summary>
    public PunchPose Pose(ArmRest arm, double travelM, double stretch, double blend, double leanDeg, double yawDeg, Vec3 offset, double aimDyM = 0, Clearance? clearance = null) =>
        Pose(arm, travelM, stretch, blend, p => ToRoot(p, leanDeg * blend, yawDeg, offset), offset, aimDyM, clearance);

    /// <summary>The upper-body transform: turn about the spine, lean forward about the waist, then the offset (same order as the animator).</summary>
    public Vec3 ToRoot(Vec3 p, double leanDeg, double yawDeg, Vec3 offset)
    {
        var (sy, cy) = Math.SinCos(yawDeg * Math.PI / 180);
        var turned = new Vec3((p.X * cy) + (p.Z * sy), p.Y, (-p.X * sy) + (p.Z * cy));
        var (sp, cp) = Math.SinCos(-_facing * leanDeg * Math.PI / 180);
        var dy = turned.Y - _pivotY;
        return new Vec3((turned.X * cp) - (dy * sp), _pivotY + (turned.X * sp) + (dy * cp), turned.Z) + offset;
    }

    /// <summary>The glove's front point (centre plus half its length along the forearm) in the attacker's root coordinates.</summary>
    public static Vec3 GloveFront(ArmRest arm, PunchPose pose) => pose.Wrist + (pose.ForeDir * (arm.GloveOffset + arm.GloveHalfLength));

    /// <summary>The glove's centre in the attacker's root coordinates.</summary>
    public static Vec3 GloveCentre(ArmRest arm, PunchPose pose) => pose.Wrist + (pose.ForeDir * arm.GloveOffset);

    /// <summary>The height the glove centre aims at on the target part as posed now: its span's bottom plus the aim share of the span (issue #24).</summary>
    public double AimHeight(PunchTarget target, StruckPose struck)
    {
        var (low, high) = _struck.Span(target.Part(), struck);
        return low + (_aim.Share(target) * (high - low));
    }

    /// <summary>The glove centre's height in the built guard stance.</summary>
    public static double RestGloveHeight(ArmRest arm)
    {
        var dir = arm.Wrist - arm.Elbow;
        return (arm.Wrist + (dir * (arm.GloveOffset / dir.Length))).Y;
    }

    /// <summary>
    /// The vertical glove move (m, at full blend) of a punch that will not land: from the guard glove height toward the height the punch would aim
    /// at, at most <c>aim.missMaxOffsetH</c> x the attacker's height <paramref name="attackerHeight"/> either way (so a body punch visibly goes low and a head punch high).
    /// </summary>
    public double MissLiftM(ArmRest arm, StruckPose struck, PunchTarget target, double attackerHeight)
    {
        var cap = _aim.MissMaxOffsetH * attackerHeight;
        return Math.Clamp(AimHeight(target, struck) - RestGloveHeight(arm), -cap, cap);
    }

    /// <summary>
    /// The head reach of docs/specs/head-body-punches.md Design 3a: scanning the root gap from <paramref name="minSeparationM"/> upward in 0.01 m steps
    /// to <paramref name="reachM"/>, the last gap before the first gap where the Head plan is capped (cannot touch); <paramref name="reachM"/> if none
    /// is capped; below <paramref name="minSeparationM"/> if even the closest gap is capped. A head punch lands only up to this gap.
    /// </summary>
    public double HeadReachLimit(ArmRest arm, StruckPose struck, UpperState upper, double minSeparationM, double reachM)
    {
        var last = minSeparationM - 0.01;
        for (var cm = (int)Math.Round(minSeparationM * 100); cm <= (int)Math.Round(reachM * 100); cm++)
        {
            var gap = cm / 100.0;
            if (Plan(arm, gap, struck, upper, PunchTarget.Head).Capped)
            {
                return last;
            }

            last = gap;
        }

        return reachM;
    }

    /// <summary>
    /// Plans a landing punch at root gap <paramref name="gap"/> against the struck boxer as posed now (issue #24). The struck part is the target
    /// part and the glove centre aims at <c>aim</c> share of its height span; the glove is lifted or lowered to that height as it travels. If the
    /// plan cannot touch there, the aim slides, staying inside the part's span, toward the attacker's resting glove height (for the body never
    /// below the preferred aim height) to the first height where it touches; else the one that ends nearest the surface is kept (capped). The glove is aimed
    /// 0.8 of the touch tolerance short of the surface so that its curved approach (it can lead the final line by a centimetre at part blend) stays inside the penetration tolerance.
    /// </summary>
    public PunchPlan Plan(ArmRest arm, double gap, StruckPose struck, UpperState upper, PunchTarget target)
    {
        var part = target.Part();
        var (low, high) = _struck.Span(part, struck);
        var preferred = low + (_aim.Share(target) * (high - low));
        var best = PlanAt(arm, gap, struck, upper, part, preferred);
        if (best is { Plan.Capped: false, Blocked: false })
        {
            return best.Plan;
        }

        var end = Math.Clamp(GloveCentre(arm, Pose(arm, 0, 0, 1, 0, upper.YawDeg, upper.Offset)).Y, low + 1e-4, high - 1e-4);
        if (target == PunchTarget.Body)
        {
            end = Math.Max(end, preferred);
        }

        for (var i = 1; i <= SlideSteps; i++)
        {
            var next = PlanAt(arm, gap, struck, upper, part, preferred + ((end - preferred) * i / SlideSteps));
            if (next is { Plan.Capped: false, Blocked: false })
            {
                return next.Plan;
            }

            if (next.Blocked == best.Blocked ? next.ShortBy < best.ShortBy : best.Blocked)
            {
                best = next;
            }
        }

        return best.Plan;
    }

    // A plan that puts the glove centre at the given height on the part: the vertical offset is settled with the plan, since the arm solve tilts the glove.
    // Blocked: another part of the struck boxer (the neck behind a tipped-back head) sticks out further than the target part at the glove's height, so the
    // glove would meet it first; the glove then stops on that part (never inside any part) and the height is only a last resort.
    private (PunchPlan Plan, double ShortBy, bool Blocked) PlanAt(ArmRest arm, double gap, StruckPose struck, UpperState upper, StruckPart part, double height)
    {
        var margin = _t.TouchToleranceM * 0.8;
        var aimDy = height - GloveCentre(arm, Pose(arm, 0, 0, 1, 0, upper.YawDeg, upper.Offset)).Y;
        var plan = default(PunchPlan);
        PunchPose solved = default;
        var depthAt = height;

        // The depth is read at the height the glove really ends at; the height and the depth are settled together (the tier switches of the
        // solve can leave the glove a little off the aim height, so a few extra passes follow the first ones).
        for (var pass = 0; pass < 40; pass++)
        {
            var deepest = _struck.DeepestDepth(depthAt, struck);
            deepest = double.IsNaN(deepest) ? _struck.Depth(part, height, struck) : deepest;
            plan = Solve(arm, gap - deepest - margin, part, upper, aimDy) with { AimDyM = aimDy };
            solved = Pose(arm, plan.TravelM, plan.Stretch, 1, plan.LeanDeg, upper.YawDeg, upper.Offset, aimDy);
            var centre = GloveCentre(arm, solved).Y;
            var error = height - centre;
            if (Math.Abs(error) < 1e-8 || (pass >= 24 && Math.Abs(centre - depthAt) < 1e-7))
            {
                depthAt = centre;
                break;
            }

            depthAt = centre;
            if (pass < 24)
            {
                aimDy += error;
            }
        }

        var targetDepth = _struck.Depth(part, depthAt, struck);
        var deepestNow = _struck.DeepestDepth(depthAt, struck);
        deepestNow = double.IsNaN(deepestNow) ? targetDepth : deepestNow;
        var shortBy = (gap - deepestNow) - (_facing * GloveFront(arm, solved).X);

        // Capped also covers a glove that ends short of the surface by more than the touch tolerance for any other reason, and one that would meet another part first.
        var blocked = double.IsNaN(targetDepth) || deepestNow > targetDepth + 1e-9;
        return (plan with { Capped = plan.Capped || shortBy > _t.TouchToleranceM || blocked }, shortBy, blocked);
    }

    // Largest travel for which the shoulder-to-wrist distance stays within the (stretched) arm. Both ends move linearly with the travel.
    private double MaxTravel(ArmRest arm, double stretch, double lean, UpperState up, double aimDy)
    {
        var fwd = new Vec3(_facing, 0, 0);
        var shoulder0 = ToRoot(arm.Shoulder, lean, up.YawDeg, up.Offset);
        var wrist0 = arm.Wrist + up.Offset + new Vec3(0, aimDy, 0);
        var shoulderStep = ToRoot(arm.Shoulder + (fwd * ShoulderShare), lean, up.YawDeg, up.Offset) - shoulder0;
        var wristStep = fwd;
        var v = wrist0 - shoulder0;
        var k = wristStep - shoulderStep;
        var reach = ((arm.UpperLength + arm.ForeLength) * (1 + stretch)) - 2e-6;
        var kk = k.Dot(k);
        var vk = v.Dot(k);
        var discriminant = Math.Max(0, (vk * vk) - (kk * (v.Dot(v) - (reach * reach))));
        return Math.Max(0, (-vk + Math.Sqrt(discriminant)) / kk);
    }

    private PunchPlan Solve(ArmRest arm, double target, StruckPart part, UpperState up, double aimDy)
    {
        double Front(double travel, double lean, double stretch) =>
            _facing * GloveFront(arm, Pose(arm, travel, stretch, 1, lean, up.YawDeg, up.Offset, aimDy)).X;
        double Reach(double lean, double stretch) => Front(MaxTravel(arm, stretch, lean, up, aimDy), lean, stretch);

        var maxLean = _t.LeanInMaxDeg;
        var maxStretch = _t.MaxArmStretch;
        double lean = 0, stretch = 0;
        var capped = false;
        if (Reach(0, 0) < target - Epsilon)
        {
            if (Reach(maxLean, 0) >= target - Epsilon)
            {
                lean = Smallest(l => Reach(l, 0), maxLean, target);
            }
            else
            {
                lean = maxLean;
                if (Reach(maxLean, maxStretch) >= target - Epsilon)
                {
                    stretch = Smallest(x => Reach(maxLean, x), maxStretch, target);
                }
                else
                {
                    stretch = maxStretch;
                    capped = true;
                }
            }
        }

        var most = MaxTravel(arm, stretch, lean, up, aimDy);
        var travel = capped ? most : Smallest(d => Front(d, lean, stretch), most, target);
        return new PunchPlan(part, travel, lean, stretch, capped);
    }

    // The smallest x in [0, max] with f(x) >= target for an increasing f (max itself when none is).
    private static double Smallest(Func<double, double> f, double max, double target)
    {
        if (f(0) >= target)
        {
            return 0;
        }

        double lo = 0, hi = max;
        for (var i = 0; i < 60; i++)
        {
            var mid = (lo + hi) * 0.5;
            if (f(mid) >= target)
            {
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }

        return hi;
    }
}
