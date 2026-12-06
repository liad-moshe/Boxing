using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The guard-opening and impact-puff part of the smoke test (issue #22, docs/specs/guard-open-impact-puff.md AC8, AC9 and AC13 to AC15). The maths is
/// covered by the xUnit tests (AC1 to AC7, AC10 to AC12); here the real engine checks the nodes: the struck arms move on the punch's startup tick 1, the
/// punching glove stays out of the struck gloves, the one-two keeps the guard open, the arms return to their no-hit pose, the extras change nothing
/// else, and the puff appears once per landed punch, nowhere else, and frees itself.
/// </summary>
public partial class Smoke
{
    private static readonly string[] OpenArmParts = { "UpperArmL", "UpperArmR", "ForearmL", "ForearmR", "GloveL", "GloveR" };

    private int _guardChecks;

    private async Task GuardScript(HitReactionTuning tuning)
    {
        var started = Time.GetTicksMsec();
        ImpactExtrasSwitch.Enabled = true;
        foreach (var (playerId, opponentId) in new[] { ("anvil", "ghost"), ("ghost", "anvil") })
        {
            foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
            {
                await GuardAndPuff(playerId, opponentId, stance, tuning);
            }
        }

        await NoGuardOrPuff();
        await ExtrasSwitchNoChange();
        ImpactExtrasSwitch.Enabled = true;
        HitReactionSwitch.Enabled = true;
        GD.Print($"SMOKE: guard and puff ok ({_guardChecks} checks, {(Time.GetTicksMsec() - started) / 1000.0:0.0} s)");
    }

    /// <summary>The opponent's arm nodes in the torso's frame: the upper body carries the arms, so this is the same at every tick of the idle bounce and the reaction unless the guard opens.</summary>
    private static Dictionary<string, Transform3D> ArmsInTorso(Node3D root)
    {
        var inverse = root.GetNode<Node3D>("Torso").Transform.AffineInverse();
        return OpenArmParts.ToDictionary(name => name, name => inverse * root.GetNode<Node3D>(name).Transform);
    }

    private static float ArmMove(Dictionary<string, Transform3D> a, Dictionary<string, Transform3D> b) =>
        OpenArmParts.Max(n => (a[n].Origin - b[n].Origin).Length() + (a[n].Basis.X - b[n].Basis.X).Length() + (a[n].Basis.Y - b[n].Basis.Y).Length() + (a[n].Basis.Z - b[n].Basis.Z).Length());

    private int PuffCount() => _main!.GetChildren().Count(c => c is ImpactPuffNode p && !p.IsQueuedForDeletion());

    private static Vector3 FrontPoint(MeshInstance3D glove)
    {
        var axis = glove.GlobalTransform.Basis.Y;
        return glove.GlobalPosition + (axis.Normalized() * (((SphereMesh)glove.Mesh).Radius * axis.Length()));
    }

    /// <summary>The overlap of the player's glove with the opponent's gloves, read from the nodes: the largest of (sum of built radii - distance, 0).</summary>
    private static float NodeOverlap(MeshInstance3D punching, Node3D opponent) =>
        new[] { "GloveL", "GloveR" }.Max(n =>
        {
            var other = opponent.GetNode<MeshInstance3D>(n);
            return Math.Max(0f, ((SphereMesh)punching.Mesh).Radius + ((SphereMesh)other.Mesh).Radius - punching.GlobalPosition.DistanceTo(other.GlobalPosition));
        });

    /// <summary>AC8 and AC13 to AC15 (landing punches) for one pairing and stance: jab, cross and one-twos at the closest head-landing gap and at the end of the landing range.</summary>
    private async Task GuardAndPuff(string playerId, string opponentId, Stance stance, HitReactionTuning tuning)
    {
        var (player, opponent, fight, controller) = await Fresh(playerId, opponentId, stance, look: true, footwork: true);
        var moves = GameSession.Moves;
        var camera = _main!.GetNode<FightCamera>("Camera");
        await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro");
        await WaitUntil(() => controller.LastFootworkTick % 36 == 0, 40, "a whole bounce period");
        var rest = ArmsInTorso(opponent);
        var restLength = SnapshotParts(opponent).ToDictionary(p => p.Key, p => p.Value.Basis.Y.Length());
        var g = tuning.GuardOpen;
        var (jabAction, crossAction) = (InputActions.FightJab, InputActions.FightCross);
        var sequences = new (string Name, (StringName Action, bool Body)[] Punches)[]
        {
            ("jab head", new[] { (jabAction, false) }),
            ("cross body", new[] { (crossAction, true) }),
            ("one-two head-head", new[] { (jabAction, false), (crossAction, false) }),
            ("one-two head-body", new[] { (jabAction, false), (crossAction, true) }),
            ("one-two body-head", new[] { (jabAction, true), (crossAction, false) }),
        };
        var window = moves.MinSeparationM + tuning.Aim.MinHeadWindowM;
        var limit = Math.Min(fight.HeadReachLimit(FighterState.Jab), fight.HeadReachLimit(FighterState.Cross)) - 0.04;
        var checkedMaterial = false;
        foreach (var gap in new[] { limit, window })
        {
            foreach (var (name, punches) in sequences)
            {
                // The far gap only needs the single punches; the one-twos run at the closest gap.
                if (gap == limit && punches.Length > 1)
                {
                    continue;
                }

                await WalkToGap(fight, gap);
                var who = $"{playerId} ({stance}) on {opponentId}, {name} at gap {gap:0.00}";
                var gloveL = player.GetNode<MeshInstance3D>("GloveL");
                var gloveR = player.GetNode<MeshInstance3D>("GloveR");
                var restOverlap = new Dictionary<BodySide, float> { [BodySide.Left] = NodeOverlap(gloveL, opponent), [BodySide.Right] = NodeOverlap(gloveR, opponent) };
                var f = fight.Fighter;
                var contacts = 0;
                var lastContactFrame = -1;
                var frame = 0;
                var fullySeen = false;
                ImpactPuffNode? puff = null;
                var puffStart = Vector3.Zero;
                var puffSize = tuning.Puff.Jab;
                var equalTargets = punches.Length == 2 && punches[0].Body == punches[1].Body;
                var closest = new Dictionary<BodySide, float>();

                void Read()
                {
                    frame++;
                    var isPunch = f.State is FighterState.Jab or FighterState.Cross;
                    var arms = ArmsInTorso(opponent);
                    foreach (var part in new[] { "UpperArmL", "UpperArmR", "ForearmL", "ForearmR" })
                    {
                        Expect(Math.Abs(opponent.GetNode<Node3D>(part).Transform.Basis.Y.Length() - restLength[part]) < 1e-4f, $"{who}: {part} changed length");
                    }

                    var side = isPunch ? StanceRules.PunchSide(f.State, stance) : BodySide.Left;
                    if (isPunch && f.Phase == MovePhase.Startup && f.PhaseFrame == 1)
                    {
                        Expect(f.PunchWillLand && ArmMove(arms, rest) > 0.002f, $"{who}: the opponent's arms had not moved on startup tick 1 (move {ArmMove(arms, rest):0.0000})");
                    }

                    if (isPunch && (f.Phase != MovePhase.Startup || f.PhaseFrame >= g.Timing(f.State == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross).AttackFrames))
                    {
                        var overlap = NodeOverlap(player.GetNode<MeshInstance3D>(side == BodySide.Left ? "GloveL" : "GloveR"), opponent);
                        closest[side] = Math.Max(closest.GetValueOrDefault(side), overlap);
                        Expect(overlap <= restOverlap[side] + (float)g.ClearToleranceM + 0.01f, $"{who}: the punching glove overlaps a struck glove by {overlap * 1000f:0.0} mm, resting overlap {restOverlap[side] * 1000f:0.0} mm");
                    }

                    if (equalTargets)
                    {
                        var (head, body) = controller.GuardAmounts;
                        var amount = punches[0].Body ? body : head;
                        fullySeen |= amount >= 1 - 1e-9;
                        Expect(!(fullySeen && isPunch && amount < 1 - 1e-9), $"{who}: the guard closed ({amount:0.000}) between the two hits");
                    }

                    if (f.Contact != ContactKind.None)
                    {
                        contacts++;
                        lastContactFrame = frame;
                        puff = _main!.GetChildren().OfType<ImpactPuffNode>().FirstOrDefault(p => !p.IsQueuedForDeletion());
                        Expect(puff is not null && PuffCount() == 1, $"{who}: no single ImpactPuff on the contact tick");
                        var glove = player.GetNode<MeshInstance3D>(side == BodySide.Left ? "GloveL" : "GloveR");
                        puffStart = puff!.GlobalPosition;
                        puffSize = tuning.Puff.Size(f.Contact);
                        Expect(puffStart.DistanceTo(FrontPoint(glove)) < 0.01f, $"{who}: the puff is {puffStart.DistanceTo(FrontPoint(glove)):0.000} m from the glove front");
                        var gloveRadius = ((SphereMesh)glove.Mesh).Radius;
                        Expect(Math.Abs(puff.CoreRadius - (puffSize.CoreRadiusGloveShare * gloveRadius)) < 1e-4 && Math.Abs(puff.RayLength - (puffSize.RayLengthGloveShare * gloveRadius)) < 1e-4, $"{who}: the puff size is wrong");
                        if (!checkedMaterial)
                        {
                            CheckPuffLook(puff, tuning.Puff, who);
                            checkedMaterial = true;
                        }
                    }
                    else if (puff is not null)
                    {
                        var n = frame - lastContactFrame + 1;
                        if (ImpactPuff.IsDone(puffSize, n))
                        {
                            Expect(!IsInstanceValid(puff) || puff.IsQueuedForDeletion() || !puff.IsInsideTree(), $"{who}: the puff is still there at n = {n}");
                            puff = null;
                        }
                        else
                        {
                            Expect(IsInstanceValid(puff) && Math.Abs(puff.Scale.X - ImpactPuff.Scale(puffSize, n)) < 1e-4 && puff.GlobalPosition.DistanceTo(puffStart) < 1e-5f, $"{who}: the puff scale or position is wrong at n = {n}");
                        }
                    }

                    Expect(PuffCount() <= 1, $"{who}: more than one puff");
                    _guardChecks++;
                }

                if (punches[0].Body)
                {
                    Input.ActionPress(InputActions.FightBody);
                }

                await Tap(punches[0].Action);
                Read();
                var next = 1;
                for (var i = 0; i < 200; i++)
                {
                    if (next < punches.Length && f.State == FighterState.Jab && f.Phase == MovePhase.Recovery)
                    {
                        if (punches[next].Body)
                        {
                            Input.ActionPress(InputActions.FightBody);
                        }
                        else
                        {
                            Input.ActionRelease(InputActions.FightBody);
                        }

                        await Tap(punches[next].Action);
                        next++;
                    }
                    else
                    {
                        await NextFrame();
                    }

                    Read();
                    if (next == punches.Length && f.State == FighterState.Idle)
                    {
                        break;
                    }
                }

                Input.ActionRelease(InputActions.FightBody);
                Expect(contacts == punches.Length && next == punches.Length, $"{who}: {contacts} contacts for {punches.Length} punches");

                // The guard closes, the reaction ends, and the arms are back at their no-hit pose.
                var cross = tuning.Reaction.Cross;
                await Frames(cross.AttackFrames + cross.HoldFrames + cross.ReturnFrames + 8);
                Expect(puff is null || !IsInstanceValid(puff) || puff.IsQueuedForDeletion(), $"{who}: the puff outlived its lifetime");
                Expect(PuffCount() == 0, $"{who}: a puff is left over");
                Expect(controller.GuardAmounts == (0.0, 0.0), $"{who}: the guard did not close");
                Expect(ArmMove(ArmsInTorso(opponent), rest) < 1e-4f, $"{who}: the opponent's arms did not return to their no-hit pose ({ArmMove(ArmsInTorso(opponent), rest):0.00000})");
            }
        }
    }

    /// <summary>AC15: the puff is built from code primitives (a sphere and boxes), one flat unshaded material without depth test, transparency or shadow, and no resource file.</summary>
    private static void CheckPuffLook(ImpactPuffNode puff, PuffTuning tuning, string who)
    {
        var meshes = puff.GetChildren().OfType<MeshInstance3D>().ToList();
        Expect(meshes.Count == 1 + tuning.RayCount, $"{who}: the puff has {meshes.Count} meshes, expected {1 + tuning.RayCount}");
        Expect(meshes.Count(m => m.Mesh is SphereMesh) == 1 && meshes.Count(m => m.Mesh is BoxMesh) == tuning.RayCount, $"{who}: the puff is not one sphere and {tuning.RayCount} boxes");
        var (r, gr, b) = FighterRoster.ParseHexColor(tuning.Color);
        foreach (var m in meshes)
        {
            var material = (m.Mesh as PrimitiveMesh)?.Material as StandardMaterial3D;
            Expect(material is not null && m.Mesh.ResourcePath.Length == 0 && material.ResourcePath.Length == 0, $"{who}: the puff has a resource file or no code material");
            Expect(material!.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded && material.NoDepthTest && material.Transparency == BaseMaterial3D.TransparencyEnum.Disabled && m.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off, $"{who}: the puff material is not flat, unshaded, without depth test and shadow");
            Expect(material.AlbedoTexture is null, $"{who}: the puff has a texture");
            var c = material.AlbedoColor;
            Expect(Math.Abs(c.R - r) <= 1 / 255.0 && Math.Abs(c.G - gr) <= 1 / 255.0 && Math.Abs(c.B - b) <= 1 / 255.0, $"{who}: the puff colour is {c}, expected {tuning.Color}");
        }
    }

    /// <summary>AC14 and the no-hit half of AC9: no puff and no moved arm for a far miss, a short head miss, a guard and a slip, nor with either switch off.</summary>
    private async Task NoGuardOrPuff()
    {
        var moves = GameSession.Moves;
        foreach (var (look, extras) in new[] { (true, true), (true, false), (false, true) })
        {
            var (_, opponent, fight, controller) = await Fresh("anvil", "ghost", Stance.Orthodox, look, footwork: true);
            ImpactExtrasSwitch.Enabled = extras;
            var rest = ArmsInTorso(opponent);
            var who = $"look {look}, extras {extras}";

            async Task Hold(int frames, bool armsMayMove = false)
            {
                for (var i = 0; i < frames; i++)
                {
                    await NextFrame();
                    Expect(PuffCount() == 0, $"{who}: a puff appeared");
                    Expect(armsMayMove || ArmMove(ArmsInTorso(opponent), rest) < 1e-4f && controller.GuardAmounts == (0.0, 0.0), $"{who}: the opponent's arms moved");
                    _guardChecks++;
                }
            }

            if (look && extras)
            {
                // Far miss, guard, slips, then a short head miss (between the head reach and the reach).
                await Tap(InputActions.FightJab);
                await Hold(40);
                await Tap(InputActions.FightCross);
                await Hold(40);
                Input.ActionPress(InputActions.FightGuard);
                await Hold(20);
                Input.ActionRelease(InputActions.FightGuard);
                await Hold(10);
                await Tap(InputActions.FightSlipLeft);
                await Hold(40);
                await Tap(InputActions.FightSlipRight);
                await Hold(40);
                var jabLimit = fight.HeadReachLimit(FighterState.Jab);
                await WalkToGap(fight, (jabLimit + moves.Get(FighterState.Jab).ReachM) * 0.5);
                await Tap(InputActions.FightJab);
                await Hold(50);
            }
            else
            {
                // A landing punch with one switch off: the look the switch turns off is the only thing missing.
                await WalkToGap(fight, 0.9);
                await Tap(InputActions.FightJab);
                await Hold(40, armsMayMove: look);
                await Tap(InputActions.FightCross);
                await Hold(40, armsMayMove: look);
            }
        }

        ImpactExtrasSwitch.Enabled = true;
        HitReactionSwitch.Enabled = true;
    }

    /// <summary>AC9 and the whole-fight half of AC14: the same scripted fight with the extras on and off gives identical rules, plan, reaction, camera and non-arm opponent nodes.</summary>
    private async Task ExtrasSwitchNoChange()
    {
        var runs = new List<List<(string Rules, List<float> Nodes, float[] Camera)>>();
        var contactLists = new List<string>();
        var puffsSeen = new[] { 0, 0 };
        foreach (var extras in new[] { true, false })
        {
            var (_, opponent, fight, controller) = await Fresh("anvil", "ghost", Stance.Orthodox, look: true, footwork: true);
            ImpactExtrasSwitch.Enabled = extras;
            var camera = _main!.GetNode<FightCamera>("Camera");
            await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro");
            await WaitUntil(() => controller.LastFootworkTick % 36 == 0, 40, "a whole bounce period");
            var trace = new List<(string, List<float>, float[])>();
            var contacts = new List<string>();
            var frameNo = 0;
            fight.ContactLanded += kind => contacts.Add($"{frameNo}:{kind}");
            var others = opponent.GetChildren().OfType<Node3D>().Where(n => !OpenArmParts.Contains(n.Name.ToString())).ToList();

            async Task Hold(int frames)
            {
                for (var i = 0; i < frames; i++)
                {
                    await NextFrame();
                    frameNo++;
                    var f = fight.Fighter;
                    var t = camera.GlobalTransform;
                    var nodes = new List<float>();
                    foreach (var n in others)
                    {
                        nodes.AddRange(new[] { n.Transform.Origin.X, n.Transform.Origin.Y, n.Transform.Origin.Z, n.Transform.Basis.X.X, n.Transform.Basis.X.Y, n.Transform.Basis.X.Z, n.Transform.Basis.Y.X, n.Transform.Basis.Y.Y, n.Transform.Basis.Y.Z, n.Transform.Basis.Z.X, n.Transform.Basis.Z.Y, n.Transform.Basis.Z.Z });
                    }

                    trace.Add(($"{f.X:R}|{f.State}|{f.Phase}|{f.PhaseFrame}|{f.Contact}|{f.PunchWillLand}|{fight.ContactLabel.Text}|{fight.LastPlan}|{fight.HeadReachLimit(FighterState.Jab):R}|{fight.HeadReachLimit(FighterState.Cross):R}|{controller.Struck}|{controller.LastReaction}", nodes, new[] { t.Origin.X, t.Origin.Y, t.Origin.Z, t.Basis.X.X, t.Basis.Y.Y, t.Basis.Z.Z, camera.Fov }));
                    var puffs = PuffCount();
                    Expect(puffs <= 1, "more than one puff in a scripted fight");
                    puffsSeen[extras ? 0 : 1] = Math.Max(puffsSeen[extras ? 0 : 1], puffs);
                }
            }

            await WalkToGap(fight, 0.9);
            await Tap(InputActions.FightJab);
            await Hold(30);
            await Tap(InputActions.FightCross);
            await Hold(36);
            Input.ActionPress(InputActions.FightBody);
            await Tap(InputActions.FightJab);
            await Hold(30);
            Input.ActionRelease(InputActions.FightBody);
            await Tap(InputActions.FightJab);
            await WaitUntil(() => fight.Fighter.State == FighterState.Jab && fight.Fighter.Phase == MovePhase.Recovery, 20, "jab recovery");
            await Tap(InputActions.FightCross);
            await Hold(70);
            Input.ActionPress(InputActions.FightBack);
            await Hold(30);
            Input.ActionRelease(InputActions.FightBack);
            await Tap(InputActions.FightJab);
            await Hold(50);
            Expect(PuffCount() == 0, "a puff is left at the end of the scripted fight");
            runs.Add(trace);
            contactLists.Add(string.Join(",", contacts));
        }

        Expect(runs[0].Count == runs[1].Count && runs[0].Count > 250, "the two extras runs differ in length");
        Expect(puffsSeen[0] == 1 && puffsSeen[1] == 0, $"puff counts: {puffsSeen[0]} with the extras on (expected 1), {puffsSeen[1]} off (expected 0)");
        for (var i = 0; i < runs[0].Count; i++)
        {
            Expect(runs[0][i].Rules == runs[1][i].Rules, $"the extras changed a rule at sample {i}: '{runs[0][i].Rules}' vs '{runs[1][i].Rules}'");
            Expect(runs[0][i].Nodes.Zip(runs[1][i].Nodes).All(p => Math.Abs(p.First - p.Second) < 1e-6f), $"the extras moved a non-arm opponent node at sample {i}");

            // The camera follows render-frame time, so two live runs agree only to a small jitter (as in BodyKeyNoRuleChange); the contacts it listens to are compared exactly below.
            Expect(runs[0][i].Camera.Zip(runs[1][i].Camera).All(p => Math.Abs(p.First - p.Second) < 0.05f), $"the extras moved the camera at sample {i}");
        }

        Expect(contactLists[0] == contactLists[1] && contactLists[0].Length > 0, $"the contacts differ: {contactLists[0]} vs {contactLists[1]}");
        _guardChecks += runs[0].Count;
    }
}
