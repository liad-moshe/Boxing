using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA (issue #27, step 3): an independent sweep of AC33 and AC34 over every pair of fighters, both uppercuts, both stances, both targets and every landing gap
/// (1 cm steps). The vertical path is re-derived here from Design U (smoothstep dip, rise, legal floor from the struck surface itself, never above min(rest, plan))
/// and compared with the pose the production code produces tick by tick; the lowest point of the glove is checked against the struck torso bottom on every tick of
/// every uppercut (head target too); the chin aim is checked against the data share; the elbow HINT below the glove on every Active tick; the solved elbow's
/// height above the glove is printed, not asserted (spec clarification of 2026-12-11).
/// </summary>
public class QaStep3UppercutGeometryTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly FighterState[] Uppercuts = { FighterState.LeadUppercut, FighterState.RearUppercut };

    private readonly ITestOutputHelper _output;

    public QaStep3UppercutGeometryTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static double Smooth(double x)
    {
        var c = Math.Min(Math.Max(x, 0), 1);
        return c * c * (3 - (2 * c));
    }

    /// <summary>Design U: the glove-centre height at startup blend b.</summary>
    private static double Wanted(double b, double rest, double plan, double dipM, double share, double floor)
    {
        var top = Math.Min(rest, plan);
        var dip = Math.Min(Math.Max(top - dipM, floor), top);
        return b <= share ? rest + ((dip - rest) * Smooth(b / share)) : dip + ((plan - dip) * Smooth((b - share) / (1 - share)));
    }

    [Fact]
    public void Every_tick_of_every_landing_uppercut_follows_the_design_u_path_and_stays_above_the_torso_bottom()
    {
        var share = Moves.Visual.UppercutDipShare;
        var chinShare = Tuning.Aim.UppercutHeadHeightShare;
        Assert.InRange(chinShare, 0.05, 0.3);
        Assert.Equal(0.15, chinShare, 9);
        var worstMargin = new Dictionary<string, double>();
        var highestElbow = new Dictionary<PunchTarget, double> { [PunchTarget.Head] = double.MinValue, [PunchTarget.Body] = double.MinValue };
        var worstActiveDeviation = 0.0;
        var hintChecks = 0;
        var pathTicks = 0;
        var floorHeld = 0;
        var dipsBelowRest = 0;

        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                var torsoBottom = surface.Span(StruckPart.Torso, default).Low;
                var h = Roster.BaseHeight * attacker.Look.HeightScale;
                foreach (var move in Uppercuts)
                {
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        var (arm, pivot) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(move, stance));
                        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
                        var upper = new UpperState(PoseBlend.FullTurnDeg(move, Moves.Visual, stance), default);
                        var floor = torsoBottom + arm.GloveRadius;
                        Assert.Equal(floor, contact.LegalFloorY(arm, default), 1e-9);
                        var rest = PunchContact.RestGloveHeight(arm);
                        var reach = Moves.Get(move).ReachM;
                        var planStyle = HookStyle.ForUppercut(Moves.Visual, h, arm.UpperLength, floor, false);
                        var headLimit = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, reach, planStyle);

                        foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
                        {
                            // The chin aim of Design U: Head = chin + share x head span (lower than the straights' aim); Body = the body aim.
                            var (low, high) = surface.Span(target.Part(), default);
                            var aim = contact.AimHeight(target, default, uppercut: true);
                            var expectedAim = target == PunchTarget.Head ? low + (chinShare * (high - low)) : low + (Tuning.Aim.BodyHeightShare * (high - low));
                            Assert.Equal(expectedAim, aim, 1e-9);
                            if (target == PunchTarget.Head)
                            {
                                Assert.True(aim < contact.AimHeight(PunchTarget.Head, default), "the head uppercut must aim lower than the straights");
                            }

                            for (var cm = (int)Math.Round(Moves.MinSeparationM * 100); cm <= (int)Math.Round(reach * 100); cm++)
                            {
                                var gap = cm / 100.0;
                                if (target == PunchTarget.Head && gap > headLimit + 1e-9)
                                {
                                    continue;
                                }

                                var plan = contact.Plan(arm, gap, default, upper, target, planStyle);
                                Assert.False(plan.Capped, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00}: capped");
                                var style = HookStyle.ForUppercut(Moves.Visual, h, arm.UpperLength, floor, true).WithPlan(plan);
                                var dipH = Moves.Visual.UppercutDipH * h;

                                var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
                                var def = Moves.Get(move);
                                var previous = double.NaN;
                                var previousBlend = 0.0;
                                for (var i = 0; i < def.TotalFrames; i++)
                                {
                                    f.Tick(i == 0 ? Sim.Press(move, target == PunchTarget.Body) : default);
                                    var blend = PoseBlend.From(f, Moves, stance);
                                    var amount = StanceRules.PunchSide(move, stance) == BodySide.Left ? blend.LeftExtend : blend.RightExtend;
                                    var startup = f.Phase == MovePhase.Startup;
                                    var pose = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * amount, default, plan.AimDyM, new Clearance(gap, default), startup ? style : style with { Up = style.Up!.Value with { InStartup = false } });
                                    var centre = PunchContact.GloveCentre(arm, pose);

                                    // Legal height: the glove's lowest point is never below the torso bottom (head-body AC6), for both targets.
                                    var margin = centre.Y - arm.GloveRadius - torsoBottom;
                                    Assert.True(margin >= -1e-9, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00} tick {i + 1}: glove {-margin:0.0000} m below the torso bottom");
                                    var key = $"{attacker.Id}->{struck.Id} {target}";
                                    worstMargin[key] = Math.Min(worstMargin.GetValueOrDefault(key, double.MaxValue), margin);

                                    if (startup && amount > 0 && amount < 1)
                                    {
                                        // The path: equals the independently derived height (1e-6), sinks (non-strictly) up to the dip share and rises after it.
                                        var wanted = Wanted(amount, rest, plan.GloveHeightM, dipH, share, floor);
                                        Assert.True(Math.Abs(wanted - centre.Y) < 1e-6, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00} tick {i + 1} b {amount:0.000}: want {wanted:0.00000} got {centre.Y:0.00000}");
                                        pathTicks++;
                                        // Monotone on each side of the dip share; the one tick pair that straddles the share (the lowest point lies between two ticks) is skipped.
                                        if (!double.IsNaN(previous))
                                        {
                                            if (amount <= share + 1e-12)
                                            {
                                                Assert.True(centre.Y <= previous + 1e-6, $"{attacker.Id}->{struck.Id} {move} {target} gap {gap:0.00}: rises before the dip share (b {amount:0.00})");
                                            }
                                            else if (previousBlend >= share - 1e-12)
                                            {
                                                Assert.True(centre.Y >= previous - 1e-6, $"{attacker.Id}->{struck.Id} {move} {target} gap {gap:0.00}: sinks after the dip share (b {amount:0.00})");
                                            }
                                        }
                                    }

                                    if (startup)
                                    {
                                        previous = centre.Y;
                                        previousBlend = amount;
                                    }

                                    if (f.Phase == MovePhase.Active)
                                    {
                                        // b = 1: the plan's height exactly; the elbow HINT is below the glove centre (the solved elbow height is only printed).
                                        // (The plan is solved without the surface clearance; with it the glove may be drawn back a few millimetres, which tilts the forearm: within aim.heightToleranceM.)
                                        var activeDeviation = Math.Abs(centre.Y - plan.GloveHeightM);
                                        worstActiveDeviation = Math.Max(worstActiveDeviation, activeDeviation);
                                        Assert.True(activeDeviation < Tuning.Aim.HeightToleranceM, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00}: Active glove height {centre.Y:0.0000} vs plan {plan.GloveHeightM:0.0000}");
                                        Assert.True(pose.Hint.Y < centre.Y, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00}: hint {pose.Hint.Y - centre.Y:0.0000} above the glove");
                                        highestElbow[target] = Math.Max(highestElbow[target], pose.Elbow.Y - centre.Y);
                                        hintChecks++;
                                    }
                                }

                                // The dip height itself (b = dip share) from the production code against the derivation.
                                var dipPose = contact.Pose(arm, plan.TravelM, plan.Stretch, share, plan.LeanDeg, upper.YawDeg * share, default, plan.AimDyM, new Clearance(gap, default), style);
                                var dipY = PunchContact.GloveCentre(arm, dipPose).Y;
                                var top = Math.Min(rest, plan.GloveHeightM);
                                var dip = Math.Min(Math.Max(top - dipH, floor), top);
                                Assert.True(Math.Abs(dipY - dip) < 1e-6, $"{attacker.Id}->{struck.Id} {move} {stance} {target} gap {gap:0.00}: dip {dipY:0.00000} vs {dip:0.00000}");
                                floorHeld += Math.Abs(dip - floor) < 1e-12 ? 1 : 0;
                                dipsBelowRest += dip < rest - 1e-6 ? 1 : 0;
                            }
                        }
                    }
                }
            }
        }

        Assert.True(hintChecks > 1000 && pathTicks > 3000, $"{hintChecks} hint checks, {pathTicks} path ticks");
        foreach (var kv in worstMargin.OrderBy(k => k.Key))
        {
            _output.WriteLine($"legal height {kv.Key}: smallest margin of the glove's lowest point over the torso bottom {kv.Value * 100:0.00} cm");
        }

        _output.WriteLine($"{pathTicks} Startup path ticks and {hintChecks} Active hint checks verified; {floorHeld} landing paths held at the legal floor; {dipsBelowRest} dip below the rest height");
        _output.WriteLine($"largest Active-tick glove height deviation from the plan height with the surface clearance on: {worstActiveDeviation * 100:0.00} cm (limit {Tuning.Aim.HeightToleranceM * 100:0.0} cm)");
        _output.WriteLine($"highest solved elbow over the glove centre (printed, not asserted): head target {highestElbow[PunchTarget.Head] * 100:0.00} cm, body target {highestElbow[PunchTarget.Body] * 100:0.00} cm");
    }
}
