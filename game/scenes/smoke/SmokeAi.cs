using System;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The AI opponent part of the smoke test (issue #35 step 1a, docs/specs/ai-opponent.md AC11 and AC12). Every earlier script runs with
/// <see cref="AiSwitch"/> off; this one switches it on for its own checks and off again at the end.
/// </summary>
public partial class Smoke
{
    private async Task AiScript()
    {
        // The walk-in checks are step 1a's: with no attack roll passing, the CPU only walks, holds and follows (SmokeAiAttack.cs has the attacks).
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0 };
        var (_, opponent, fight, offController) = await Fresh("anvil", "ghost", Stance.Orthodox, look: true, footwork: true);
        Expect(offController.HeadReach is null && offController.HeadReachSetupCalls == 0, "AiSwitch off: a CPU head-reach table was built (AC31)");
        var player = _main!.GetNode<Node3D>("PlayerFighter");
        var camera = _main.GetNode<FightCamera>("Camera");
        var roster = GameSession.Roster;
        var ai = GameSession.Ai;
        var rest = SnapshotParts(opponent);

        // AC11, switch off: the CPU's root never moves.
        await Frames(100);
        Expect(opponent.Position.X == (float)roster.OpponentX, "AiSwitch off: the CPU root moved");

        // AC11, switch on, no input for 4 seconds: it waits, walks toward the player with its feet stepping (the lead foot first), stops at the engage gap.
        AiSwitch.Enabled = true;
        Expect(fight.Bout.Brain.State == AiState.Wait, "a new ring did not start with a brain in Wait");
        var previous = opponent.Position.X;
        var leadFoot = StanceRules.LeadSide(Stance.Orthodox) == BodySide.Left ? "FootL" : "FootR";
        string? firstFoot = null;
        for (var i = 0; i < 240; i++)
        {
            await NextFrame();
            var x = opponent.Position.X;
            Expect(x <= previous + 1e-6f, "the CPU moved away from the player");
            Expect(i >= ai.StartDelayFrames - 5 || x == previous, "the CPU moved during the start delay");
            previous = x;
            foreach (var foot in new[] { "FootL", "FootR" })
            {
                if ((opponent.GetNode<Node3D>(foot).Position - rest[foot].Origin).Length() > 0.01f)
                {
                    firstFoot ??= foot;
                }
            }

            ExpectHeadsInFrame(_main, camera, "the CPU walking in");
        }

        Expect(previous < (float)roster.OpponentX - 1.0f, $"the CPU only walked from {roster.OpponentX} to {previous}");
        Expect(opponent.Position.X - player.Position.X <= ai.EngageGapM + 0.01, $"the CPU stopped at gap {opponent.Position.X - player.Position.X}, engage gap {ai.EngageGapM}");
        Expect(firstFoot == leadFoot, $"the CPU's first stepping foot was {firstFoot ?? "none"}, expected the lead foot {leadFoot}");

        // AC12: a new ring (New Game) starts with a fresh brain, the CPU at its ring place and no label.
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var again = _main!.GetNode<FightController>("Fight");
        Expect(again.Bout.Brain.State == AiState.Wait && again.Bout.Cpu.X == -roster.OpponentX, "a new ring did not start a fresh brain");
        Expect(_main.GetNode<Node3D>("OpponentFighter").Position.X == (float)roster.OpponentX && !again.ContactLabel.Visible, "a new ring kept the CPU's place or a label");
        AiSwitch.Enabled = false;
        GameSession.AiOverride = null;
        GD.Print($"SMOKE: ai ok (the CPU walked {roster.OpponentX - previous:0.00} m, first foot {firstFoot})");
    }
}
