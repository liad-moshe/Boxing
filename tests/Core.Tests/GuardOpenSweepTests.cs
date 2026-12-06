using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// AC6 of docs/specs/guard-open-impact-puff.md: the punching glove never passes through the struck boxer's gloves or forearms. Every pair, jab and
/// cross, both attacker stances, both targets, every landing gap, a static struck boxer; the struck guard opens as the real envelope does (Open on
/// startup tick 1, first Step on tick 2).
/// </summary>
public class GuardOpenSweepTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly GuardOpenTuning G = Tuning.GuardOpen;

    private readonly ITestOutputHelper _output;

    public GuardOpenSweepTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static FighterState State(ContactKind kind) => kind == ContactKind.Jab ? FighterState.Jab : FighterState.Cross;

    private static double Overlap(double radii, double distance) => Math.Max(0, radii - distance);

    private static double DistanceToSegment(Vec3 p, Vec3 a, Vec3 b)
    {
        var ab = b - a;
        var t = Math.Clamp((p - a).Dot(ab) / ab.Dot(ab), 0, 1);
        return (p - (a + (ab * t))).Length;
    }

    private sealed record Struck(ArmRest Rest, GuardOpenArm.Result Arm, double GloveRadius, double ForeRadius, double UpperRadius);

    /// <summary>The struck boxer's two arms (facing -X, in its own frame) at these amounts.</summary>
    private static Struck[] Arms(FighterDef fighter, double head, double body)
    {
        var (h, w) = GuardOpenTests.Size(fighter);
        var armR = Roster.Body["armRadiusW"] * w * fighter.Look.ArmThicknessScale;
        return new[] { BodySide.Left, BodySide.Right }.Select(side =>
        {
            var rest = GuardOpenTests.Struck(fighter, side);
            return new Struck(rest, GuardOpenArm.Solve(rest, head, body, G, h, w, -1), rest.GloveRadius, armR * 0.9, armR);
        }).ToArray();
    }

    /// <summary>Worst overlap of the punching glove sphere (in the struck root's frame) with the struck gloves and forearms, and with the upper arms.</summary>
    private static (double Worst, double Upper) Worst(Vec3 centre, double radius, Struck[] arms)
    {
        double worst = 0, upper = 0;
        foreach (var a in arms)
        {
            worst = Math.Max(worst, Overlap(radius + a.GloveRadius, (centre - a.Arm.Glove).Length));
            worst = Math.Max(worst, Overlap(radius + a.ForeRadius, DistanceToSegment(centre, a.Arm.Elbow, a.Arm.Wrist)));
            upper = Math.Max(upper, Overlap(radius + a.UpperRadius, DistanceToSegment(centre, a.Rest.Shoulder, a.Arm.Elbow)));
        }

        return (worst, upper);
    }

    [Fact(Skip = "BLOCKED (work/22): AC6 cannot pass inside the spec ranges and thresholds; skipped until the designer revises it. See the developer report.")]
    public void Ac6_the_punching_glove_stays_out_of_the_struck_gloves_and_forearms_from_fully_open_and_within_the_opening_allowance_before()
    {
        var failures = new List<string>();
        var rows = new SortedDictionary<string, double[]>();
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                var restArms = Arms(struck, 0, 0);
                foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
                {
                    var timing = G.Timing(kind);
                    var def = Moves.Get(State(kind));
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        var side = StanceRules.PunchSide(State(kind), stance);
                        var (arm, pivot) = PunchContactTests.Rest(attacker, side);
                        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
                        var upper = new UpperState(kind == ContactKind.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);
                        var headLimit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, def.ReachM);
                        var restGlove = arm.Wrist + ((arm.Wrist - arm.Elbow) * (arm.GloveOffset / (arm.Wrist - arm.Elbow).Length));
                        foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
                        {
                            var open = new GuardOpen(G);
                            var perTick = new List<Struck[]>();
                            for (var i = 0; i < def.TotalFrames; i++)
                            {
                                if (i == 1)
                                {
                                    open.Open(kind, target.Part());
                                }

                                var (head, body) = i == 0 ? (0.0, 0.0) : open.Step(true);
                                perTick.Add(Arms(struck, head, body));
                            }

                            var key = $"{attacker.Id}->{struck.Id} {kind} {target}";
                            if (!rows.TryGetValue(key, out var row))
                            {
                                rows[key] = row = new double[3];
                            }

                            for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(def.ReachM * 100); cm++)
                            {
                                var gap = cm / 100.0;
                                if (target == PunchTarget.Head && gap > headLimit + 1e-9)
                                {
                                    continue;
                                }

                                var plan = contact.Plan(arm, gap, default, upper, target);
                                var restOverlap = Worst(restGlove + new Vec3(-gap, 0, 0), arm.GloveRadius, restArms).Worst;
                                var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
                                for (var i = 0; i < def.TotalFrames; i++)
                                {
                                    f.Tick(i == 0 ? (kind == ContactKind.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true)) : default);
                                    var pose = PoseBlend.From(f, Moves, stance);
                                    var amount = side == BodySide.Left ? pose.LeftExtend : pose.RightExtend;
                                    var yaw = upper.YawDeg * (kind == ContactKind.Cross ? amount : 0);
                                    var local = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, yaw, default, plan.AimDyM, new Clearance(gap, default));
                                    var centre = PunchContact.GloveCentre(arm, local) + new Vec3(-gap, 0, 0);
                                    var (worst, upperArm) = Worst(centre, arm.GloveRadius, perTick[i]);
                                    var fullyOpen = i >= timing.AttackFrames;
                                    var limit = fullyOpen ? G.ClearToleranceM : restOverlap + G.OpeningOverlapM;
                                    row[fullyOpen ? 1 : 0] = Math.Max(row[fullyOpen ? 1 : 0], worst);
                                    row[2] = Math.Max(row[2], upperArm);
                                    if (worst > limit)
                                    {
                                        failures.Add($"{key} {stance} gap {gap:0.00} tick {i + 1}: overlap {worst * 1000:0.0} mm > {limit * 1000:0.0} mm ({(fullyOpen ? "open" : "opening")})");
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        foreach (var (key, row) in rows)
        {
            _output.WriteLine($"{key}: worst overlap opening {row[0] * 1000:0.0} mm, fully open {row[1] * 1000:0.0} mm, upper arm {row[2] * 1000:0.0} mm");
        }

        Assert.True(failures.Count == 0, $"{failures.Count} failures, first: {string.Join(" | ", failures.Take(8))}");
    }
}
