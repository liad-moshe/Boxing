using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// Issue #35 step 1 smoke (spec AC20 to AC22, AC25): with the AI switch on and a fixed seed the opponent waits, walks in with its feet stepping, throws,
/// and a landed CPU punch meets the player's body and rocks the player (no camera push-in), a held guard shows Blocked and no reaction, and a new ring
/// starts fresh. Every other smoke section runs with the switch off (the fixed opponent of before).
/// </summary>
public partial class Smoke
{
    private async Task AiScript()
    {
        AiSwitch.Enabled = true;
        AiSwitch.Seed = 3;
        try
        {
            foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
            {
                await Timed($"ai/landed {stance}", () => AiLanded(stance));
            }

            await Timed("ai/blocked", AiBlocked);
            await Timed("ai/new-game", AiNewGame);
        }
        finally
        {
            AiSwitch.Enabled = false;
            AiSwitch.Seed = null;
            Input.ActionRelease(InputActions.FightGuard);
        }
    }

    private async Task AiLanded(Stance opponentStance)
    {
        await ReloadMain(Stance.Orthodox, opponentStance);
        FootworkSwitch.Enabled = true;
        var main = _main ?? throw new InvalidOperationException("no Main");
        var fight = main.GetNode<FightController>("Fight");
        var controller = main.GetNode<OpponentController>("OpponentFootwork");
        var opponent = main.GetNode<Node3D>("OpponentFighter");
        var player = main.GetNode<Node3D>("PlayerFighter");
        var camera = main.GetNode<FightCamera>("Camera");
        var roster = GameSession.Roster;
        var ai = GameSession.Ai;
        var tuning = GameSession.HitReaction;
        var surface = BodySurface.Build(roster.Body, roster.FindOrFirst(GameSession.PlayerId).Look, roster.BaseHeight, roster.BaseWidth);
        var playerContacts = 0;
        fight.ContactLanded += _ => playerContacts++;
        var startX = opponent.Position.X;

        // AC20: still for idleFrames ticks, then it walks toward the player and its feet step.
        await Frames(Math.Max(0, ai.IdleFrames - 10));
        Expect(opponent.Position.X == startX, "the CPU moved before start.idleFrames");
        var footMin = float.MaxValue;
        var footMax = float.MinValue;
        await WaitUntil(() => FootRange(), 60 + 20, "the CPU to start walking");

        bool FootRange()
        {
            var x = opponent.GetNode<Node3D>("FootL").Position.X;
            footMin = Math.Min(footMin, x);
            footMax = Math.Max(footMax, x);
            return opponent.Position.X < startX - 0.05f;
        }

        Expect(controller.LastFootworkTick - GameSession.Footwork.Idle.OpponentPhaseOffsetFrames >= ai.IdleFrames - 1, "the CPU walked before start.idleFrames");
        var playerX = player.Position.X;
        var gloveHit = false;
        for (var frame = 0; frame < 600 && !gloveHit; frame++)
        {
            await NextFrame();
            FootRange();
            ExpectHeadsInFrame(main, camera, "the CPU approaches");
            var label = fight.CpuLabel;
            if (!label.Visible)
            {
                continue;
            }

            Expect(Regex.IsMatch(label.Text, "^CPU (Jab|Cross): Landed$"), $"the CPU label reads {label.Text}");
            await NextFrame();
            var state = label.Text.Contains("Jab", StringComparison.Ordinal) ? FighterState.Jab : FighterState.Cross;
            var glove = opponent.GetNode<MeshInstance3D>(StanceRules.PunchSide(state, opponentStance) == BodySide.Left ? "GloveL" : "GloveR");
            var half = ((SphereMesh)glove.Mesh).Radius * glove.Transform.Basis.Y.Length();
            var front = glove.GlobalPosition.X - (Math.Abs(glove.Transform.Basis.Y.Normalized().X) * half);
            var surfaceX = player.Position.X + (float)surface.DeepestDepth(glove.GlobalPosition.Y, fight.Struck);
            var shortBy = front - surfaceX;
            Expect(shortBy <= Math.Max(tuning.Contact.TouchToleranceM, tuning.Aim.MaxShortfallM) + 0.01, $"the CPU glove front is {shortBy:0.000} m short of the player");
            Expect(-shortBy <= tuning.Contact.PenetrationToleranceM + 0.01, $"the CPU glove front is {-shortBy:0.000} m inside the player");
            gloveHit = true;
        }

        Expect(gloveHit, "the CPU never landed a punch on a passive player");
        Expect(footMax - footMin > 0.02f, "the CPU's feet did not step while it walked");

        // AC22 / AC23: the player rocks back (no root move), and the camera does not push in on a CPU punch.
        var rock = 0.0;
        for (var i = 0; i < 20; i++)
        {
            await NextFrame();
            rock = Math.Max(rock, Math.Max(fight.LastReaction.TorsoPitchDeg, fight.LastReaction.HeadPitchDeg));
        }

        Expect(rock > 0, "the player did not react to the landed CPU punch");
        Expect(player.Position.X == playerX && playerContacts == 0, "the player's root moved or a player contact was raised by a CPU punch");
    }

    private async Task AiBlocked()
    {
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var main = _main ?? throw new InvalidOperationException("no Main");
        var fight = main.GetNode<FightController>("Fight");
        Input.ActionPress(InputActions.FightGuard);
        await WaitUntil(() => fight.CpuLabel.Visible, 700, "a CPU punch against the guard");
        Expect(Regex.IsMatch(fight.CpuLabel.Text, "^CPU (Jab|Cross): Blocked$"), $"the CPU label reads {fight.CpuLabel.Text}");
        var rock = 0.0;
        for (var i = 0; i < 20; i++)
        {
            await NextFrame();
            rock = Math.Max(rock, Math.Max(fight.LastReaction.TorsoPitchDeg, fight.LastReaction.HeadPitchDeg));
        }

        Input.ActionRelease(InputActions.FightGuard);
        Expect(rock == 0, "the guarding player reacted to a blocked CPU punch");
    }

    /// <summary>AC25: a new ring (Escape, New Game) starts with the opponent at its start, no reaction and no CPU text.</summary>
    private async Task AiNewGame()
    {
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var main = _main ?? throw new InvalidOperationException("no Main");
        var fight = main.GetNode<FightController>("Fight");
        Expect(main.GetNode<Node3D>("OpponentFighter").Position.X == (float)GameSession.Roster.OpponentX, "the new ring's opponent is not at ring.opponentX");
        Expect(!fight.CpuLabel.Visible && fight.LastReaction == default, "the new ring shows CPU text or a reaction");
    }
}
