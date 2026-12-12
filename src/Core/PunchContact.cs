using System;

namespace Boxing.Core;

/// <summary>
/// One arm as built (the guard stance), in the boxer's local coordinates: shoulder, elbow and wrist points, the limb lengths, the distance from
/// the wrist to the glove centre, the glove's half length along the forearm and its radius.
/// </summary>
public readonly record struct ArmRest(Vec3 Shoulder, Vec3 Elbow, Vec3 Wrist, double UpperLength, double ForeLength, double GloveOffset, double GloveHalfLength, double GloveRadius);

/// <summary>The upper body at full punch blend before the contact lean: the cross turn (degrees about the spine) and the footwork offset.</summary>
public readonly record struct UpperState(double YawDeg, Vec3 Offset);

/// <summary>Where a landing punch ends: the struck part (always the player's target part), the glove travel (m), the forward lean (degrees), the limb stretch (fraction) and the vertical glove move toward the aim height (m, issue #24) and the glove centre height it ends at (m, the height the uppercut path rises to), each at full blend. Capped: the glove cannot touch (it ends short of the surface by more than the touch tolerance, never inside it).</summary>
public readonly record struct PunchPlan(StruckPart Part, double TravelM, double LeanDeg, double Stretch, bool Capped, double AimDyM = 0, double GloveHeightM = 0)
{
    /// <summary>The amounts at a pose blend: each is its full value times the blend (no timing of its own).</summary>
    public PunchPlan At(double blend) => this with { TravelM = TravelM * blend, LeanDeg = LeanDeg * blend, Stretch = Stretch * blend, AimDyM = AimDyM * blend };
}

/// <summary>The solved arm in the attacker's root coordinates: shoulder, elbow, wrist, the unit forearm direction, how far the surface clearance drew the glove back (m) and the point the arm solver was nudged the elbow toward (the hint).</summary>
public readonly record struct PunchPose(Vec3 Shoulder, Vec3 Elbow, Vec3 Wrist, Vec3 ForeDir, double DrawBackM = 0, Vec3 Hint = default);

/// <summary>The struck boxer as it stands this tick, for the surface clearance of a pose (head-body-punches.md Design 3b): the root gap and its posed upper body.</summary>
public readonly record struct Clearance(double Gap, StruckPose Struck);

/// <summary>
/// The vertical path of an uppercut (Design U). <paramref name="DipShare"/> = visual.uppercutDipShare, <paramref name="DipM"/> = uppercutDipH x H,
/// <paramref name="FloorY"/> = the lowest legal glove centre (struck torso bottom + the glove radius), <paramref name="PlanGloveY"/> = the plan's glove height
/// (the height it rises to). <paramref name="InStartup"/>: the path only shapes Startup; in Active and Recovery the glove follows the plan and the straight return.
/// </summary>
public readonly record struct UppercutShape(double DipShare, double DipM, double FloorY, double PlanGloveY, bool InStartup);

/// <summary>The glove-centre height of an uppercut's Startup (pure arithmetic of Design U).</summary>
public static class UppercutPath
{
    /// <summary>Smoothstep 3x^2 - 2x^3 on 0..1.</summary>
    public static double Smooth(double x)
    {
        var c = Math.Clamp(x, 0, 1);
        return c * c * (3 - (2 * c));
    }

    /// <summary>The lowest height: min(rest, plan) - dip, never below the legal floor (and never above min(rest, plan), so the path never rises before it sinks).</summary>
    public static double DipHeight(double restY, double planY, double dipM, double floorY)
    {
        var top = Math.Min(restY, planY);
        return Math.Min(Math.Max(top - dipM, floorY), top);
    }

    /// <summary>The glove centre height at startup blend <paramref name="b"/>: sinks (smoothstep) to the dip height at <paramref name="dipShare"/>, then rises to <paramref name="planY"/> exactly at b = 1.</summary>
    public static double GloveHeight(double b, double restY, double planY, double dipM, double dipShare, double floorY)
    {
        var dip = DipHeight(restY, planY, dipM, floorY);
        return b <= dipShare ? restY + ((dip - restY) * Smooth(b / dipShare)) : dip + ((planY - dip) * Smooth((b - dipShare) / (1 - dipShare)));
    }
}

/// <summary>
/// The shape of a hook (issue #27 step 2, Design H) or an uppercut (step 3, Design U) at one tick. <paramref name="MinElbowDeg"/> is `visual.bentArmMinElbowDeg`: the arm never opens past 180 minus it
/// (the angle between the upper-arm and forearm directions is at least it), so the plan makes up missing reach by the lean and the stretch instead. `ElbowLiftM` and
/// `ElbowOutM` steer the elbow hint up and out to the glove's own side (never above the glove centre). `ArcM` is this tick's outward glove offset (hookArcW x W x 4b(1-b) in
/// Startup, 0 otherwise); outward is the side the glove's own lane lies on.
/// </summary>
public readonly record struct HookStyle(double MinElbowDeg, double ElbowLiftM, double ElbowOutM, double ArcM, UppercutShape? Up = null)
{
    /// <summary>The uppercut shape (issue #27 step 3, Design U): the same bent-arm cap, no arc, the elbow hint below the glove, the chin aim and the dip-and-rise path. <paramref name="floorY"/> is <see cref="PunchContact.LegalFloorY"/>.</summary>
    public static HookStyle ForUppercut(VisualTuning v, double heightM, double upperArmM, double floorY, bool startup) =>
        new(v.BentArmMinElbowDeg, 0, upperArmM, 0, new UppercutShape(v.UppercutDipShare, v.UppercutDipH * heightM, floorY, 0, startup));

    /// <summary>This style with the plan's glove height (the height the uppercut rises to); unchanged for a hook.</summary>
    public HookStyle WithPlan(PunchPlan plan) => Up is { } u ? this with { Up = u with { PlanGloveY = plan.GloveHeightM } } : this;

    /// <summary>The cap on the shoulder-to-wrist distance of an arm with the given limb lengths: the elbow bent by at least <see cref="MinElbowDeg"/>.</summary>
    public double MaxReach(double upperLength, double foreLength) =>
        Math.Sqrt(Math.Max(0, (upperLength * upperLength) + (foreLength * foreLength) + (2 * upperLength * foreLength * Math.Cos(MinElbowDeg * Math.PI / 180))));

    /// <summary>The hook shape of one tick for a boxer of height <paramref name="heightM"/> and width <paramref name="widthM"/>; <paramref name="arcShare"/> is <see cref="PoseBlend.HookArc"/>, <paramref name="upperArmM"/> the built upper-arm length (how far out the elbow hint is placed).</summary>
    public static HookStyle For(VisualTuning v, double heightM, double widthM, double arcShare, double upperArmM) =>
        new(v.BentArmMinElbowDeg, v.HookElbowLiftH * heightM, upperArmM, v.HookArcW * widthM * arcShare);
}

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
    public PunchPose Pose(ArmRest arm, double travelM, double stretch, double blend, Func<Vec3, Vec3> carry, Vec3 wristOffset, double aimDyM = 0, Clearance? clearance = null, HookStyle? hook = null)
    {
        if (hook is not { Up: { InStartup: true, PlanGloveY: > 0 } up } || blend <= 0 || blend >= 1)
        {
            return PoseOnce(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, clearance, hook, 0);
        }

        // Design U path: the wrist height is settled so that the glove centre follows the dip-and-rise height of this blend exactly (the arm solve tilts the glove).
        var want = UppercutPath.GloveHeight(blend, RestGloveHeight(arm) + wristOffset.Y, up.PlanGloveY, up.DipM, up.DipShare, up.FloorY);
        var lift = 0.0;
        var pose = PoseOnce(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, clearance, hook, lift);
        var slope = 1.0;
        for (var pass = 0; pass < 40; pass++)
        {
            var error = want - GloveCentre(arm, pose).Y;
            if (Math.Abs(error) < 1e-10)
            {
                break;
            }

            var next = lift + (error / slope);
            var nextPose = PoseOnce(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, clearance, hook, next);

            // Secant step: the arm solve (the bent-arm cap, the clearance) makes the glove height follow the wrist height at a slope below 1.
            var moved = GloveCentre(arm, nextPose).Y - GloveCentre(arm, pose).Y;
            if (Math.Abs(next - lift) > 1e-14)
            {
                slope = Math.Clamp(moved / (next - lift), 0.05, 2.0);
            }

            lift = next;
            pose = nextPose;
        }

        return pose;
    }

    private PunchPose PoseOnce(ArmRest arm, double travelM, double stretch, double blend, Func<Vec3, Vec3> carry, Vec3 wristOffset, double aimDyM, Clearance? clearance, HookStyle? hook, double lift)
    {
        var pose = BuildPose(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, 0, hook, lift);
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
            pose = BuildPose(arm, travelM, stretch, blend, carry, wristOffset, aimDyM, back, hook, lift);
        }

        return pose with { DrawBackM = back };
    }

    private PunchPose BuildPose(ArmRest arm, double travelM, double stretch, double blend, Func<Vec3, Vec3> carry, Vec3 wristOffset, double aimDyM, double drawBackM, HookStyle? hook, double lift)
    {
        var fwd = new Vec3(_facing, 0, 0);
        var grow = 1 + (stretch * blend);
        var shoulder = carry(arm.Shoulder + (fwd * (ShoulderShare * travelM * blend)));
        var wrist = arm.Wrist + (fwd * ((travelM * blend) - drawBackM)) + wristOffset + new Vec3(0, (aimDyM * blend) + lift, 0);
        var side = arm.Wrist.Z < 0 ? -1.0 : 1.0;
        if (hook is { } h)
        {
            // The hook's outward arc (Startup only, 0 elsewhere), then the bent-arm cap: the shoulder-to-wrist distance never exceeds the bent reach.
            wrist += new Vec3(0, 0, side * h.ArcM);
            var d = (wrist - shoulder).Length;
            var cap = h.MaxReach(arm.UpperLength * grow, arm.ForeLength * grow);
            if (d > cap)
            {
                wrist = shoulder + ((wrist - shoulder) * (cap / d));
            }
        }

        var straight = shoulder + ((wrist - shoulder) * (arm.UpperLength / (arm.UpperLength + arm.ForeLength)));
        var restElbow = carry(arm.Elbow);
        var hint = restElbow + ((straight - restElbow) * blend);
        if (hook is { Up: not null })
        {
            // Uppercut: the elbow hint is below the glove and close to the body (under the shoulder), so the forearm stands up toward the target.
            hint = restElbow + ((new Vec3(shoulder.X, wrist.Y - (arm.ForeLength * grow), shoulder.Z) - restElbow) * blend);
        }
        else if (hook is { } style)
        {
            // The elbow comes up and out to the glove's own side; its hint never goes above the glove (a smooth stand-in for the glove centre, so the plan stays continuous).
            hint += new Vec3(0, style.ElbowLiftM, side * style.ElbowOutM) * blend;
            hint = new Vec3(hint.X, Math.Min(hint.Y, wrist.Y), hint.Z);
        }

        var (elbow, solved) = TwoBoneArm.Solve(shoulder, wrist, arm.UpperLength * grow, arm.ForeLength * grow, hint);
        var dir = solved - elbow;
        return new PunchPose(shoulder, elbow, solved, dir * (1.0 / dir.Length), 0, hint);
    }


    /// <summary>The arm for an upper body turned <paramref name="yawDeg"/>, leaned <paramref name="leanDeg"/> x blend and moved by <paramref name="offset"/>.</summary>
    public PunchPose Pose(ArmRest arm, double travelM, double stretch, double blend, double leanDeg, double yawDeg, Vec3 offset, double aimDyM = 0, Clearance? clearance = null, HookStyle? hook = null) =>
        Pose(arm, travelM, stretch, blend, p => ToRoot(p, leanDeg * blend, yawDeg, offset), offset, aimDyM, clearance, hook);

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
    public double AimHeight(PunchTarget target, StruckPose struck, bool uppercut = false)
    {
        var (low, high) = _struck.Span(target.Part(), struck);
        return low + (_aim.Share(target, uppercut) * (high - low));
    }

    /// <summary>The lowest legal glove-centre height against the struck boxer as posed now: the torso bottom plus the glove radius, so the glove's lowest point stays at or above the torso bottom (head-body-punches AC6).</summary>
    public double LegalFloorY(ArmRest arm, StruckPose struck) => _struck.Span(StruckPart.Torso, struck).Low + arm.GloveRadius;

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
    public double MissLiftM(ArmRest arm, StruckPose struck, PunchTarget target, double attackerHeight, bool uppercut = false)
    {
        var cap = _aim.MissMaxOffsetH * attackerHeight;
        return Math.Clamp(AimHeight(target, struck, uppercut) - RestGloveHeight(arm), -cap, cap);
    }

    /// <summary>
    /// The head reach of docs/specs/head-body-punches.md Design 3a: scanning the root gap from <paramref name="minSeparationM"/> upward in 0.01 m steps
    /// to <paramref name="reachM"/>, the last gap before the first gap where the Head plan is capped (cannot touch; planned with the bent-arm cap when <paramref name="hook"/> is given); <paramref name="reachM"/> if none
    /// is capped; below <paramref name="minSeparationM"/> if even the closest gap is capped. A head punch lands only up to this gap. <paramref name="near"/> is an optional guess (the
    /// last answer): it only makes a right guess cheap and never changes the result.
    /// </summary>
    public double HeadReachLimit(ArmRest arm, StruckPose struck, UpperState upper, double minSeparationM, double reachM, HookStyle? hook = null, double? near = null)
    {
        // The plan is capped from some gap upward (a larger gap only asks the glove for more travel), so the first capped gap is found by bisection
        // (issue #35 stutter fix: the old 0.01 m scan planned up to ~100 gaps per call and the CPU asked every tick). Tests pin it to the plain scan.
        var low = (int)Math.Round(minSeparationM * 100);
        var high = (int)Math.Round(reachM * 100);
        if (low > high)
        {
            return reachM;
        }

        bool Capped(int cm) => Plan(arm, cm / 100.0, struck, upper, PunchTarget.Head, hook).Capped;
        // A caller that asks every tick passes last tick's answer: the limit hardly moves, so two plans confirm it (the last uncapped gap and the next one capped).
        if (near is { } hint)
        {
            var nearCm = (int)Math.Round(hint * 100);
            if (nearCm >= low && nearCm <= high && !Capped(nearCm) && (nearCm == high || Capped(nearCm + 1)))
            {
                return nearCm == high ? reachM : nearCm / 100.0;
            }
        }

        if (Capped(low))
        {
            return minSeparationM - 0.01;
        }

        if (!Capped(high))
        {
            return reachM;
        }

        while (high - low > 1)
        {
            var mid = (low + high) / 2;
            if (Capped(mid))
            {
                high = mid;
            }
            else
            {
                low = mid;
            }
        }

        return low / 100.0;
    }

    /// <summary>
    /// Plans a landing punch at root gap <paramref name="gap"/> against the struck boxer as posed now (issue #24). The struck part is the target
    /// part and the glove centre aims at <c>aim</c> share of its height span; the glove is lifted or lowered to that height as it travels. If the
    /// plan cannot touch there, the aim slides, staying inside the part's span, toward the attacker's resting glove height (for the body never
    /// below the preferred aim height) to the first height where it touches; else the one that ends nearest the surface is kept (capped). The glove is aimed
    /// 0.8 of the touch tolerance short of the surface so that its curved approach (it can lead the final line by a centimetre at part blend) stays inside the penetration tolerance.
    /// </summary>
    public PunchPlan Plan(ArmRest arm, double gap, StruckPose struck, UpperState upper, PunchTarget target, HookStyle? hook = null)
    {
        hook = hook is { } shape ? shape with { ArcM = 0, Up = shape.Up is { } u ? u with { InStartup = false } : null } : null;
        var part = target.Part();
        var (low, high) = _struck.Span(part, struck);
        var preferred = low + (_aim.Share(target, hook?.Up is not null) * (high - low));
        var best = PlanAt(arm, gap, struck, upper, part, preferred, hook);
        if (best is { Plan.Capped: false, Blocked: false })
        {
            return best.Plan;
        }

        var end = Math.Clamp(GloveCentre(arm, Pose(arm, 0, 0, 1, 0, upper.YawDeg, upper.Offset)).Y, low + 1e-4, high - 1e-4);
        if (target == PunchTarget.Body)
        {
            end = Math.Max(end, preferred);
        }
        else if (hook?.Up is not null)
        {
            // A head uppercut aims at the chin, where the neck can stick out further than the head: the aim slides up toward the straights' head aim, never down into the neck.
            end = Math.Max(preferred, low + (_aim.HeadHeightShare * (high - low)));
        }

        for (var i = 1; i <= SlideSteps; i++)
        {
            var next = PlanAt(arm, gap, struck, upper, part, preferred + ((end - preferred) * i / SlideSteps), hook);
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
    private (PunchPlan Plan, double ShortBy, bool Blocked) PlanAt(ArmRest arm, double gap, StruckPose struck, UpperState upper, StruckPart part, double height, HookStyle? hook)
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
            plan = Solve(arm, gap - deepest - margin, part, upper, aimDy, hook) with { AimDyM = aimDy };
            solved = Pose(arm, plan.TravelM, plan.Stretch, 1, plan.LeanDeg, upper.YawDeg, upper.Offset, aimDy, null, hook);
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
        return (plan with { Capped = plan.Capped || shortBy > _t.TouchToleranceM || blocked, GloveHeightM = GloveCentre(arm, solved).Y }, shortBy, blocked);
    }

    // Largest travel for which the shoulder-to-wrist distance stays within the (stretched) arm. Both ends move linearly with the travel.
    private double MaxTravel(ArmRest arm, double stretch, double lean, UpperState up, double aimDy, HookStyle? hook)
    {
        var fwd = new Vec3(_facing, 0, 0);
        var shoulder0 = ToRoot(arm.Shoulder, lean, up.YawDeg, up.Offset);
        var wrist0 = arm.Wrist + up.Offset + new Vec3(0, aimDy, 0);
        var shoulderStep = ToRoot(arm.Shoulder + (fwd * ShoulderShare), lean, up.YawDeg, up.Offset) - shoulder0;
        var wristStep = fwd;
        var v = wrist0 - shoulder0;
        var k = wristStep - shoulderStep;
        var reach = (Math.Min(arm.UpperLength + arm.ForeLength, hook?.MaxReach(arm.UpperLength, arm.ForeLength) ?? double.MaxValue) * (1 + stretch)) - 2e-6;
        var kk = k.Dot(k);
        var vk = v.Dot(k);
        var discriminant = Math.Max(0, (vk * vk) - (kk * (v.Dot(v) - (reach * reach))));
        return Math.Max(0, (-vk + Math.Sqrt(discriminant)) / kk);
    }

    private PunchPlan Solve(ArmRest arm, double target, StruckPart part, UpperState up, double aimDy, HookStyle? hook)
    {
        double Front(double travel, double lean, double stretch) =>
            _facing * GloveFront(arm, Pose(arm, travel, stretch, 1, lean, up.YawDeg, up.Offset, aimDy, null, hook)).X;
        double Reach(double lean, double stretch) => Front(MaxTravel(arm, stretch, lean, up, aimDy, hook), lean, stretch);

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

        var most = MaxTravel(arm, stretch, lean, up, aimDy, hook);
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
