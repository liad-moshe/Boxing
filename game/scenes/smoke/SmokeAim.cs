using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The head / body part of the smoke test (issue #24, docs/specs/head-body-punches.md AC14 to AC16): the body key changes no rule at gaps where head and
/// body give the same outcome, a head punch beyond the head reach is a short miss while the body punch at that gap lands, and a mixed one-two goes
/// where each punch was aimed. The maths is covered by the xUnit tests.
/// </summary>
public partial class Smoke
{
    /// <summary>AC14: the same scripted fight with the body key never held and held for every punch gives identical rules, camera and opponent root.</summary>
    private async Task BodyKeyNoRuleChange(HitReactionTuning tuning)
    {
        var runs = new List<List<(string Rules, float[] Camera)>>();
        var contactLists = new List<string>();
        foreach (var body in new[] { false, true })
        {
            var (_, opponent, fight, controller) = await Fresh("anvil", "ghost", Stance.Orthodox, look: true, footwork: true);
            var camera = _main!.GetNode<FightCamera>("Camera");
            await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro");
            await WaitUntil(() => controller.LastFootworkTick % 36 == 0, 40, "a whole bounce period");
            var trace = new List<(string, float[])>();
            var contactsSeen = new List<string>();
            var frameNo = 0;
            fight.ContactLanded += kind => contactsSeen.Add($"{frameNo}:{kind}");
            async Task Hold(int frames)
            {
                for (var i = 0; i < frames; i++)
                {
                    await NextFrame();
                    var f = fight.Fighter;
                    frameNo++;
                    var t = camera.GlobalTransform;
                    trace.Add(($"{f.X:0.000000}|{f.State}|{f.Phase}|{f.PhaseFrame}|{f.Contact}|{fight.ContactLabel.Visible}|{fight.ContactLabel.Text}|{opponent.Position}", new[] { t.Origin.X, t.Origin.Y, t.Origin.Z, t.Basis.X.X, t.Basis.Y.Y, t.Basis.Z.Z, camera.Fov }));
                }
            }

            if (body)
            {
                Input.ActionPress(InputActions.FightBody);
            }

            // Out of reach (far miss), then the closest gap where every head punch lands (AC17 window).
            await Tap(InputActions.FightJab);
            await Hold(30);
            await Tap(InputActions.FightCross);
            await Hold(36);
            await WalkToGap(fight, GameSession.Moves.MinSeparationM + tuning.Aim.MinHeadWindowM);
            await Tap(InputActions.FightJab);
            await Hold(30);
            await Tap(InputActions.FightCross);
            await Hold(60);
            await Tap(InputActions.FightJab);
            await WaitUntil(() => fight.Fighter.State == FighterState.Jab && fight.Fighter.Phase == MovePhase.Recovery, 20, "jab recovery");
            await Tap(InputActions.FightCross);
            await Hold(90);
            Input.ActionRelease(InputActions.FightBody);
            runs.Add(trace);
            contactLists.Add(string.Join(",", contactsSeen));
        }

        Expect(runs[0].Count == runs[1].Count && runs[0].Count > 200, "the two body-key runs differ in length");
        for (var i = 0; i < runs[0].Count; i++)
        {
            Expect(runs[0][i].Rules == runs[1][i].Rules, $"the body key changed a rule at sample {i}: '{runs[0][i].Rules}' vs '{runs[1][i].Rules}'");
            for (var k = 0; k < runs[0][i].Camera.Length; k++)
            {
                // The smoke steps the camera by physics frames (FightCamera.PhysicsDriven, issue #31), so two live runs agree to float noise; the contacts it listens to are compared exactly below.
                Expect(Math.Abs(runs[0][i].Camera[k] - runs[1][i].Camera[k]) < 1e-3f, $"the body key moved the camera at sample {i}");
            }
        }

        Expect(contactLists[0] == contactLists[1] && contactLists[0].Length > 0, $"the contacts the camera listens to differ: {contactLists[0]} vs {contactLists[1]}");
        _contactChecks += runs[0].Count;
    }

    /// <summary>AC15, short head miss: Anvil's head punch at a gap between the head reach and the reach reaches up and stops short; with L held it lands on the torso.</summary>
    private async Task ShortHeadMiss(HitReactionTuning tuning)
    {
        var moves = GameSession.Moves;
        var roster = GameSession.Roster;
        var ghost = roster.FindOrFirst("ghost");
        var surface = BodySurface.Build(roster.Body, ghost.Look, roster.BaseHeight, roster.BaseWidth);
        foreach (var (action, state, side) in new[] { (InputActions.FightJab, FighterState.Jab, "GloveL"), (InputActions.FightCross, FighterState.Cross, "GloveR") })
        {
            foreach (var body in new[] { false, true })
            {
                var (player, opponent, fight, controller) = await Fresh("anvil", "ghost", Stance.Orthodox, look: true, footwork: false);
                var limit = fight.HeadReachLimit(state);
                var reach = moves.Get(state).ReachM;
                Expect(limit < reach - 0.05, $"anvil on ghost {state}: the head reach {limit:0.00} is not below the reach {reach:0.00}");
                var gap = (limit + reach) * 0.5;
                await WalkToGap(fight, gap);
                ContactImpact? impact = null;
                var contacts = 0;
                fight.ImpactLanded += i => impact = i;
                fight.ContactLanded += _ => contacts++;
                var glove = player.GetNode<MeshInstance3D>(side);
                var worstShort = double.MaxValue;
                var worstInside = double.MinValue;
                var stretchSeen = 0f;
                if (body)
                {
                    Input.ActionPress(InputActions.FightBody);
                }

                await Tap(action);
                for (var i = 0; i < 50; i++)
                {
                    await NextFrame();
                    if (!body)
                    {
                        Expect(fight.Fighter.PunchInReach || fight.Fighter.State == FighterState.Idle, "a short head miss is not in reach");
                        Expect(!fight.Fighter.PunchWillLand && !fight.ContactLabel.Visible, $"{state}: a short head miss counts as a hit");
                    }

                    var depth = surface.DeepestDepth(glove.GlobalPosition.Y, controller.Struck);
                    if (!double.IsNaN(depth))
                    {
                        var shortBy = (opponent.Position.X - (float)depth) - FrontX(glove);
                        worstInside = Math.Max(worstInside, -shortBy);
                        if (fight.Fighter.Phase == MovePhase.Active)
                        {
                            worstShort = Math.Min(worstShort, shortBy);
                        }
                    }

                    stretchSeen = Math.Max(stretchSeen, player.GetNode<Node3D>("UpperArm" + side[5]).Transform.Basis.Y.Length());
                }

                Input.ActionRelease(InputActions.FightBody);
                if (body)
                {
                    Expect(impact is { Part: StruckPart.Torso } && contacts == 1, $"{state}: the body punch at the short-miss gap did not land on the torso");
                }
                else
                {
                    Expect(impact is null && contacts == 0, $"{state}: a short head miss raised a hit");
                    Expect(worstShort > tuning.Contact.TouchToleranceM, $"{state}: the short miss glove front is only {worstShort:0.000} m from the head");
                    Expect(stretchSeen >= 1f + (float)tuning.Contact.MaxArmStretch - 0.01f, $"{state}: the arm is not at the stretch cap ({stretchSeen:0.000})");
                }

                Expect(worstInside <= tuning.Contact.PenetrationToleranceM + 0.01, $"{state}: the glove went {worstInside:0.000} m inside the body");
                _contactChecks++;
            }
        }
    }

    /// <summary>AC16: a one-two aimed head then body (and body then head) goes where each punch was aimed, in both stances, and the reaction stacks.</summary>
    private async Task MixedOneTwo(HitReactionTuning tuning)
    {
        var moves = GameSession.Moves;
        var roster = GameSession.Roster;
        var surface = BodySurface.Build(roster.Body, roster.FindOrFirst("anvil").Look, roster.BaseHeight, roster.BaseWidth);
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            foreach (var (jabBody, crossBody) in new[] { (false, true), (true, false), (false, false) })
            {
                var (player, opponent, fight, controller) = await Fresh("anvil", "anvil", stance, look: true, footwork: false);
                var gripJab = StanceRules.PunchSide(FighterState.Jab, stance) == BodySide.Left ? "GloveL" : "GloveR";
                var gripCross = StanceRules.PunchSide(FighterState.Cross, stance) == BodySide.Left ? "GloveL" : "GloveR";
                var impacts = new List<ContactImpact>();
                var ends = new List<(float Y, float Front)>();
                fight.ImpactLanded += i =>
                {
                    impacts.Add(i);
                    var g = player.GetNode<MeshInstance3D>(i.Kind == ContactKind.Jab ? gripJab : gripCross);
                    ends.Add((g.GlobalPosition.Y, FrontX(g)));
                };
                await WalkToGap(fight, moves.MinSeparationM + tuning.Aim.MinHeadWindowM);
                var who = $"{stance} one-two {(jabBody ? "body" : "head")} then {(crossBody ? "body" : "head")}";
                if (jabBody)
                {
                    Input.ActionPress(InputActions.FightBody);
                }

                await Tap(InputActions.FightJab);
                await WaitUntil(() => fight.Fighter.State == FighterState.Jab && fight.Fighter.Phase == MovePhase.Recovery, 30, "jab recovery");
                if (crossBody)
                {
                    Input.ActionPress(InputActions.FightBody);
                }
                else
                {
                    Input.ActionRelease(InputActions.FightBody);
                }

                await Tap(InputActions.FightCross);
                var maxPitch = 0.0;
                for (var i = 0; i < 60; i++)
                {
                    await NextFrame();
                    maxPitch = Math.Max(maxPitch, controller.LastReaction.HeadPitchDeg);
                }

                Input.ActionRelease(InputActions.FightBody);
                Expect(impacts.Count == 2 && ends.Count == 2, $"{who}: {impacts.Count} impacts, expected 2");
                Expect(impacts[0].Part == (jabBody ? StruckPart.Torso : StruckPart.Head) && impacts[1].Part == (crossBody ? StruckPart.Torso : StruckPart.Head), $"{who}: the parts are {impacts[0].Part} then {impacts[1].Part}");
                for (var k = 0; k < 2; k++)
                {
                    var part = impacts[k].Part;
                    var (low, high) = surface.Span(part, default);
                    Expect(ends[k].Y >= low - 0.15f && ends[k].Y <= high + 0.15f, $"{who}: punch {k + 1} ended at height {ends[k].Y:0.000}, outside the {part} (span {low:0.000} to {high:0.000})");
                }

                if (!jabBody && !crossBody)
                {
                    Expect(maxPitch > tuning.Reaction.Cross.HeadPitchDeg + 0.5, $"{who}: the head pitch peaked at {maxPitch:0.0}, the reaction did not stack");
                }

                await WaitUntil(() => fight.Fighter.State == FighterState.Idle, 60, "idle after the one-two");
                _contactChecks++;
            }
        }
    }
}
