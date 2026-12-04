using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The landed-punch part of the smoke test (issue #21, docs/specs/punch-contact.md AC11 to AC16). The maths is covered by the xUnit tests; here the
/// real engine checks that the built meshes match the Core surface profile, that the glove nodes stop on the struck body, that the limbs keep their
/// length, that the struck boxer reacts and recovers, and that the whole look (switch off) changes no rule and no missed punch.
/// </summary>
public partial class Smoke
{
    private int _contactChecks;

    private async Task ContactScript()
    {
        var tuning = GameSession.HitReaction;
        await NoRuleChange(tuning);
        foreach (var playerId in new[] { "anvil", "ghost" })
        {
            foreach (var opponentId in new[] { "anvil", "ghost" })
            {
                foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                {
                    await LandedPunches(playerId, opponentId, stance, tuning, body: false);
                    await LandedPunches(playerId, opponentId, stance, tuning, body: true);
                }
            }
        }

        await MissedPunchUnchanged();
        GD.Print($"SMOKE: contact ok ({_contactChecks} checks)");
    }

    private async Task<(Node3D Player, Node3D Opponent, FightController Fight, OpponentController Controller)> Fresh(string playerId, string opponentId, Stance stance, bool look, bool footwork)
    {
        GameSession.PlayerId = playerId;
        GameSession.OpponentId = opponentId;
        await ReloadMain(stance, Stance.Orthodox);
        HitReactionSwitch.Enabled = look;
        FootworkSwitch.Enabled = footwork;
        var main = _main ?? throw new InvalidOperationException("no Main");
        return (main.GetNode<Node3D>("PlayerFighter"), main.GetNode<Node3D>("OpponentFighter"), main.GetNode<FightController>("Fight"), main.GetNode<OpponentController>("OpponentFootwork"));
    }

    private async Task WalkToGap(FightController fight, double gap)
    {
        Input.ActionPress(InputActions.FightForward);
        await WaitUntil(() => fight.Fighter.OpponentX - fight.Fighter.X <= gap, 400, "walking to the gap");
        Input.ActionRelease(InputActions.FightForward);
        await Frames(2);
    }

    /// <summary>AC11 / AC13: the same input with the look on and off gives identical rules, root and footwork; the opponent stays in frame and in place.</summary>
    private async Task NoRuleChange(HitReactionTuning tuning)
    {
        var runs = new List<List<string>>();
        foreach (var look in new[] { true, false })
        {
            var (player, opponent, fight, controller) = await Fresh("anvil", "ghost", Stance.Orthodox, look, footwork: true);
            var camera = _main!.GetNode<FightCamera>("Camera");
            await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro");
            await WaitUntil(() => controller.LastFootworkTick % 36 == 0, 40, "a whole bounce period");
            var start = opponent.Position;
            var trace = new List<string>();
            var waist = opponent.GetNode<Node3D>("Waistband");
            void Record()
            {
                var f = fight.Fighter;
                trace.Add($"{f.X:0.000000}|{f.State}|{f.Phase}|{f.PhaseFrame}|{f.Contact}|{fight.ContactLabel.Visible}|{controller.LastFootworkTick}|{waist.Position}|{opponent.GetNode<Node3D>("FootL").Position}|{opponent.GetNode<Node3D>("FootR").Position}|{opponent.Position}");
                if (look)
                {
                    ExpectHeadsInFrame(_main, camera, "landed punches");
                    Expect(opponent.Position.IsEqualApprox(start) && (opponent.Position - start).Length() < 1e-6f, "the opponent's root moved");
                }
            }

            async Task Hold(int frames)
            {
                for (var i = 0; i < frames; i++)
                {
                    await NextFrame();
                    Record();
                }
            }

            await WalkToGap(fight, 0.9);
            await Tap(InputActions.FightJab);
            await Hold(30);
            await Tap(InputActions.FightCross);
            await Hold(36);
            await Tap(InputActions.FightJab);
            await WaitUntil(() => fight.Fighter.State == FighterState.Jab && fight.Fighter.Phase == MovePhase.Recovery, 20, "jab recovery");
            await Tap(InputActions.FightCross);
            await Hold(60);
            Input.ActionPress(InputActions.FightBack);
            await Hold(40);
            Input.ActionRelease(InputActions.FightBack);
            await Tap(InputActions.FightJab);
            await Hold(30);
            Input.ActionPress(InputActions.FightGuard);
            await Hold(20);
            Input.ActionRelease(InputActions.FightGuard);
            await Tap(InputActions.FightSlipLeft);
            await Hold(40);
            runs.Add(trace);
        }

        Expect(runs[0].Count == runs[1].Count && runs[0].Count > 200, "the two runs differ in length");
        for (var i = 0; i < runs[0].Count; i++)
        {
            Expect(runs[0][i] == runs[1][i], $"the hit look changed the fight at sample {i}: on '{runs[0][i]}' off '{runs[1][i]}'");
        }

        _contactChecks += runs[0].Count;
        HitReactionSwitch.Enabled = true;
    }

    /// <summary>AC3 / AC14 / AC15 / AC16 for one pairing and stance: a landed jab at the jab's reach, then a landed cross close in.</summary>
    private async Task LandedPunches(string playerId, string opponentId, Stance stance, HitReactionTuning tuning, bool body)
    {
        var (player, opponent, fight, controller) = await Fresh(playerId, opponentId, stance, look: true, footwork: false);
        var roster = GameSession.Roster;
        var moves = GameSession.Moves;
        var who = $"{playerId} ({stance}) on {opponentId} ({(body ? "body" : "head")})";
        var oppDef = roster.FindOrFirst(opponentId);
        var surface = BodySurface.Build(roster.Body, oppDef.Look, roster.BaseHeight, roster.BaseWidth);
        var height = (float)(roster.BaseHeight * oppDef.Look.HeightScale);
        ContactImpact? impact = null;
        fight.ImpactLanded += i => impact = i;
        var playerRest = SnapshotParts(player);
        var opponentRest = SnapshotParts(opponent);
        CheckProfile(opponent, surface, who);

        foreach (var (action, state, kind, gap) in new[]
        {
            (InputActions.FightJab, FighterState.Jab, ContactKind.Jab, moves.Get(FighterState.Jab).ReachM - 0.02),
            (InputActions.FightCross, FighterState.Cross, ContactKind.Cross, moves.MinSeparationM + 0.1),
        })
        {
            impact = null;
            await WalkToGap(fight, gap);
            var head = opponent.GetNode<Node3D>("Head");
            var before = head.Transform;
            var side = StanceRules.PunchSide(state, stance) == BodySide.Left ? "GloveL" : "GloveR";
            var glove = player.GetNode<MeshInstance3D>(side);
            var gloveRest = playerRest[side].Basis.Y.Length();
            var peak = kind == ContactKind.Jab ? tuning.Reaction.Jab : tuning.Reaction.Cross;
            if (body)
            {
                Input.ActionPress(InputActions.FightBody);
            }

            await Tap(action);
            var contactFrame = -1;
            var frame = 0;
            for (; frame < 60; frame++)
            {
                await NextFrame();
                var limbOk = true;
                foreach (var limb in new[] { "UpperArm", "Forearm" })
                {
                    var l = player.GetNode<Node3D>(limb + side[5]);
                    limbOk &= l.Transform.Basis.Y.Length() <= 1f + (float)tuning.Contact.MaxArmStretch + 1e-4f;
                }

                Expect(limbOk, $"{who} {kind}: a limb stretched past maxArmStretch");
                var stretch = player.GetNode<Node3D>("UpperArm" + side[5]).Transform.Basis.Y.Length();
                Expect(Math.Abs(player.GetNode<Node3D>("Forearm" + side[5]).Transform.Basis.Y.Length() - stretch) < 1e-4f, $"{who} {kind}: the two limbs stretch by different amounts");
                if (impact is not null && contactFrame < 0)
                {
                    contactFrame = frame;
                    var plan = fight.LastPlan ?? throw new InvalidOperationException("no plan at the contact tick");
                    var half = ((SphereMesh)glove.Mesh).Radius * glove.Transform.Basis.Y.Length();
                    var frontX = glove.GlobalPosition.X + (glove.Transform.Basis.Y.Normalized().X * half);
                    var targetPart = body ? StruckPart.Torso : StruckPart.Head;
                    var depth = surface.Depth(targetPart, glove.GlobalPosition.Y, default);
                    var (spanLow, spanHigh) = surface.Span(targetPart, default);
                    var error = frontX - (opponent.Position.X - (float)depth);
                    Expect(error <= tuning.Contact.PenetrationToleranceM + 0.01, $"{who} {kind}: the glove front is {error:0.000} m inside the surface");
                    Expect(plan.Capped || Math.Abs(error) <= tuning.Contact.TouchToleranceM + 0.01, $"{who} {kind}: the glove front is {error:0.000} m from the surface");
                    Expect(glove.GlobalPosition.Y >= spanLow - 0.01 && glove.GlobalPosition.Y <= spanHigh + 0.01, $"{who} {kind}: the glove centre is outside the {targetPart} height span");
                    Expect(impact.Value.Part == targetPart && impact.Value.Kind == kind, $"{who} {kind}: the reaction got {impact.Value.Part}, expected {targetPart}");
                }

                if (contactFrame >= 0)
                {
                    var k = frame - contactFrame;
                    if (k == 1)
                    {
                        Expect(!head.Transform.IsEqualApprox(before), $"{who} {kind}: the head did not move the tick after the contact");
                        Expect(glove.Transform.Basis.Y.Length() < gloveRest - 1e-4f, $"{who} {kind}: the glove is not squashed after the contact");
                    }

                    if (k == peak.AttackFrames)
                    {
                        var share = impact!.Value.Part == StruckPart.Torso ? tuning.Reaction.BodyHitHeadShare : 1.0;
                        Expect(Math.Abs(controller.LastReaction.HeadPitchDeg - (peak.HeadPitchDeg * share)) < 1e-6, $"{who} {kind}: the head pitch is {controller.LastReaction.HeadPitchDeg}, not at its peak");
                        var away = (head.Position.X - before.Origin.X) * controller.LastReaction.AwayX;
                        Expect(away > 0.005f && away < (float)tuning.Reaction.MaxHeadDisplacementM + 0.05f, $"{who} {kind}: the head moved back {away:0.000} m at its peak");
                        Expect(opponent.Position.X == (float)roster.OpponentX && controller.Struck.OffsetY == 0, $"{who} {kind}: the opponent's root or height changed");
                    }
                }

                _contactChecks++;
                if (fight.Fighter.State == FighterState.Idle && contactFrame >= 0)
                {
                    break;
                }
            }

            Expect(contactFrame >= 0, $"{who} {kind}: no contact");
            Input.ActionRelease(InputActions.FightBody);
            await Frames(peak.AttackFrames + peak.HoldFrames + peak.ReturnFrames + 8);
            var now = SnapshotParts(opponent);
            foreach (var (name, transform) in opponentRest)
            {
                Expect((now[name].Origin - transform.Origin).Length() < 1e-4f && now[name].Basis.IsEqualApprox(transform.Basis), $"{who} {kind}: the opponent's {name} did not return to its guard pose");
            }

            ExpectPoseAtRest(player, playerRest, $"{who} after the {kind} (squash and lean gone)");
        }

        // AC14 cross-check at the profile level: the reaction never moves the root.
        Expect(opponent.Position.IsEqualApprox(new Vector3((float)roster.OpponentX, 0f, 0f)), $"{who}: the opponent's root moved");
        Expect(height > 0f, "height");
    }

    /// <summary>AC3: the Core profile agrees with the built head, neck and torso meshes within 1 cm (and the waist pivot with the waistband).</summary>
    private static void CheckProfile(Node3D opponent, BodySurface surface, string who)
    {
        var head = opponent.GetNode<MeshInstance3D>("Head");
        var headMesh = (SphereMesh)head.Mesh;
        Expect(Math.Abs(surface.Depth(StruckPart.Head, head.Position.Y, default) - (headMesh.Radius * head.Scale.X)) < 0.01, $"{who}: head depth differs from the built head");
        var neck = opponent.GetNode<MeshInstance3D>("Neck");
        var neckMesh = (CylinderMesh)neck.Mesh;
        Expect(Math.Abs(surface.Depth(StruckPart.Neck, neck.Position.Y + (neckMesh.Height * 0.5f) - 0.002f, default) - neckMesh.TopRadius) < 0.01, $"{who}: neck depth differs from the built neck");
        var torso = opponent.GetNode<MeshInstance3D>("Torso");
        var torsoMesh = (CylinderMesh)torso.Mesh;
        Expect(Math.Abs(surface.Depth(StruckPart.Torso, torso.Position.Y + (torsoMesh.Height * 0.5f) - 0.002f, default) - (torsoMesh.TopRadius * torso.Scale.X)) < 0.01, $"{who}: torso top depth differs from the built torso");
        Expect(Math.Abs(surface.Depth(StruckPart.Torso, torso.Position.Y - (torsoMesh.Height * 0.5f) + 0.002f, default) - (torsoMesh.BottomRadius * torso.Scale.X)) < 0.01, $"{who}: torso bottom depth differs from the built torso");
        Expect(Math.Abs(surface.WaistY - opponent.GetNode<Node3D>("Waistband").Position.Y) < 0.001, $"{who}: the waist pivot differs from the built waistband");
    }

    /// <summary>
    /// AC15 (docs/specs/head-body-punches.md): a punch out of reach shows no contact text; with the look on the glove ends higher for the head target
    /// than for the body target; with the look off every node equals the run with the body key never held.
    /// </summary>
    private async Task MissedPunchUnchanged()
    {
        var endHeight = new Dictionary<bool, float>();
        var offTrace = new Dictionary<bool, List<string>>();
        foreach (var look in new[] { true, false })
        {
            foreach (var body in new[] { false, true })
            {
                var (player, opponent, fight, _) = await Fresh("anvil", "ghost", Stance.Orthodox, look, footwork: false);
                var trace = new List<string>();
                foreach (var action in new[] { InputActions.FightJab, InputActions.FightCross })
                {
                    if (body)
                    {
                        Input.ActionPress(InputActions.FightBody);
                    }

                    await Tap(action);
                    var peak = 0f;
                    for (var i = 0; i < 40; i++)
                    {
                        await NextFrame();
                        Expect(!fight.ContactLabel.Visible, "a Contact label showed for a missed punch");
                        peak = Math.Max(peak, player.GetNode<Node3D>(action == InputActions.FightJab ? "GloveL" : "GloveR").Position.Y);
                        foreach (var root in new[] { player, opponent })
                        {
                            foreach (var child in root.GetChildren())
                            {
                                if (child is Node3D node)
                                {
                                    trace.Add($"{node.Name}|{node.Transform.Origin}|{node.Transform.Basis}");
                                }
                            }
                        }
                    }

                    Input.ActionRelease(InputActions.FightBody);
                    if (action == InputActions.FightJab && look)
                    {
                        endHeight[body] = peak;
                    }
                }

                if (!look)
                {
                    offTrace[body] = trace;
                }

                _contactChecks += trace.Count;
            }
        }

        Expect(endHeight[false] > endHeight[true] + 0.02f, $"a missed head jab does not go higher ({endHeight[false]:0.000}) than a missed body jab ({endHeight[true]:0.000})");
        Expect(offTrace[false].Count == offTrace[true].Count, "the missed-punch runs differ in length");
        for (var i = 0; i < offTrace[false].Count; i++)
        {
            Expect(offTrace[false][i] == offTrace[true][i], $"with the look off the body key changed a node: '{offTrace[false][i]}' vs '{offTrace[true][i]}'");
        }

        HitReactionSwitch.Enabled = true;
    }
}
