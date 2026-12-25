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
        await Timed("contact/no-rule-change", () => NoRuleChange(tuning));
        // The sweep is the most expensive part of the smoke (every pass is 4 punches at 2 gaps, real time at 60 ticks a second), so it runs on two
        // pairings that between them put each shipped build in the player's place and in the opponent's, in both stances and for both targets. The
        // pairing arithmetic itself (BodySurface, ContactPlanner, hook geometry over every pair of the shipped builds) is asserted in xUnit
        // (BodySurfaceTests, PunchContactTests, HookGeometryTests, QaPunchContactAcceptanceTests); the engine check here is that the built nodes obey it.
        foreach (var (playerId, opponentId, stance) in new[] { ("anvil", "ghost", Stance.Orthodox), ("ghost", "anvil", Stance.Southpaw) })
        {
            await Timed($"contact/landed {playerId}-{opponentId} {stance} head", () => LandedPunches(playerId, opponentId, stance, tuning, body: false));
            await Timed($"contact/landed {playerId}-{opponentId} {stance} body", () => LandedPunches(playerId, opponentId, stance, tuning, body: true));
        }

        await Timed("contact/missed", MissedPunchUnchanged);
        await Timed("contact/body-key", () => BodyKeyNoRuleChange(tuning));
        await Timed("contact/short-head-miss", () => ShortHeadMiss(tuning));
        await Timed("contact/mixed-one-two", () => MixedOneTwo(tuning));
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

    /// <summary>The front point of a glove node (centre plus half its length along its own axis), in world X.</summary>
    private static float FrontX(MeshInstance3D glove)
    {
        var half = ((SphereMesh)glove.Mesh).Radius * glove.Transform.Basis.Y.Length();
        return glove.GlobalPosition.X + (glove.Transform.Basis.Y.Normalized().X * half);
    }

    /// <summary>
    /// AC13 (head-body-punches.md) for one pairing, stance and target: a jab and a cross land at the closest gap where every head punch lands
    /// (<c>minSeparationM</c> + <c>aim.minHeadWindowM</c>) and at the end of their landing range (for the head the head reach limit if below the reach).
    /// The glove stops on the target part, the reaction follows it, and on every tick the glove front stays out of every part.
    /// </summary>
    private async Task LandedPunches(string playerId, string opponentId, Stance stance, HitReactionTuning tuning, bool body)
    {
        var (player, opponent, fight, controller) = await Fresh(playerId, opponentId, stance, look: true, footwork: false);
        var roster = GameSession.Roster;
        var moves = GameSession.Moves;
        var who = $"{playerId} ({stance}) on {opponentId} ({(body ? "body" : "head")})";
        var oppDef = roster.FindOrFirst(opponentId);
        var surface = BodySurface.Build(roster.Body, oppDef.Look, roster.BaseHeight, roster.BaseWidth);
        ContactImpact? impact = null;
        fight.ImpactLanded += i => impact = i;
        var playerRest = SnapshotParts(player);
        var opponentRest = SnapshotParts(opponent);
        CheckProfile(opponent, surface, who);
        var window = moves.MinSeparationM + tuning.Aim.MinHeadWindowM;
        var targetPart = body ? StruckPart.Torso : StruckPart.Head;

        // Far gaps first (the player only walks forward). Jab and cross run at both gaps; every hook and uppercut runs at one gap, the far one for an orthodox head pass and a
        // southpaw body pass, the close one for the other two, so each kind meets both gaps over the four passes (the smoke budget: see RunFightScript).
        var runs = new List<(StringName Action, FighterState State, ContactKind Kind, double Gap)>();
        var farPass = (stance == Stance.Orthodox) != body;
        foreach (var (action, state, kind) in new[]
        {
            (InputActions.FightJab, FighterState.Jab, ContactKind.Jab), (InputActions.FightCross, FighterState.Cross, ContactKind.Cross),
            (InputActions.FightLeadHook, FighterState.LeadHook, ContactKind.LeadHook), (InputActions.FightRearHook, FighterState.RearHook, ContactKind.RearHook),
            (InputActions.FightLeadUppercut, FighterState.LeadUppercut, ContactKind.LeadUppercut), (InputActions.FightRearUppercut, FighterState.RearUppercut, ContactKind.RearUppercut),
        })
        {
            var reach = fight.Fighter.EffectiveReachM(state); // slice F3: the player's live reach (Ghost's edge is a few cm past the base reach)
            var end = body ? reach : Math.Min(reach, fight.HeadReachLimit(state));
            var straight = state is FighterState.Jab or FighterState.Cross;
            if (straight || farPass)
            {
                runs.Add((action, state, kind, end - 0.02));
            }

            if (straight || !farPass)
            {
                runs.Add((action, state, kind, window));
            }
        }

        runs.Sort((a, b) => b.Gap.CompareTo(a.Gap));
        foreach (var (action, state, kind, gap) in runs)
        {
            impact = null;
            await WalkToGap(fight, gap);
            var head = opponent.GetNode<Node3D>("Head");
            var before = head.Transform;
            var side = StanceRules.PunchSide(state, stance) == BodySide.Left ? "GloveL" : "GloveR";
            var glove = player.GetNode<MeshInstance3D>(side);
            var gloveRest = playerRest[side].Basis.Y.Length();
            var peak = kind == ContactKind.Jab ? tuning.Reaction.Jab : kind == ContactKind.Cross ? tuning.Reaction.Cross : kind is ContactKind.LeadUppercut or ContactKind.RearUppercut ? tuning.Reaction.Uppercut : tuning.Reaction.Hook;
            var uppercut = kind is ContactKind.LeadUppercut or ContactKind.RearUppercut;
            var gloveRestY = glove.GlobalPosition.Y;
            var lowestStartupY = float.MaxValue;
            if (body)
            {
                Input.ActionPress(InputActions.FightBody);
            }

            await Tap(action);
            var contactFrame = -1;
            var frame = 0;
            for (; frame < 70; frame++)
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

                // AC38: the uppercut glove sinks below its Idle height in Startup.
                if (uppercut && fight.Fighter.State == state && fight.Fighter.Phase == MovePhase.Startup)
                {
                    lowestStartupY = Math.Min(lowestStartupY, glove.GlobalPosition.Y);
                }

                // AC13 (last clause): never inside the head, neck or torso by more than the penetration tolerance + 1 cm, on every tick.
                var surfaceDepth = surface.DeepestDepth(glove.GlobalPosition.Y, controller.Struck);
                if (!double.IsNaN(surfaceDepth))
                {
                    var insideNow = FrontX(glove) - (opponent.Position.X - (float)surfaceDepth);
                    Expect(insideNow <= tuning.Contact.PenetrationToleranceM + 0.01, $"{who} {kind} gap {gap:0.00}: the glove front is {insideNow:0.000} m inside the body at frame {frame}");
                }

                if (impact is not null && contactFrame < 0)
                {
                    contactFrame = frame;
                    var plan = fight.LastPlan ?? throw new InvalidOperationException("no plan at the contact tick");
                    var depth = surface.Depth(targetPart, glove.GlobalPosition.Y, default);
                    var (spanLow, spanHigh) = surface.Span(targetPart, default);
                    var error = FrontX(glove) - (opponent.Position.X - (float)depth);
                    var shortAllowed = (body ? tuning.Contact.TouchToleranceM : tuning.Aim.MaxShortfallM) + 0.01;
                    Expect(error <= tuning.Contact.PenetrationToleranceM + 0.01, $"{who} {kind}: the glove front is {error:0.000} m inside the surface");
                    Expect(-error <= shortAllowed && !(plan.Capped && body), $"{who} {kind} gap {gap:0.00}: the glove front is {-error:0.000} m short of the {targetPart}");
                    Expect(glove.GlobalPosition.Y >= spanLow - 0.01 && glove.GlobalPosition.Y <= spanHigh + 0.01, $"{who} {kind}: the glove centre is outside the {targetPart} height span");
                    Expect(impact.Value.Part == targetPart && impact.Value.Kind == kind, $"{who} {kind}: the reaction got {impact.Value.Part}, expected {targetPart}");
                    Expect(fight.ContactLabel.Visible && fight.ContactLabel.Text == ContactText(kind), $"{who} {kind}: the Contact text reads {fight.ContactLabel.Text}");
                    Expect(!(uppercut && !body) || glove.GlobalPosition.Y <= spanLow + (0.5f * (spanHigh - spanLow)) + 0.01, $"{who} {kind}: the uppercut did not land on the chin area");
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
                        Expect(Math.Abs(controller.LastReaction.HeadPitchDeg - (peak.HeadPitchDeg * share)) < 1e-4, $"{who} {kind}: the head pitch is {controller.LastReaction.HeadPitchDeg}, not at its peak");
                        Expect(Math.Abs(controller.LastReaction.TorsoPitchDeg - peak.TorsoPitchDeg) < 1e-4 && Math.Abs(controller.LastReaction.RockBackH - peak.RockBackH) < 1e-6, $"{who} {kind}: torso pitch or rock back is not at its (unscaled) peak");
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

            Expect(contactFrame >= 0, $"{who} {kind} gap {gap:0.00}: no contact");
            Expect(!uppercut || lowestStartupY < gloveRestY - 0.005f, $"{who} {kind}: the glove never sank below its Idle height in Startup ({lowestStartupY:0.000} vs {gloveRestY:0.000})");
            Input.ActionRelease(InputActions.FightBody);
            // The whole reaction (attack, hold, return and a margin) must have run after the contact tick; the frames already spent since then count.
            await Frames(Math.Max(0, peak.AttackFrames + peak.HoldFrames + peak.ReturnFrames + 8 - (frame - contactFrame)));
            var now = SnapshotParts(opponent);
            foreach (var (name, transform) in opponentRest)
            {
                Expect((now[name].Origin - transform.Origin).Length() < 1e-4f && now[name].Basis.IsEqualApprox(transform.Basis), $"{who} {kind}: the opponent's {name} did not return to its guard pose");
            }

            ExpectPoseAtRest(player, playerRest, $"{who} after the {kind} (squash and lean gone)");
        }

        // The reaction never moves the root.
        Expect(opponent.Position.IsEqualApprox(new Vector3((float)roster.OpponentX, 0f, 0f)), $"{who}: the opponent's root moved");
    }

    private static string ContactText(ContactKind kind) => kind switch
    {
        ContactKind.Jab => "Contact: Jab",
        ContactKind.Cross => "Contact: Cross",
        ContactKind.LeadHook => "Contact: Lead Hook",
        ContactKind.RearHook => "Contact: Rear Hook",
        ContactKind.LeadUppercut => "Contact: Lead Uppercut",
        _ => "Contact: Rear Uppercut",
    };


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
