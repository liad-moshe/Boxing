using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #21 (docs/specs/punch-contact.md) that the developer's tests do not cover:
/// AC10 with the second contact landing in any phase of the first (including the fall) and with mixed struck parts,
/// the head-displacement ceiling of the stack cap (AC13 / Balance values) and the smallest lean cap.
/// </summary>
public class QaPunchContactAcceptanceTests
{
    private readonly ITestOutputHelper _output;
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();

    public QaPunchContactAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static PunchReaction Peaks(ContactKind kind) => kind == ContactKind.Jab ? Tuning.Reaction.Jab : Tuning.Reaction.Cross;

    private static double[] Channels(ReactionPose p) => new[] { p.HeadPitchDeg, Math.Abs(p.HeadYawDeg), p.TorsoPitchDeg, p.RockBackH };

    private static double[] PunchPeaks(ContactKind kind, StruckPart part)
    {
        var p = Peaks(kind);
        var share = part == StruckPart.Torso ? Tuning.Reaction.BodyHitHeadShare : 1.0;
        return new[] { p.HeadPitchDeg * share, p.HeadYawDeg * share, p.TorsoPitchDeg, p.RockBackH };
    }

    private static double[] Caps()
    {
        var c = Tuning.Reaction.Cross;
        var s = Tuning.Reaction.StackCapShare;
        return new[] { s * c.HeadPitchDeg, s * c.HeadYawDeg, s * c.TorsoPitchDeg, s * c.RockBackH };
    }

    // AC10: a second punch registered on any tick of the first one's whole envelope (rise, hold AND fall), same glove side so the
    // yaw channel stacks, any struck-part mix. The new peak is min(a + that punch's peak, cap), no jump, never above the cap, exactly 0 at the end.
    [Theory]
    [InlineData(ContactKind.Jab, ContactKind.Cross, StruckPart.Head, StruckPart.Head)]
    [InlineData(ContactKind.Jab, ContactKind.Cross, StruckPart.Torso, StruckPart.Head)]
    [InlineData(ContactKind.Jab, ContactKind.Cross, StruckPart.Head, StruckPart.Torso)]
    [InlineData(ContactKind.Cross, ContactKind.Cross, StruckPart.Head, StruckPart.Head)]
    [InlineData(ContactKind.Cross, ContactKind.Jab, StruckPart.Neck, StruckPart.Torso)]
    public void Second_contact_in_any_phase_of_the_first_stacks_to_min_of_sum_and_cap_without_a_jump(ContactKind first, ContactKind second, StruckPart firstPart, StruckPart secondPart)
    {
        var f = Peaks(first);
        var total = f.AttackFrames + f.HoldFrames + f.ReturnFrames;
        var cap = Caps();
        var secondPeaks = PunchPeaks(second, secondPart);
        var s = Peaks(second);
        for (var a = 0; a <= total + 2; a++)
        {
            var r = new HitReaction(Tuning.Reaction);
            r.Register(first, firstPart, BodySide.Left, 1);
            var before = a == 0 ? default : Run(r, a).Last();
            var beforeC = Channels(before);
            r.Register(second, secondPart, BodySide.Left, 1);
            var after = r.Step();
            var afterC = Channels(after);
            var expectedPeak = new double[4];
            for (var i = 0; i < 4; i++)
            {
                Assert.True(afterC[i] >= beforeC[i] - 1e-12, $"a={a} channel {i}: jump down {beforeC[i]} -> {afterC[i]}");
                expectedPeak[i] = Math.Min(beforeC[i] + secondPeaks[i], cap[i]);
            }

            var observed = new double[4];
            foreach (var p in Run(r, s.AttackFrames + s.HoldFrames).Prepend(after))
            {
                var c = Channels(p);
                for (var i = 0; i < 4; i++)
                {
                    observed[i] = Math.Max(observed[i], c[i]);
                    Assert.True(c[i] <= cap[i] + 1e-9, $"a={a} channel {i} above the cap");
                }
            }

            for (var i = 0; i < 4; i++)
            {
                Assert.Equal(expectedPeak[i], observed[i], 1e-9);
            }

            Run(r, s.ReturnFrames + 1);
            Assert.False(r.IsActive);
            Assert.Equal(new ReactionPose(0, 0, 0, 0, 1), r.Step());
        }
    }

    private static List<ReactionPose> Run(HitReaction r, int steps)
    {
        var list = new List<ReactionPose>();
        for (var i = 0; i < steps; i++)
        {
            list.Add(r.Step());
        }

        return list;
    }

    // Spec Balance values: reaction.maxHeadDisplacementM is the ceiling for how far the head front moves back at the stack cap.
    // The stack cap pose is the worst case (all channels at stackCapShare x the cross peak, head hit).
    [Theory]
    [InlineData("anvil")]
    [InlineData("ghost")]
    public void Head_front_at_the_stack_cap_moves_back_no_further_than_maxHeadDisplacementM(string id)
    {
        var fighter = Roster.FindOrFirst(id);
        var surface = BodySurface.Build(Roster.Body, fighter.Look, Roster.BaseHeight, Roster.BaseWidth);
        var h = Roster.BaseHeight * fighter.Look.HeightScale;
        var cap = Caps();
        var capped = new StruckPose(-cap[3] * h, 0, cap[2], cap[0]);

        double Foremost(StruckPose pose)
        {
            var best = double.NegativeInfinity;
            for (var y = surface.SkullBaseY - 0.3; y <= surface.SkullBaseY + 0.6; y += 0.0005)
            {
                var d = surface.Depth(StruckPart.Head, y, pose);
                if (!double.IsNaN(d))
                {
                    best = Math.Max(best, d);
                }
            }

            return best;
        }

        var shift = Foremost(default) - Foremost(capped);
        _output.WriteLine($"{id}: head front moves back {shift:0.0000} m at the stack cap (ceiling {Tuning.Reaction.MaxHeadDisplacementM})");
        Assert.True(shift > 0);
        Assert.True(shift <= Tuning.Reaction.MaxHeadDisplacementM, $"{id}: head front moves back {shift:0.000} m, above maxHeadDisplacementM");
    }

    // Spec AC4: leanInMaxDeg is "the smallest value ... for which the sweep passes". The developer pins whole degrees only; probe in 0.5 deg steps (17 to 18, to keep the suite fast). Body target only (the head reach is covered by HeadBodyPunchTests, AC17).
    [Fact]
    public void Probe_smallest_lean_cap_in_half_degree_steps()
    {
        double? smallest = null;
        for (var lean = 17.0; lean <= 18.0 + 1e-9; lean += 0.5)
        {
            var uncovered = Uncovered(Tuning.Contact with { LeanInMaxDeg = lean });
            _output.WriteLine($"lean {lean:0.00}: {uncovered} uncovered cases");
            if (uncovered == 0 && smallest is null)
            {
                smallest = lean;
            }
        }

        _output.WriteLine($"smallest passing quarter-degree lean: {smallest}");
        Assert.NotNull(smallest);
        Assert.True(smallest <= 18.0);
    }

    private static int Uncovered(ContactTuning tuning)
    {
        var count = 0;
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
                {
                    var state = kind == ContactKind.Jab ? FighterState.Jab : FighterState.Cross;
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        var (arm, pivot) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(state, stance));
                        var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                        var contact = new PunchContact(tuning, Tuning.Aim, surface, 1, pivot);
                        var upper = new UpperState(kind == ContactKind.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);
                        for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(Moves.Get(state).ReachM * 100); cm++)
                        {
                            var gap = cm / 100.0;
                            var plan = contact.Plan(arm, gap, default, upper, PunchTarget.Body);
                            var local = contact.Pose(arm, plan.TravelM, plan.Stretch, 1, plan.LeanDeg, upper.YawDeg, default, plan.AimDyM, new Clearance(gap, default));
                            var centre = PunchContact.GloveCentre(arm, local);
                            var front = PunchContact.GloveFront(arm, local);
                            var error = front.X - (gap - HeadBodyPunchTests.Deepest(surface, centre.Y, default));
                            if (plan.Capped || Math.Abs(error) > tuning.TouchToleranceM)
                            {
                                count++;
                            }
                        }
                    }
                }
            }
        }

        return count;
    }
}
