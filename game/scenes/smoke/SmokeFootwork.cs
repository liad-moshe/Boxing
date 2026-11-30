using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The footwork part of the smoke test (issue #14, AC14 to AC20 of docs/specs/boxer-footwork.md). The earlier scripts run with
/// <see cref="FootworkSwitch"/> off so their pose checks compare against the built stance; this script turns it on.
/// </summary>
public partial class Smoke
{
    private readonly List<(Node3D Root, float Facing)> _legWatch = new();
    private int _legChecks;

    private async Task FootworkScript()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            await FootworkFor(stance);
        }

        await CheckFootworkChangesNoRules();
        GD.Print($"SMOKE: footwork ok ({_legChecks} per-tick leg checks)");
    }

    private async Task ReloadMain(Stance player, Stance opponent)
    {
        FootworkSwitch.Enabled = false;
        _legWatch.Clear();
        _main?.QueueFree();
        await Frames(3);
        GameSession.PlayerStance = player;
        GameSession.OpponentStance = opponent;
        var fresh = GD.Load<PackedScene>(MainScenePath).Instantiate();
        AddChild(fresh);
        _main = fresh;
        await Frames(3);
    }

    private async Task FootworkFor(Stance stance)
    {
        var opponentStance = StanceRules.Toggle(stance);
        await ReloadMain(stance, opponentStance);
        var main = _main ?? throw new InvalidOperationException("no Main");
        var fight = main.GetNode<FightController>("Fight");
        var fighter = fight.Fighter;
        var opponentController = main.GetNode<OpponentController>("OpponentFootwork");
        var player = main.GetNode<Node3D>("PlayerFighter");
        var opponent = main.GetNode<Node3D>("OpponentFighter");
        var roster = GameSession.Roster;
        var moves = GameSession.Moves;
        var tuning = GameSession.Footwork;
        var def = roster.FindOrFirst(GameSession.PlayerId);
        var height = (float)(roster.BaseHeight * def.Look.HeightScale);
        var width = (float)(roster.BaseWidth * def.Look.WidthScale);
        var period = tuning.Idle.BouncePeriodFrames;
        var restPlayer = SnapshotParts(player);
        var restOpponent = SnapshotParts(opponent);

        // The slip head height without footwork (the "pre-footwork" height of AC19), measured now while the switch is off.
        var headOff = new Dictionary<FighterState, float>();
        foreach (var (action, state) in new[] { (InputActions.FightSlipLeft, FighterState.SlipLeft), (InputActions.FightSlipRight, FighterState.SlipRight) })
        {
            await Tap(action);
            await WaitUntil(() => fighter.State == state && fighter.Phase == MovePhase.Active, 12, "slip active (footwork off)");
            headOff[state] = player.GetNode<Node3D>("Head").Position.Y;
            await WaitUntil(() => fighter.State == FighterState.Idle, 60, "idle after slip (footwork off)");
        }

        _legWatch.Add((player, 1f));
        _legWatch.Add((opponent, -1f));
        FootworkSwitch.Enabled = true;

        // AC14 / AC15: bounce with planted feet, back at the built height every whole period, opponent out of step.
        float low = float.MaxValue, high = float.MinValue, oppLow = float.MaxValue, oppHigh = float.MinValue;
        var playerZero = 0;
        var opponentZero = 0;
        for (var i = 0; i < period * 4; i++)
        {
            await NextFrame();
            var head = player.GetNode<Node3D>("Head").Position.Y;
            var oppHead = opponent.GetNode<Node3D>("Head").Position.Y;
            low = Math.Min(low, head);
            high = Math.Max(high, head);
            oppLow = Math.Min(oppLow, oppHead);
            oppHigh = Math.Max(oppHigh, oppHead);
            foreach (var foot in new[] { "FootL", "FootR" })
            {
                Expect((player.GetNode<Node3D>(foot).Position - restPlayer[foot].Origin).Length() < 0.001f, $"{stance}: the player's {foot} moved while idle");
                Expect((opponent.GetNode<Node3D>(foot).Position - restOpponent[foot].Origin).Length() < 0.001f, $"{stance}: the opponent's {foot} moved while idle");
            }

            if (fight.LastFootworkTick % period == 0)
            {
                playerZero++;
                Expect(Math.Abs(head - restPlayer["Head"].Origin.Y) < 0.001f, $"{stance}: the player's head is not at its built height on a whole period");
                Expect(Math.Abs(oppHead - restOpponent["Head"].Origin.Y) > 0.001f, $"{stance}: the opponent bounces in lockstep with the player");
            }

            if (opponentController.LastFootworkTick % period == 0)
            {
                opponentZero++;
                Expect(Math.Abs(oppHead - restOpponent["Head"].Origin.Y) < 0.001f, $"{stance}: the opponent's head is not at its built height on a whole period");
            }
        }

        var need = 0.8f * (float)tuning.Idle.BounceH * height;
        Expect(high - low >= need, $"{stance}: the player's head moved only {high - low:0.0000} m, needs {need:0.0000}");
        GD.Print($"SMOKE: {stance} bounce head range {high - low:0.0000} m (player) / {oppHigh - oppLow:0.0000} m (opponent), needs {need:0.0000}");
        Expect(oppHigh - oppLow >= need, $"{stance}: the opponent's head moved only {oppHigh - oppLow:0.0000} m, needs {need:0.0000}");
        Expect(playerZero >= 3 && opponentZero >= 3, $"{stance}: too few whole-period samples ({playerZero}, {opponentZero})");

        // AC17 (and AC16 all along): walk, planted foot stays put, feet settle back after stopping.
        var startX = fighter.X;
        var room = roster.OpponentX - moves.MinSeparationM - startX;
        var goal = Math.Min(1.0, room - 0.05);
        Expect(goal > 0.6, $"{stance}: only {room:0.00} m of room to walk");
        var footOnFloor = restPlayer["FootL"].Origin.Y;
        var previous = new Dictionary<string, (float X, bool Planted)>();
        var plantedPairs = 0;
        Input.ActionPress(InputActions.FightForward);
        while (fighter.X - startX < goal)
        {
            await NextFrame();
            foreach (var foot in new[] { "FootL", "FootR" })
            {
                var node = player.GetNode<Node3D>(foot);
                var planted = Math.Abs(node.Position.Y - footOnFloor) < 1e-6f;
                var x = node.GlobalPosition.X;
                if (previous.TryGetValue(foot, out var before) && before.Planted && planted)
                {
                    Expect(Math.Abs(x - before.X) < 0.001f, $"{stance}: {foot} slid {x - before.X:0.0000} m while planted");
                    plantedPairs++;
                }

                previous[foot] = (x, planted);
            }
        }

        Input.ActionRelease(InputActions.FightForward);
        GD.Print($"SMOKE: {stance} walked {fighter.X - startX:0.00} m, {plantedPairs} planted-foot samples");
        Expect(plantedPairs >= 10, $"{stance}: only {plantedPairs} planted-foot samples while walking");
        await Frames(tuning.Step.SettleFrames + 2);
        foreach (var foot in new[] { "FootL", "FootR" })
        {
            Expect((player.GetNode<Node3D>(foot).Position - restPlayer[foot].Origin).Length() < 0.001f, $"{stance}: {foot} did not settle back to the built stance");
        }

        // Walk back and forth with guard held for the AC16 watch (lengths, floor, knees).
        Input.ActionPress(InputActions.FightBack);
        await Frames(40);
        Input.ActionPress(InputActions.FightGuard);
        await Frames(30);
        Input.ActionRelease(InputActions.FightBack);
        Input.ActionRelease(InputActions.FightGuard);
        await WaitUntil(() => fighter.State == FighterState.Idle, 20, "idle after guard walk");

        // AC11 / AC18: jab leaves the feet, cross turns the rear foot on its ball.
        var rearFoot = StanceRules.RearSide(stance) == BodySide.Left ? "FootL" : "FootR";
        var leadFoot = rearFoot == "FootL" ? "FootR" : "FootL";
        await Tap(InputActions.FightJab);
        await WaitUntil(() => fighter.State == FighterState.Jab && fighter.Phase == MovePhase.Active, 12, "jab active");
        foreach (var foot in new[] { "FootL", "FootR" })
        {
            Expect(player.GetNode<Node3D>(foot).Transform.Basis.IsEqualApprox(restPlayer[foot].Basis), $"{stance}: the jab turned {foot}");
        }

        await WaitUntil(() => fighter.State == FighterState.Idle, 40, "idle after jab");
        await Tap(InputActions.FightCross);
        await WaitUntil(() => fighter.State == FighterState.Cross && fighter.Phase == MovePhase.Active, 14, "cross active");
        var rear = player.GetNode<Node3D>(rearFoot).Transform.Basis;
        Expect(Math.Abs(rear.X.Z) > 0.3f, $"{stance} cross: {rearFoot} is not turned about the vertical axis");
        Expect(Math.Abs(rear.X.Y) > 0.05f, $"{stance} cross: the heel of {rearFoot} is not raised");
        Expect(player.GetNode<Node3D>(leadFoot).Transform.Basis.IsEqualApprox(restPlayer[leadFoot].Basis), $"{stance} cross: {leadFoot} moved");
        await WaitUntil(() => fighter.State == FighterState.Idle, 40, "idle after cross");

        // AC19: slips shift the pelvis toward the slip side, bend the legs, keep the feet and the head height.
        foreach (var (action, state, side) in new[]
        {
            (InputActions.FightSlipLeft, FighterState.SlipLeft, -1f),
            (InputActions.FightSlipRight, FighterState.SlipRight, 1f),
        })
        {
            await Tap(action);
            await WaitUntil(() => fighter.State == state && fighter.Phase == MovePhase.Active, 12, "slip active");
            await Frames(Math.Min(tuning.Smoothing.TransitionFrames, 12) - 2); // the sideways shift eases in over the transition time (still inside the 15 active ticks)
            var waist = player.GetNode<Node3D>("Waistband").Position;
            var restWaist = restPlayer["Waistband"].Origin;
            Expect((waist.Z - restWaist.Z) * side >= 0.5f * (float)tuning.Slip.HipShiftSideW * width, $"{stance} {state}: the pelvis did not shift toward the slip side");
            Expect(restWaist.Y - waist.Y >= 0.9f * (float)tuning.Slip.HipDropH * height, $"{stance} {state}: the pelvis did not sink");
            foreach (var foot in new[] { "FootL", "FootR" })
            {
                Expect((player.GetNode<Node3D>(foot).Position - restPlayer[foot].Origin).Length() < 0.001f, $"{stance} {state}: {foot} moved");
            }

            var t = (fight.LastFootworkTick % period) / (double)period;
            var bounce = (float)(tuning.Idle.BounceH * ((1 - Math.Cos(2 * Math.PI * t)) / 2)) * height;
            var head = player.GetNode<Node3D>("Head").Position.Y;
            Expect(Math.Abs(head - (headOff[state] - bounce)) < 0.01f, $"{stance} {state}: the head is {head:0.000} m, expected {headOff[state] - bounce:0.000} m (pre-footwork height minus the bounce)");
            await WaitUntil(() => fighter.State == FighterState.Idle, 60, "idle after slip");
        }

        // AC25: slip, then throw the punch as soon as the fight allows it: the pelvis never jumps (per physics tick, sideways and forward).
        var sideLimit = (float)tuning.Slip.HipShiftSideW * width / tuning.Smoothing.TransitionFrames;
        var forwardLimit = (float)Math.Max(tuning.Jab.HipShiftForwardH, tuning.Cross.HipShiftForwardH) * height / tuning.Smoothing.TransitionFrames;
        // AC33: the upper body (head and torso) turns and leans by at most the Core limit per tick, as one rotation angle between ticks.
        var visual = moves.Visual;
        var leanLimit = Mathf.DegToRad((float)(((visual.CrossTorsoTurnDeg + visual.SlipTurnDeg) / tuning.Smoothing.UpperBodyFrames) + (2 * visual.SlipLeanDeg / tuning.Smoothing.UpperBodyFrames)));
        foreach (var (slipAction, slipState, punchAction, punchState) in new[]
        {
            (InputActions.FightSlipLeft, FighterState.SlipLeft, InputActions.FightCross, FighterState.Cross),
            (InputActions.FightSlipRight, FighterState.SlipRight, InputActions.FightJab, FighterState.Jab),
            (InputActions.FightSlipLeft, FighterState.SlipLeft, InputActions.FightJab, FighterState.Jab),
            (InputActions.FightSlipRight, FighterState.SlipRight, InputActions.FightCross, FighterState.Cross),
        })
        {
            await Tap(slipAction);
            await WaitUntil(() => fighter.State == slipState && fighter.Phase == MovePhase.Active, 12, "slip active (AC25)");
            var last = player.GetNode<Node3D>("Waistband").Position;
            var worstSide = 0f;
            var worstForward = 0f;
            var worstLean = 0f;
            var lastHead = player.GetNode<Node3D>("Head").Transform.Basis;
            var lastTorso = player.GetNode<Node3D>("Torso").Transform.Basis;
            var thrown = false;
            for (var i = 0; i < 120 && !(thrown && fighter.State == FighterState.Idle); i++)
            {
                if (!thrown && fighter.State == slipState && fighter.Phase == MovePhase.Recovery)
                {
                    Input.ActionPress(punchAction);
                }

                await NextFrame();
                Input.ActionRelease(punchAction);
                thrown |= fighter.State == punchState;
                var now = player.GetNode<Node3D>("Waistband").Position;
                worstSide = Math.Max(worstSide, Math.Abs(now.Z - last.Z));
                worstForward = Math.Max(worstForward, Math.Abs(now.X - last.X));
                last = now;
                var head = player.GetNode<Node3D>("Head").Transform.Basis;
                var torso = player.GetNode<Node3D>("Torso").Transform.Basis;
                worstLean = Math.Max(worstLean, Math.Max((lastHead.Inverse() * head).GetRotationQuaternion().GetAngle(), (lastTorso.Inverse() * torso).GetRotationQuaternion().GetAngle()));
                lastHead = head;
                lastTorso = torso;
            }

            Expect(thrown, $"{stance} {slipState}: could not throw {punchState} after the slip");
            Expect(worstSide <= sideLimit + 1e-4f, $"{stance} {slipState} then {punchState}: the pelvis moved {worstSide:0.0000} m sideways in one tick, limit {sideLimit:0.0000}");
            Expect(worstForward <= forwardLimit + 1e-4f, $"{stance} {slipState} then {punchState}: the pelvis moved {worstForward:0.0000} m forward in one tick, limit {forwardLimit:0.0000}");
            Expect(worstLean <= leanLimit + 0.002f, $"{stance} {slipState} then {punchState}: head or torso turned {Mathf.RadToDeg(worstLean):0.0} deg in one tick, limit {Mathf.RadToDeg(leanLimit):0.0}");
            GD.Print($"SMOKE: {stance} {slipState} then {punchState}: worst upper-body turn {Mathf.RadToDeg(worstLean):0.0} deg per tick (limit {Mathf.RadToDeg(leanLimit):0.0}); worst pelvis step {worstSide:0.0000} m sideways (limit {sideLimit:0.0000}), {worstForward:0.0000} m forward (limit {forwardLimit:0.0000})");
            await WaitUntil(() => fighter.State == FighterState.Idle, 60, "idle after AC25");
        }

        _legWatch.Clear();
        GameSession.Clear();
    }

    /// <summary>AC20: the same input script with footwork off and on gives bit-identical X and state on every tick.</summary>
    private async Task CheckFootworkChangesNoRules()
    {
        var off = await RecordRun(false);
        var on = await RecordRun(true);
        Expect(off.Count == on.Count && off.Count > 100, "the two recorded runs differ in length");
        for (var i = 0; i < off.Count; i++)
        {
            Expect(off[i] == on[i], $"footwork changed the fight at sample {i}: off {off[i]}, on {on[i]}");
        }
    }

    private async Task<List<(double X, FighterState State, bool Contact)>> RecordRun(bool footwork)
    {
        await ReloadMain(Stance.Orthodox, Stance.Southpaw);
        FootworkSwitch.Enabled = footwork;
        var fight = _main!.GetNode<FightController>("Fight");
        var samples = new List<(double, FighterState, bool)>();
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                await NextFrame();
                samples.Add((fight.Fighter.X, fight.Fighter.State, fight.Fighter.Contact != ContactKind.None));
            }
        }

        Input.ActionPress(InputActions.FightForward);
        await Hold(70);
        Input.ActionRelease(InputActions.FightForward);
        await Tap(InputActions.FightJab);
        await Hold(30);
        await Tap(InputActions.FightCross);
        await Hold(30);
        Input.ActionPress(InputActions.FightGuard);
        Input.ActionPress(InputActions.FightBack);
        await Hold(30);
        Input.ActionRelease(InputActions.FightGuard);
        Input.ActionRelease(InputActions.FightBack);
        await Tap(InputActions.FightSlipLeft);
        await Hold(40);
        GameSession.Clear();
        FootworkSwitch.Enabled = false;
        return samples;
    }

    /// <summary>AC16, run on every physics frame while <see cref="_legWatch"/> is not empty: no stretched leg, no foot below the floor, knees ahead.</summary>
    private void CheckLegsNow()
    {
        foreach (var (root, facing) in _legWatch)
        {
            if (!IsInstanceValid(root) || !root.IsInsideTree())
            {
                continue;
            }

            foreach (var side in new[] { "L", "R" })
            {
                var upper = root.GetNode<MeshInstance3D>("UpperLeg" + side);
                var lower = root.GetNode<MeshInstance3D>("LowerLeg" + side);
                var foot = root.GetNode<MeshInstance3D>("Foot" + side);
                foreach (var leg in new[] { upper, lower })
                {
                    var stretch = leg.Transform.Basis.Y.Length();
                    Expect(Math.Abs(stretch - 1f) <= 0.15f, $"{root.Name} {leg.Name} length changed by {stretch:0.00}x");
                }

                Expect(WorldBox(foot).Position.Y >= -0.001f, $"{root.Name} Foot{side} is {WorldBox(foot).Position.Y:0.0000} m below the floor");
                var hip = upper.Position - (upper.Transform.Basis.Y * (((CylinderMesh)upper.Mesh).Height * 0.5f));
                var knee = upper.Position + (upper.Transform.Basis.Y * (((CylinderMesh)upper.Mesh).Height * 0.5f));
                var ankle = lower.Position + (lower.Transform.Basis.Y * (((CylinderMesh)lower.Mesh).Height * 0.5f));
                Expect((knee.X - ((hip.X + ankle.X) * 0.5f)) * facing > -0.0005f, $"{root.Name} knee {side} is behind the hip-ankle line");
                Expect(hip.DistanceTo(ankle) > 0.5f * (((CylinderMesh)upper.Mesh).Height + ((CylinderMesh)lower.Mesh).Height) * 0.5f, $"{root.Name} leg {side} is folded up");
                _legChecks++;
            }
        }
    }
}
