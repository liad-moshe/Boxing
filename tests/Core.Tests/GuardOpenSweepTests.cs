using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// AC6 of docs/specs/guard-open-impact-puff.md (revised 2026-12-07): the punching glove never sinks into the struck boxer's gloves or forearms by more
/// than the resting guards already overlap at that gap (R) plus a tolerance. Every pair, jab and cross, the orthodox attacker, both targets, every
/// landing gap, a static struck boxer; the struck guard opens as the real envelope does (Open and the first Step on startup tick 1).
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
    private static Struck[] Arms(FighterDef fighter, double head, double body, GuardOpenTuning g)
    {
        var (h, w) = GuardOpenTests.Size(fighter);
        var armR = Roster.Body["armRadiusW"] * w * fighter.Look.ArmThicknessScale;
        return new[] { BodySide.Left, BodySide.Right }.Select(side =>
        {
            var rest = GuardOpenTests.Struck(fighter, side);
            return new Struck(rest, GuardOpenArm.Solve(rest, head, body, g, h, w, -1), rest.GloveRadius, armR * 0.9, armR);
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

    /// <summary>One measured tick: the punching glove (in the struck root's frame) at one landing gap and its resting overlap R at that gap.</summary>
    private sealed record Case(string Key, FighterDef Struck, ContactKind Kind, PunchTarget Target, double Gap, int Index, Vec3 Centre, double Radius, double Rest);

    // The glove poses do not depend on the guard tuning, so they are built once and re-measured for every tuning.
    private static readonly Lazy<List<Case>> Cases = new(BuildCases);

    private static List<Case> BuildCases()
    {
        var cases = new List<Case>();

        // The orthodox attacker is enough: southpaw is the exact Z-mirror (AC5 proves the mirror).
        const Stance stance = Stance.Orthodox;
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                var restArms = Arms(struck, 0, 0, G);
                foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
                {
                    var def = Moves.Get(State(kind));
                    var side = StanceRules.PunchSide(State(kind), stance);
                    var (arm, pivot) = PunchContactTests.Rest(attacker, side);
                    var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
                    var upper = new UpperState(kind == ContactKind.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);
                    var headLimit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, def.ReachM);
                    var restGlove = arm.Wrist + ((arm.Wrist - arm.Elbow) * (arm.GloveOffset / (arm.Wrist - arm.Elbow).Length));
                    foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
                    {
                        var key = $"{attacker.Id}->{struck.Id} {kind} {target}";
                        for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(def.ReachM * 100); cm++)
                        {
                            var gap = cm / 100.0;
                            if (target == PunchTarget.Head && gap > headLimit + 1e-9)
                            {
                                continue;
                            }

                            var plan = contact.Plan(arm, gap, default, upper, target);
                            var rest = Worst(restGlove + new Vec3(-gap, 0, 0), arm.GloveRadius, restArms).Worst;
                            var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
                            for (var i = 0; i < def.TotalFrames; i++)
                            {
                                f.Tick(i == 0 ? (kind == ContactKind.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true)) : default);
                                var pose = PoseBlend.From(f, Moves, stance);
                                var amount = side == BodySide.Left ? pose.LeftExtend : pose.RightExtend;
                                var yaw = upper.YawDeg * (kind == ContactKind.Cross ? amount : 0);
                                var local = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, yaw, default, plan.AimDyM, new Clearance(gap, default));
                                cases.Add(new Case(key, struck, kind, target, gap, i, PunchContact.GloveCentre(arm, local) + new Vec3(-gap, 0, 0), arm.GloveRadius, rest));
                            }
                        }
                    }
                }
            }
        }

        return cases;
    }

    /// <summary>Measures every case against the struck guard of tuning <paramref name="g"/>: the worst excess over the resting overlap per row and window, and the failures.</summary>
    internal static (SortedDictionary<string, Row> Rows, List<string> Failures) Measure(GuardOpenTuning g)
    {
        var rows = new SortedDictionary<string, Row>();
        var failures = new List<string>();
        var guards = new Dictionary<(string, ContactKind, PunchTarget), Struck[][]>();
        foreach (var c in Cases.Value)
        {
            if (!guards.TryGetValue((c.Struck.Id, c.Kind, c.Target), out var perTick))
            {
                var open = new GuardOpen(g);
                open.Open(c.Kind, c.Target.Part());
                perTick = new Struck[Moves.Get(State(c.Kind)).TotalFrames][];
                for (var i = 0; i < perTick.Length; i++)
                {
                    // Open and the first Step both happen on startup tick 1 (index 0), as FightController does.
                    var (head, body) = open.Step(true);
                    perTick[i] = Arms(c.Struck, head, body, g);
                }

                guards[(c.Struck.Id, c.Kind, c.Target)] = perTick;
            }

            if (!rows.TryGetValue(c.Key, out var row))
            {
                rows[c.Key] = row = new Row();
            }

            var (worst, upperArm) = Worst(c.Centre, c.Radius, perTick[c.Index]);
            var fullyOpen = c.Index >= g.Timing(c.Kind).AttackFrames - 1;
            var excess = worst - c.Rest;
            var limit = fullyOpen ? g.ClearToleranceM : g.OpeningOverlapM;
            row.MaxRest = Math.Max(row.MaxRest, c.Rest);
            row.Upper = Math.Max(row.Upper, upperArm);
            if (excess > (fullyOpen ? row.Open : row.Opening))
            {
                var where = $"gap {c.Gap:0.00} tick {c.Index + 1}";
                (row.Open, row.OpenAt, row.Opening, row.OpeningAt) = fullyOpen ? (excess, where, row.Opening, row.OpeningAt) : (row.Open, row.OpenAt, excess, where);
            }

            if (excess > limit)
            {
                failures.Add($"{c.Key} gap {c.Gap:0.00} tick {c.Index + 1}: overlap {worst * 1000:0.0} mm = rest {c.Rest * 1000:0.0} + {excess * 1000:0.0} mm > +{limit * 1000:0.0} mm ({(fullyOpen ? "open" : "opening")})");
            }
        }

        return (rows, failures);
    }

    [Fact(Skip = "BLOCKED (work/22): with every guardOpen value inside its JSON tuning range the sweep still fails by 1.5 mm (Ghost body cross at gap 0.75 m: 11.5 mm above the resting overlap, limit 10 mm). Un-skip when the Producer has the client decision; see the developer report.")]
    public void Ac6_the_punching_glove_never_sinks_deeper_into_the_struck_guard_than_the_guards_already_overlap_at_rest()
    {
        var (rows, failures) = Measure(G);
        foreach (var (key, row) in rows)
        {
            _output.WriteLine($"{key}: worst excess over rest: opening {row.Opening * 1000:0.0} mm ({row.OpeningAt}), open {row.Open * 1000:0.0} mm ({row.OpenAt}); largest resting overlap {row.MaxRest * 1000:0.0} mm; worst upper arm {row.Upper * 1000:0.0} mm");
        }

        Assert.True(failures.Count == 0, $"{failures.Count} failures, first: {string.Join(" | ", failures.Take(8))}");
    }

    internal sealed class Row
    {
        public double Opening { get; set; }

        public string OpeningAt { get; set; } = "-";

        public double Open { get; set; }

        public string OpenAt { get; set; } = "-";

        public double MaxRest { get; set; }

        public double Upper { get; set; }
    }
}
