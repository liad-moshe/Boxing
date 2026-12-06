using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>AC5 to AC9, AC17 and AC18 of docs/specs/head-body-punches.md: the glove goes to the player's chosen target (shipped data, every pair, both stances, every landing gap).</summary>
public class HeadBodyPunchTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly PunchTarget[] Targets = { PunchTarget.Head, PunchTarget.Body };
    private static readonly Lazy<Dictionary<string, double>> Limits = new(ComputeLimits);

    private readonly ITestOutputHelper _output;

    public HeadBodyPunchTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static BodySurface Surface(FighterDef f) => BodySurface.Build(Roster.Body, f.Look, Roster.BaseHeight, Roster.BaseWidth);

    /// <summary>The front depth of the deepest part of the boxer at height <paramref name="y"/> (the glove must stay out of every part).</summary>
    internal static double Deepest(BodySurface surface, double y, StruckPose pose) => surface.DeepestDepth(y, pose);

    private static FighterState State(ContactKind kind) => kind == ContactKind.Jab ? FighterState.Jab : FighterState.Cross;

    private static IEnumerable<double> Gaps(ContactKind kind)
    {
        for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(Moves.Get(State(kind)).ReachM * 100); cm++)
        {
            yield return cm / 100.0;
        }
    }

    private static UpperState FullUpper(ContactKind kind, Stance stance) =>
        new(kind == ContactKind.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);

    private readonly record struct Case(FighterDef Attacker, FighterDef Struck, ContactKind Kind, Stance Stance)
    {
        public string Who => $"{Attacker.Id}->{Struck.Id} {Kind} {Stance}";

        public string Pair => $"{Attacker.Id}->{Struck.Id}";

        public string Key => $"{Attacker.Id}|{Struck.Id}|{Kind}|{Stance}";

        public double ReachM => Moves.Get(State(Kind)).ReachM;

        /// <summary>The Head reach limit of Design 3a for a static struck boxer (cached).</summary>
        public double HeadLimit => Limits.Value[Key];
    }

    private static IEnumerable<Case> Cases()
    {
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
                {
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        yield return new Case(attacker, struck, kind, stance);
                    }
                }
            }
        }
    }

    private static Dictionary<string, double> ComputeLimits()
    {
        var result = new Dictionary<string, double>();
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            result[c.Key] = contact.HeadReachLimit(arm, default, FullUpper(c.Kind, c.Stance), Moves.MinSeparationM, c.ReachM);
        }

        return result;
    }

    /// <summary>The landing gaps of a case and target (Body: every gap; Head: up to the head reach limit).</summary>
    private static IEnumerable<double> LandingGaps(Case c, PunchTarget target) =>
        Gaps(c.Kind).Where(g => target == PunchTarget.Body || g <= c.HeadLimit + 1e-9);

    private static (PunchContact Contact, ArmRest Arm) Build(Case c)
    {
        var (arm, pivot) = PunchContactTests.Rest(c.Attacker, StanceRules.PunchSide(State(c.Kind), c.Stance));
        return (new PunchContact(Tuning.Contact, Tuning.Aim, Surface(c.Struck), 1, pivot), arm);
    }

    /// <summary>The pose blend of the punching glove and whether the tick is the contact tick, for every tick of a punch thrown at this gap.</summary>
    private static List<(double Amount, bool Contact)> Blends(ContactKind kind, Stance stance, double gap)
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var press = kind == ContactKind.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true);
        var side = StanceRules.PunchSide(State(kind), stance);
        var list = new List<(double, bool)>();
        for (var i = 0; i < Moves.Get(State(kind)).TotalFrames; i++)
        {
            f.Tick(i == 0 ? press : default);
            var pose = PoseBlend.From(f, Moves, stance);
            list.Add((side == BodySide.Left ? pose.LeftExtend : pose.RightExtend, f.Contact != ContactKind.None));
        }

        return list;
    }

    /// <summary>The pose of one tick: the plan at a blend, with the surface clearance (or without, for the unclamped path).</summary>
    private static PunchPose PoseOf(PunchContact contact, ArmRest arm, PunchPlan plan, UpperState upper, ContactKind kind, double amount, double gap, StruckPose struck, bool clear = true) =>
        contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * (kind == ContactKind.Cross ? amount : 0), default, plan.AimDyM, clear ? new Clearance(gap, struck) : null);

    private static Vec3 Centre(PunchContact contact, ArmRest arm, PunchPlan plan, UpperState upper, ContactKind kind, double amount) =>
        PunchContact.GloveCentre(arm, PoseOf(contact, arm, plan, upper, kind, amount, 0, default, clear: false));

    // AC17 (a)
    [Fact]
    public void The_head_reach_limit_is_the_last_gap_before_the_first_capped_head_plan_and_leaves_a_window()
    {
        var rows = new List<string>();
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var upper = FullUpper(c.Kind, c.Stance);
            var limit = c.HeadLimit;
            Assert.True(limit <= c.ReachM + 1e-12, $"{c.Who}: limit {limit:0.00} above the reach");
            Assert.True(limit >= Moves.MinSeparationM + Tuning.Aim.MinHeadWindowM - 1e-9, $"{c.Who}: limit {limit:0.00} leaves no head window above {Moves.MinSeparationM}");
            foreach (var gap in Gaps(c.Kind))
            {
                var capped = contact.Plan(arm, gap, default, upper, PunchTarget.Head).Capped;
                Assert.Equal(gap > limit + 1e-9, capped);
            }

            if (limit >= c.ReachM - 1e-12)
            {
                Assert.Equal(c.ReachM, limit);
            }

            if (c.Stance == Stance.Orthodox)
            {
                rows.Add($"head reach {c.Pair} {c.Kind}: limit {limit:0.00} m (reach {c.ReachM:0.00} m, closest {Moves.MinSeparationM:0.00} m)");
            }
        }

        foreach (var row in rows)
        {
            _output.WriteLine(row);
        }
    }

    // AC5
    [Fact]
    public void The_struck_part_is_the_target_part_for_every_pair_punch_stance_target_and_gap()
    {
        var checkedPlans = 0;
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            foreach (var target in Targets)
            {
                foreach (var gap in Gaps(c.Kind))
                {
                    var plan = contact.Plan(arm, gap, default, FullUpper(c.Kind, c.Stance), target);
                    Assert.Equal(target == PunchTarget.Head ? StruckPart.Head : StruckPart.Torso, plan.Part);
                    checkedPlans++;
                }
            }
        }

        Assert.True(checkedPlans > 1000);
    }

    // AC6
    [Fact]
    public void The_glove_centre_is_inside_the_target_span_at_the_aim_height_or_slid_toward_its_resting_height_and_the_head_is_higher_than_the_body()
    {
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var surface = Surface(c.Struck);
            var upper = FullUpper(c.Kind, c.Stance);
            var rest = PunchContact.GloveCentre(arm, contact.Pose(arm, 0, 0, 1, 0, upper.YawDeg, default)).Y;
            foreach (var gap in Gaps(c.Kind))
            {
                var heights = new Dictionary<PunchTarget, double>();
                foreach (var target in Targets.Where(t => t == PunchTarget.Body || gap <= c.HeadLimit + 1e-9))
                {
                    var plan = contact.Plan(arm, gap, default, upper, target);
                    Assert.False(plan.Capped, $"{c.Who} {target} gap {gap:0.00}: a landing plan is capped");
                    var (low, high) = surface.Span(target.Part(), default);
                    var height = Centre(contact, arm, plan, upper, c.Kind, 1).Y;
                    var preferred = contact.AimHeight(target, default);
                    var who = $"{c.Who} {target} gap {gap:0.00}";
                    Assert.InRange(height, low - 1e-6, high + 1e-6);
                    if (Math.Abs(height - preferred) > Tuning.Aim.HeightToleranceM)
                    {
                        // Only the fallback moves the glove, and only toward the attacker's resting glove height.
                        Assert.True(Math.Sign(height - preferred) == Math.Sign(rest - preferred), $"{who}: slid away from the resting height ({height:0.000} vs aim {preferred:0.000}, rest {rest:0.000})");
                        Assert.True(target == PunchTarget.Head || height > preferred, $"{who}: the body glove slid below its aim height");
                    }

                    heights[target] = height;
                }

                if (heights.Count == 2)
                {
                    Assert.True(heights[PunchTarget.Head] - heights[PunchTarget.Body] >= Tuning.Aim.MinHeadBodyGapM, $"{c.Who} gap {gap:0.00}: head {heights[PunchTarget.Head]:0.000} vs body {heights[PunchTarget.Body]:0.000}");
                }
            }
        }
    }

    [Fact]
    public void The_shipped_body_share_is_in_its_legal_range_and_the_part_aimed_for_the_body_is_the_torso()
    {
        Assert.InRange(Tuning.Aim.BodyHeightShare, 0.4, 0.6);
        Assert.InRange(Tuning.Aim.HeadHeightShare, 0.3, 0.6);
        Assert.InRange(Tuning.Aim.MaxDrawBackM, 0.10, 0.20);
        Assert.InRange(Tuning.Aim.MinHeadWindowM, 0.02, 0.05);
        Assert.InRange(Tuning.Aim.MaxClampStepM, 0.04, 0.10);
        Assert.Equal(StruckPart.Torso, PunchTarget.Body.Part());
        Assert.Equal(StruckPart.Head, PunchTarget.Head.Part());
    }

    /// <summary>The struck poses a boxer takes during a jab-then-cross combo and at the stack cap (running reaction), plus rest.</summary>
    private static List<StruckPose> DisplacedPoses(FighterDef struck)
    {
        var h = Roster.BaseHeight * struck.Look.HeightScale;
        var reaction = new HitReaction(Tuning.Reaction);
        var poses = new List<StruckPose> { default };
        foreach (var (kind, part) in new[] { (ContactKind.Jab, StruckPart.Head), (ContactKind.Cross, StruckPart.Torso), (ContactKind.Cross, StruckPart.Head) })
        {
            reaction.Register(kind, part, BodySide.Left, 1);
            for (var i = 0; i < 14; i++)
            {
                var r = reaction.Step();
                poses.Add(new StruckPose(-r.RockBackH * h, 0, r.TorsoPitchDeg, r.HeadPitchDeg));
            }
        }

        var cap = Tuning.Reaction.Cross;
        var s = Tuning.Reaction.StackCapShare;
        poses.Add(new StruckPose(-s * cap.RockBackH * h, 0, s * cap.TorsoPitchDeg, s * cap.HeadPitchDeg));
        return poses;
    }

    // AC6 legal height (gaps every 2 cm and every 4th displaced pose so the test runs in seconds): at every tick of every body punch, with the surface
    // clearance and a displaced surface, the glove's lowest point stays at or above the torso bottom.
    [Fact]
    public void Every_tick_of_every_body_punch_keeps_the_glove_above_the_torso_bottom()
    {
        var margins = new Dictionary<string, double>();
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var surface = Surface(c.Struck);
            var upper = FullUpper(c.Kind, c.Stance);
            foreach (var pose in DisplacedPoses(c.Struck).Where((_, i) => i % 4 == 0 || i > 40))
            {
                foreach (var gap in Gaps(c.Kind).Where((_, i) => i % 2 == 0))
                {
                    var plan = contact.Plan(arm, gap, pose, upper, PunchTarget.Body);
                    foreach (var (amount, _) in Blends(c.Kind, c.Stance, gap))
                    {
                        var centre = PunchContact.GloveCentre(arm, PoseOf(contact, arm, plan, upper, c.Kind, amount, gap, pose));
                        var margin = centre.Y - arm.GloveRadius - surface.Span(StruckPart.Torso, pose).Low;
                        Assert.True(margin >= 0, $"{c.Who} gap {gap:0.00}: the glove's lowest point is {-margin:0.0000} m below the torso bottom at blend {amount:0.00}");
                        margins[c.Pair] = Math.Min(margins.GetValueOrDefault(c.Pair, double.MaxValue), margin);
                    }
                }
            }
        }

        foreach (var (pair, margin) in margins.OrderBy(m => m.Key))
        {
            _output.WriteLine($"legal height {pair}: smallest margin of the body glove's lowest point over the torso bottom {margin * 100:0.00} cm");
        }
    }

    /// <summary>The landing sweep: every case, target and landing gap with a static struck boxer, with the plan and every tick's pose (clamped and unclamped).</summary>
    private static IEnumerable<(Case C, PunchTarget Target, double Gap, PunchContact Contact, ArmRest Arm, PunchPlan Plan, UpperState Upper, List<(double Amount, bool Contact)> Ticks)> LandingSweep()
    {
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var upper = FullUpper(c.Kind, c.Stance);
            foreach (var target in Targets)
            {
                foreach (var gap in LandingGaps(c, target))
                {
                    yield return (c, target, gap, contact, arm, contact.Plan(arm, gap, default, upper, target), upper, Blends(c.Kind, c.Stance, gap));
                }
            }
        }
    }

    // AC7 (landing sweep, plan plus surface clearance, every tick) and the AC18 clearance rules on the same sweep.
    [Fact]
    public void Every_tick_of_every_landing_punch_stops_on_the_target_surface_and_never_inside_any_part_and_the_clearance_obeys_its_rules()
    {
        var worstInside = new Dictionary<string, double>();
        var worstBack = new Dictionary<string, double>();
        var cases = 0;
        foreach (var (c, target, gap, contact, arm, plan, upper, ticks) in LandingSweep())
        {
            var who = $"{c.Who} {target} gap {gap:0.00}";
            var surface = Surface(c.Struck);
            Assert.False(plan.Capped, $"{who}: a landing plan is capped");
            Assert.Equal(target.Part(), plan.Part);
            Assert.InRange(plan.LeanDeg, 0, Tuning.Contact.LeanInMaxDeg + 1e-9);
            Assert.InRange(plan.Stretch, 0, Tuning.Contact.MaxArmStretch + 1e-9);
            Assert.True(plan.Stretch == 0 || Math.Abs(plan.LeanDeg - Tuning.Contact.LeanInMaxDeg) < 1e-9, $"{who}: stretch before the lean is used up");
            var previous = default(Vec3);
            var previousFree = default(Vec3);
            var first = true;
            foreach (var (amount, isContact) in ticks)
            {
                var free = PoseOf(contact, arm, plan, upper, c.Kind, amount, gap, default, clear: false);
                var pose = PoseOf(contact, arm, plan, upper, c.Kind, amount, gap, default);
                var centre = PunchContact.GloveCentre(arm, pose);
                var front = PunchContact.GloveFront(arm, pose);

                // AC18 (4) and AC7: never inside any part by more than the penetration tolerance, on every tick.
                var depth = Deepest(surface, centre.Y, default);
                var inside = double.IsNaN(depth) ? double.NegativeInfinity : front.X - (gap - depth);
                Assert.True(inside <= Tuning.Contact.PenetrationToleranceM, $"{who}: glove {inside:0.0000} m inside at blend {amount:0.00}");
                worstInside[c.Pair] = Math.Max(worstInside.GetValueOrDefault(c.Pair, double.NegativeInfinity), inside);

                // AC18 (1), (2): draw-back is 0 where the pose is not clamped and at blend 0, and bounded.
                Assert.InRange(pose.DrawBackM, 0, Tuning.Aim.MaxDrawBackM + 1e-12);
                if (pose.DrawBackM == 0)
                {
                    Assert.True((pose.Wrist - free.Wrist).Length < 1e-9, $"{who}: pose differs from the plan's without a draw-back");
                }

                if (amount == 0)
                {
                    Assert.Equal(0.0, pose.DrawBackM);
                }

                worstBack[c.Pair] = Math.Max(worstBack.GetValueOrDefault(c.Pair), pose.DrawBackM);

                // AC18 (3): no pop.
                if (!first)
                {
                    Assert.True((centre - previous).Length <= (PunchContact.GloveCentre(arm, free) - previousFree).Length + Tuning.Aim.MaxClampStepM + 1e-9, $"{who}: the glove pops at blend {amount:0.00}");
                }

                (previous, previousFree, first) = (centre, PunchContact.GloveCentre(arm, free), false);

                if (isContact)
                {
                    Assert.Equal(1.0, amount);
                    var onTarget = gap - surface.Depth(target.Part(), centre.Y, default);
                    Assert.True(Math.Abs(front.X - onTarget) <= Tuning.Contact.TouchToleranceM, $"{who}: glove front {front.X - onTarget:0.0000} m from the surface at the contact tick");
                }

                // Limbs at their built lengths x (1 + stretch) after the draw-back too (AC8).
                var grow = 1 + (plan.Stretch * amount);
                Assert.Equal(arm.UpperLength * grow, (pose.Elbow - pose.Shoulder).Length, 1e-6);
                Assert.Equal(arm.ForeLength * grow, (pose.Wrist - pose.Elbow).Length, 1e-6);
            }

            cases++;
        }

        Assert.True(cases > 400);
        foreach (var (pair, v) in worstInside.OrderBy(m => m.Key))
        {
            _output.WriteLine($"clearance {pair}: worst glove front inside any part {v * 100:0.00} cm (negative = outside), largest draw-back {worstBack[pair] * 100:0.00} cm (limit {Tuning.Aim.MaxDrawBackM * 100:0.0} cm)");
        }
    }

    // AC9 (b): a Head punch in reach beyond the head reach is a short miss posed with the capped plan and the clearance.
    [Fact]
    public void A_short_head_miss_reaches_up_at_the_caps_stops_short_of_the_face_and_never_enters_any_part()
    {
        var found = 0;
        foreach (var c in Cases().Where(c => c.HeadLimit < c.ReachM - 1e-9))
        {
            var (contact, arm) = Build(c);
            var surface = Surface(c.Struck);
            var upper = FullUpper(c.Kind, c.Stance);
            foreach (var gap in Gaps(c.Kind).Where(g => g > c.HeadLimit + 1e-9))
            {
                var who = $"{c.Who} gap {gap:0.00}";
                var plan = contact.Plan(arm, gap, default, upper, PunchTarget.Head);
                var body = contact.Plan(arm, gap, default, upper, PunchTarget.Body);
                Assert.True(plan.Capped, $"{who}: the head plan is not capped beyond the limit");
                Assert.Equal(StruckPart.Head, plan.Part);
                Assert.Equal(Tuning.Contact.LeanInMaxDeg, plan.LeanDeg, 1e-9);
                Assert.Equal(Tuning.Contact.MaxArmStretch, plan.Stretch, 1e-9);
                var endCentre = Centre(contact, arm, plan, upper, c.Kind, 1);
                Assert.True(endCentre.Y - Centre(contact, arm, body, upper, c.Kind, 1).Y >= Tuning.Aim.MinHeadBodyGapM, $"{who}: the short miss does not end above the body punch");
                foreach (var (amount, _) in Blends(c.Kind, c.Stance, gap))
                {
                    var pose = PoseOf(contact, arm, plan, upper, c.Kind, amount, gap, default);
                    var centre = PunchContact.GloveCentre(arm, pose);
                    var front = PunchContact.GloveFront(arm, pose);
                    var depth = Deepest(surface, centre.Y, default);
                    Assert.True(double.IsNaN(depth) || front.X - (gap - depth) <= Tuning.Contact.PenetrationToleranceM, $"{who}: glove inside at blend {amount:0.00}");
                    if (amount == 1.0)
                    {
                        var headDepth = surface.Depth(StruckPart.Head, centre.Y, default);
                        headDepth = double.IsNaN(headDepth) ? Deepest(surface, centre.Y, default) : headDepth;
                        Assert.True((gap - headDepth) - front.X >= Tuning.Contact.TouchToleranceM, $"{who}: the short miss reads as touching");
                    }
                }

                found++;
            }
        }

        Assert.True(found > 0, "the shipped roster has no short head miss");
    }

    // AC8: the vertical glove move follows the pose blend like travel, lean and stretch.
    [Fact]
    public void The_vertical_glove_move_follows_the_pose_blend_scaled_by_its_full_value()
    {
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var upper = FullUpper(c.Kind, c.Stance);
            foreach (var target in Targets)
            {
                var gap = Moves.Get(State(c.Kind)).ReachM - 0.1;
                var plan = contact.Plan(arm, gap, default, upper, target);
                var previous = default(PunchPlan);
                var previousAmount = 0.0;
                foreach (var (amount, _) in Blends(c.Kind, c.Stance, gap))
                {
                    var at = plan.At(amount);
                    Assert.True(Math.Abs(at.AimDyM) <= Math.Abs(plan.AimDyM) + 1e-12);
                    Assert.Equal(plan.AimDyM * amount, at.AimDyM, 1e-12);
                    Assert.True(Math.Abs(at.AimDyM - previous.AimDyM) <= (Math.Abs(amount - previousAmount) * Math.Abs(plan.AimDyM)) + 1e-9);
                    previous = at;
                    previousAmount = amount;
                }
            }
        }
    }

    // AC9: a punch out of reach still goes high or low, by the clamped move toward the aim height.
    [Fact]
    public void A_missed_punch_lifts_the_glove_toward_the_aim_height_clamped_and_head_ends_higher_than_body()
    {
        foreach (var c in Cases())
        {
            var (contact, arm) = Build(c);
            var h = Roster.BaseHeight * c.Attacker.Look.HeightScale;
            var cap = Tuning.Aim.MissMaxOffsetH * h;
            var rest = PunchContact.RestGloveHeight(arm);
            var ends = new Dictionary<PunchTarget, double>();
            foreach (var target in Targets)
            {
                var lift = contact.MissLiftM(arm, default, target, h);
                var aim = contact.AimHeight(target, default);
                Assert.Equal(Math.Clamp(aim - rest, -cap, cap), lift, 1e-12);
                Assert.InRange(lift, -cap, cap);
                if (target == PunchTarget.Body)
                {
                    Assert.True(rest + lift >= aim - 1e-12, $"{c.Who}: the body miss ends below its aim height");
                }

                ends[target] = rest + lift;
            }

            Assert.True(ends[PunchTarget.Head] > ends[PunchTarget.Body], $"{c.Who}: the head miss does not end higher than the body miss");
        }
    }

    // AC10: the reaction follows the target: Head gives the head part (peaks of punch-contact AC8), Body the torso (AC17), stacking per channel.
    [Theory]
    [InlineData(ContactKind.Jab)]
    [InlineData(ContactKind.Cross)]
    public void The_impact_part_is_the_target_and_the_reaction_peaks_follow_the_head_share(ContactKind kind)
    {
        var peaks = kind == ContactKind.Jab ? Tuning.Reaction.Jab : Tuning.Reaction.Cross;
        foreach (var c in Cases().Where(c => c.Kind == kind))
        {
            var (contact, arm) = Build(c);
            foreach (var target in Targets)
            {
                var plan = contact.Plan(arm, Moves.MinSeparationM + 0.2, default, FullUpper(kind, c.Stance), target);
                var impact = new ContactImpact(kind, plan.Part, StanceRules.PunchSide(State(kind), c.Stance), 1);
                Assert.Equal(target == PunchTarget.Head ? StruckPart.Head : StruckPart.Torso, impact.Part);
                var reaction = new HitReaction(Tuning.Reaction);
                reaction.Register(impact.Kind, impact.Part, impact.GloveSide, impact.AttackerFacing);
                double pitch = 0, yaw = 0, torso = 0, rock = 0;
                for (var i = 0; i < peaks.AttackFrames + peaks.HoldFrames; i++)
                {
                    var r = reaction.Step();
                    pitch = Math.Max(pitch, r.HeadPitchDeg);
                    yaw = Math.Max(yaw, Math.Abs(r.HeadYawDeg));
                    torso = Math.Max(torso, r.TorsoPitchDeg);
                    rock = Math.Max(rock, r.RockBackH);
                }

                var share = target == PunchTarget.Head ? 1.0 : Tuning.Reaction.BodyHitHeadShare;
                Assert.Equal(peaks.HeadPitchDeg * share, pitch, 1e-9);
                Assert.Equal(peaks.HeadYawDeg * share, yaw, 1e-9);
                Assert.Equal(peaks.TorsoPitchDeg, torso, 1e-9);
                Assert.Equal(peaks.RockBackH, rock, 1e-9);
            }
        }
    }

    [Theory]
    [InlineData(StruckPart.Head, StruckPart.Torso)]
    [InlineData(StruckPart.Torso, StruckPart.Head)]
    public void A_head_jab_then_a_body_cross_and_the_reverse_stack_with_each_punchs_own_head_share(StruckPart first, StruckPart second)
    {
        var reaction = new HitReaction(Tuning.Reaction);
        var j = Tuning.Reaction.Jab;
        var x = Tuning.Reaction.Cross;
        var cap = Tuning.Reaction.StackCapShare;
        reaction.Register(ContactKind.Jab, first, BodySide.Left, 1);
        ReactionPose last = default;
        for (var i = 0; i < j.AttackFrames + j.HoldFrames; i++)
        {
            last = reaction.Step();
        }

        var before = last;
        reaction.Register(ContactKind.Cross, second, BodySide.Left, 1);
        double pitch = 0;
        for (var i = 0; i < x.AttackFrames + x.HoldFrames; i++)
        {
            pitch = Math.Max(pitch, reaction.Step().HeadPitchDeg);
        }

        var shareSecond = second == StruckPart.Head ? 1.0 : Tuning.Reaction.BodyHitHeadShare;
        Assert.Equal(Math.Min(before.HeadPitchDeg + (x.HeadPitchDeg * shareSecond), cap * x.HeadPitchDeg), pitch, 1e-9);
    }
}
