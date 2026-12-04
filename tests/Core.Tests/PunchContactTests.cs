using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC3 to AC7 of docs/specs/punch-contact.md: the glove stops on the struck body (shipped data, every pair, both stances, every gap).</summary>
public class PunchContactTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly PunchReaction CrossPeak = Tuning.Reaction.Cross;

    /// <summary>One arm as FighterBuilder builds it (facing +X).</summary>
    internal static (ArmRest Arm, double PivotY) Rest(FighterDef fighter, BodySide side)
    {
        var look = fighter.Look;
        var b = Roster.Body;
        var h = Roster.BaseHeight * look.HeightScale;
        var w = Roster.BaseWidth * look.WidthScale;
        var hipY = (b["footHeightH"] + b["lowerLegLengthH"] + b["upperLegLengthH"]) * h;
        var shortsTop = hipY + (b["shortsHeightH"] * h * 0.5);
        var torsoTop = shortsTop - (b["waistbandHeightH"] * h) + (b["torsoHeightH"] * h);
        var shoulderY = torsoTop - (b["shoulderRadiusW"] * w * 0.6);
        var shoulderHalf = b["shoulderSpanW"] * w * look.ShoulderScale * 0.5;
        var upperLen = b["upperArmLengthH"] * h * look.ArmLengthScale;
        var foreLen = b["forearmLengthH"] * h * look.ArmLengthScale;
        var gloveR = b["gloveRadiusH"] * h;
        var gloveOffset = gloveR * b["gloveStretch"] * 0.6;
        var pose = GuardPose.Solve(upperLen, foreLen, gloveOffset, b["guardElbowBendDeg"], (b["guardGloveHeightH"] * h) - shoulderY);
        var zSign = side == BodySide.Left ? -1.0 : 1.0;
        var shoulder = new Vec3(0, shoulderY, zSign * shoulderHalf);
        var elbow = shoulder + new Vec3(pose.Elbow.Fwd, pose.Elbow.Up, -zSign * shoulderHalf * 0.2);
        var wrist = new Vec3(shoulder.X + pose.Wrist.Fwd, shoulderY + pose.Wrist.Up, zSign * Math.Max(gloveR * 1.1, shoulderHalf * 0.2));
        var pivotY = shortsTop - (((b["waistbandHeightH"] * h) + 0.003) * 0.5);

        // As built: the limbs run shoulder to elbow to wrist (the elbow is tucked inward, so they are a little longer than the formula lengths),
        // and the glove is the sphere scaled by gloveStretch along the world Y axis, so its length along the forearm is radius x |scaled Y axis|.
        var dir = (wrist - elbow) * (1.0 / (wrist - elbow).Length);
        var stretch = b["gloveStretch"];
        var half = gloveR * Math.Sqrt((dir.X * dir.X) + (stretch * stretch * dir.Y * dir.Y) + (dir.Z * dir.Z));
        return (new ArmRest(shoulder, elbow, wrist, (elbow - shoulder).Length, (wrist - elbow).Length, gloveOffset, half, gloveR), pivotY);
    }

    private static BodySurface Surface(FighterDef f) => BodySurface.Build(Roster.Body, f.Look, Roster.BaseHeight, Roster.BaseWidth);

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

    /// <summary>The blend of the punching glove at every tick of a punch thrown at this gap.</summary>
    private static List<(PoseBlend Pose, double Amount, MovePhase Phase, ContactKind Contact)> Ticks(ContactKind kind, Stance stance, double gap)
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var press = kind == ContactKind.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true);
        var list = new List<(PoseBlend, double, MovePhase, ContactKind)>();
        var side = StanceRules.PunchSide(State(kind), stance);
        for (var i = 0; i < Moves.Get(State(kind)).TotalFrames; i++)
        {
            f.Tick(i == 0 ? press : default);
            var pose = PoseBlend.From(f, Moves, stance);
            list.Add((pose, side == BodySide.Left ? pose.LeftExtend : pose.RightExtend, f.Phase, f.Contact));
        }

        return list;
    }

    private static IEnumerable<(FighterDef Attacker, FighterDef Struck, ContactKind Kind, Stance Stance)> Cases()
    {
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
                {
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        yield return (attacker, struck, kind, stance);
                    }
                }
            }
        }
    }

    [Fact]
    public void Struck_part_with_the_shipped_roster_is_head_for_ghost_on_anvil_and_torso_for_anvil_on_ghost()
    {
        var anvil = Roster.FindOrFirst("anvil");
        var ghost = Roster.FindOrFirst("ghost");
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
        {
            Assert.Equal(StruckPart.Head, PartFor(ghost, anvil, kind));
            Assert.Equal(StruckPart.Torso, PartFor(anvil, ghost, kind));
        }

        // The part is the deepest one overlapping the glove's vertical extent at that glove height.
        foreach (var (attacker, struck, kind, stance) in Cases())
        {
            var (arm, pivot) = Rest(attacker, StanceRules.PunchSide(State(kind), stance));
            var contact = new PunchContact(Tuning.Contact, Surface(struck), 1, pivot);
            var plan = contact.Plan(arm, Moves.Get(State(kind)).ReachM, default, FullUpper(kind, stance));
            var centre = PunchContact.GloveCentre(arm, contact.Pose(arm, plan.TravelM, plan.Stretch, 1, plan.LeanDeg, FullUpper(kind, stance).YawDeg, default));
            var expected = Surface(struck).Strike(centre.Y, arm.GloveRadius, default);
            Assert.Equal(expected.Part, plan.Part);
        }
    }

    private static StruckPart PartFor(FighterDef attacker, FighterDef struck, ContactKind kind)
    {
        var (arm, pivot) = Rest(attacker, BodySide.Left);
        var contact = new PunchContact(Tuning.Contact, Surface(struck), 1, pivot);
        return contact.Plan(arm, 1.0, default, FullUpper(kind, Stance.Orthodox)).Part;
    }

    /// <summary>The sweep of AC4 to AC6; returns the cases the plan could not cover (capped) so the lean cap can be chosen.</summary>
    private static int Sweep(ContactTuning tuning, bool assertOthers)
    {
        var capped = 0;
        foreach (var (attacker, struck, kind, stance) in Cases())
        {
            var side = StanceRules.PunchSide(State(kind), stance);
            var (arm, pivot) = Rest(attacker, side);
            var surface = Surface(struck);
            var contact = new PunchContact(tuning, surface, 1, pivot);
            var upper = FullUpper(kind, stance);
            foreach (var gap in Gaps(kind))
            {
                var plan = contact.Plan(arm, gap, default, upper);
                if (plan.Capped)
                {
                    capped++;
                    continue;
                }

                if (!assertOthers)
                {
                    continue;
                }

                var who = $"{attacker.Id}->{struck.Id} {kind} {stance} gap {gap:0.00}";
                Assert.InRange(plan.LeanDeg, 0, tuning.LeanInMaxDeg + 1e-9);
                Assert.InRange(plan.Stretch, 0, tuning.MaxArmStretch + 1e-9);
                Assert.True(plan.Stretch == 0 || Math.Abs(plan.LeanDeg - tuning.LeanInMaxDeg) < 1e-9, $"{who}: stretch before the lean is used up");
                var bare = new PunchContact(tuning with { LeanInMaxDeg = 0, MaxArmStretch = 0 }, surface, 1, pivot).Plan(arm, gap, default, upper);
                Assert.True(plan.LeanDeg == 0 == !bare.Capped || plan.LeanDeg > 0 == bare.Capped, $"{who}: lean used although the drive and the elbow reach");

                foreach (var (pose, amount, _, contactKind) in Ticks(kind, stance, gap))
                {
                    var at = plan.At(amount);
                    var yaw = upper.YawDeg * (kind == ContactKind.Cross ? amount : 0);
                    var local = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, yaw, default);
                    var front = PunchContact.GloveFront(arm, local);
                    var centre = PunchContact.GloveCentre(arm, local);
                    var surfaceF = gap - surface.Strike(centre.Y, arm.GloveRadius, default).Depth;
                    Assert.True(front.X - surfaceF <= tuning.PenetrationToleranceM, $"{who}: glove {front.X - surfaceF:0.0000} m inside the surface at blend {amount:0.00}");
                    if (contactKind != ContactKind.None)
                    {
                        Assert.Equal(1.0, amount);
                        Assert.True(Math.Abs(front.X - surfaceF) <= tuning.TouchToleranceM, $"{who}: glove front {front.X - surfaceF:0.0000} m from the surface at the contact tick");
                    }

                    // AC5: the limbs keep their built length times (1 + s), the elbow is not above the glove.
                    var grow = 1 + at.Stretch;
                    Assert.Equal(arm.UpperLength * grow, (local.Elbow - local.Shoulder).Length, 1e-6);
                    Assert.Equal(arm.ForeLength * grow, (local.Wrist - local.Elbow).Length, 1e-6);
                    var line = (local.Wrist - local.Shoulder) * (1.0 / (local.Wrist - local.Shoulder).Length);
                    var onLine = local.Shoulder + (line * (local.Elbow - local.Shoulder).Dot(line));
                    Assert.True(local.Elbow.Y <= onLine.Y + 1e-9, $"{who}: the elbow folds above the shoulder-to-glove line");
                }
            }
        }

        return capped;
    }

    [Fact]
    public void Glove_stops_on_the_surface_with_the_reach_tiers_used_in_order_for_every_pair_punch_stance_and_gap_the_caps_cover()
    {
        Sweep(Tuning.Contact, assertOthers: true);
    }

    [Fact]
    public void Every_pair_reaches_its_longest_gap_with_the_shipped_caps()
    {
        Assert.Equal(0, Sweep(Tuning.Contact, assertOthers: true));
    }

    [Fact]
    public void The_shipped_lean_cap_is_the_smallest_whole_degree_in_its_range_for_which_the_sweep_passes()
    {
        var lean = Tuning.Contact.LeanInMaxDeg;
        Assert.Equal(Math.Round(lean), lean);
        Assert.True(lean > 12, "at the bottom of the range there is nothing smaller to check");
        Assert.NotEqual(0, Sweep(Tuning.Contact with { LeanInMaxDeg = lean - 1 }, assertOthers: false));
    }

    [Fact]
    public void Travel_lean_and_stretch_follow_the_pose_blend_scaled_by_their_full_values()
    {
        var anvil = Roster.FindOrFirst("anvil");
        var ghost = Roster.FindOrFirst("ghost");
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
        {
            var (arm, pivot) = Rest(anvil, BodySide.Left);
            var contact = new PunchContact(Tuning.Contact, Surface(ghost), 1, pivot);
            var gap = Moves.Get(State(kind)).ReachM;
            var plan = contact.Plan(arm, gap, default, FullUpper(kind, Stance.Orthodox));
            Assert.True(plan.LeanDeg > 0 && plan.Stretch > 0, "a long punch by the short-armed boxer needs the lean and some stretch");
            var previous = default(PunchPlan);
            var previousAmount = 0.0;
            var ticks = Ticks(kind, Stance.Southpaw == Stance.Orthodox ? Stance.Southpaw : Stance.Orthodox, gap);
            foreach (var (pose, amount, phase, _) in ticks)
            {
                var at = plan.At(amount);
                Assert.InRange(at.TravelM, 0, plan.TravelM + 1e-12);
                Assert.InRange(at.LeanDeg, 0, plan.LeanDeg + 1e-12);
                Assert.InRange(at.Stretch, 0, plan.Stretch + 1e-12);
                if (phase == MovePhase.Active)
                {
                    Assert.Equal(plan.TravelM, at.TravelM);
                    Assert.Equal(plan.LeanDeg, at.LeanDeg);
                    Assert.Equal(plan.Stretch, at.Stretch);
                }

                if (phase == MovePhase.Startup)
                {
                    Assert.True(at.TravelM >= previous.TravelM && at.LeanDeg >= previous.LeanDeg && at.Stretch >= previous.Stretch);
                }

                var step = Math.Abs(amount - previousAmount);
                Assert.True(Math.Abs(at.TravelM - previous.TravelM) <= (step * plan.TravelM) + 1e-9);
                Assert.True(Math.Abs(at.LeanDeg - previous.LeanDeg) <= (step * plan.LeanDeg) + 1e-9);
                Assert.True(Math.Abs(at.Stretch - previous.Stretch) <= (step * plan.Stretch) + 1e-9);
                previous = at;
                previousAmount = amount;
                Assert.True(pose != default);
            }
        }
    }

    [Fact]
    public void A_surface_moved_back_by_a_reaction_is_reached_up_to_the_caps_and_never_entered()
    {
        var reaction = new HitReaction(Tuning.Reaction);
        var poses = new List<StruckPose> { default };
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
        {
            reaction.Register(kind, StruckPart.Head, BodySide.Left, 1);
            for (var i = 0; i < 12; i++)
            {
                var r = reaction.Step();
                poses.Add(new StruckPose(-r.RockBackH * Roster.BaseHeight, 0, r.TorsoPitchDeg, r.HeadPitchDeg));
            }
        }

        var reached = 0;
        foreach (var (attacker, struck, kind, stance) in Cases())
        {
            var (arm, pivot) = Rest(attacker, StanceRules.PunchSide(State(kind), stance));
            var surface = Surface(struck);
            var contact = new PunchContact(Tuning.Contact, surface, 1, pivot);
            var upper = FullUpper(kind, stance);
            foreach (var pose in poses)
            {
                foreach (var gap in new[] { Moves.MinSeparationM, 0.9, Moves.Get(State(kind)).ReachM })
                {
                    var plan = contact.Plan(arm, gap, pose, upper);
                    var local = contact.Pose(arm, plan.TravelM, plan.Stretch, 1, plan.LeanDeg, upper.YawDeg, default);
                    var centre = PunchContact.GloveCentre(arm, local);
                    var front = PunchContact.GloveFront(arm, local);
                    var surfaceF = gap - surface.Strike(centre.Y, arm.GloveRadius, pose).Depth;
                    Assert.True(front.X - surfaceF <= Tuning.Contact.PenetrationToleranceM, $"{attacker.Id}->{struck.Id} {kind} gap {gap}: glove {front.X - surfaceF:0.000} m inside");
                    if (!plan.Capped)
                    {
                        reached++;
                        Assert.True(Math.Abs(front.X - surfaceF) <= Tuning.Contact.TouchToleranceM, $"{attacker.Id}->{struck.Id} {kind} gap {gap}: {front.X - surfaceF:0.000} m off");
                    }
                }
            }
        }

        Assert.True(reached > 100);
        Assert.True(CrossPeak.RockBackH > 0);
    }
}
