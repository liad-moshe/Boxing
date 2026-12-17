using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The "opponent defends" part of the smoke test (issue #35 step 3, docs/specs/ai-opponent.md AC30), small on purpose: the real brain with a certain roll
/// (the shipped data with the chances set in the smoke's own copy, never in the data file) guards, then slips and counters, and the real engine checks
/// the CPU's existing guard pose, slip pose and counter glove. The roll, tick margins, hold frames and shares are Core tests (AiDefenceTests).
/// </summary>
public partial class Smoke
{
    private async Task AiDefendScript()
    {
        var shipped = GameSession.Ai;
        GameSession.AiOverride = shipped with { AttackChance = 0, GuardChance = 1, SlipChance = 0 };
        await Timed("ai-defend/guard", CpuGuardsForReal);
        GameSession.AiOverride = shipped with { AttackChance = 0, GuardChance = 0, SlipChance = 1, CounterChance = 1 };
        await Timed("ai-defend/slip", CpuSlipsAndCounters);
        GameSession.AiOverride = null;
        AiSwitch.Enabled = false;
        GD.Print("SMOKE: ai-defend ok");
    }

    /// <summary>The CPU waits at its engage gap, the player's head jab starts, the brain's read raises the guard in time: gloves up to the face, the jab Blocked, then the guard goes down.</summary>
    private async Task CpuGuardsForReal()
    {
        var (fight, camera, _) = await DefenceRing();
        var cpu = _main!.GetNode<Node3D>("OpponentFighter");
        var rest = SnapshotParts(cpu);
        var height = (float)(GameSession.Roster.BaseHeight * GameSession.Roster.FindOrFirst("ghost").Look.HeightScale);
        await WaitUntil(() => camera.Phase == CameraPhase.Follow && fight.Bout.Brain.State == AiState.Stalk, 600, "the camera intro and the CPU to stop at its engage gap");
        await WalkToGap(fight, fight.HeadReachLimit(FighterState.Jab) - 0.03);
        await Tap(InputActions.FightJab);
        await WaitUntil(() => fight.Bout.Brain.State == AiState.Defend, 10, "the brain to read the jab and defend");
        await WaitUntil(() => fight.Bout.Cpu.State == FighterState.Guarding, 10, "the CPU guard");
        await Frames(2);
        foreach (var glove in new[] { "GloveL", "GloveR" })
        {
            var rise = cpu.GetNode<Node3D>(glove).Position.Y - rest[glove].Origin.Y;
            Expect(rise >= 0.8f * (float)GameSession.Moves.Visual.GuardGloveRaiseH * height - 0.01f, $"the guarding CPU's {glove} rose only {rise:0.000} m");
        }

        await WaitUntil(() => fight.ContactLabel.Visible, 20, "the player's contact text");
        Expect(fight.ContactLabel.Text == "Blocked: Jab", $"the CPU's guard did not block the jab (text '{fight.ContactLabel.Text}')");
        await WaitUntil(() => fight.Bout.Cpu.State == FighterState.Idle, GameSession.Ai.GuardHoldFrames + 10, "the CPU to lower its guard");
        Expect(fight.Bout.Brain.State is AiState.Stalk or AiState.Approach, $"the brain was {fight.Bout.Brain.State} after the guard");
    }

    /// <summary>A Southpaw CPU slips the jab (dip) and fires its counter cross out of the slip with its rear glove while the lead glove stays back.</summary>
    private async Task CpuSlipsAndCounters()
    {
        var (fight, camera, _) = await DefenceRing(Stance.Southpaw);
        var cpu = _main!.GetNode<Node3D>("OpponentFighter");
        var rest = SnapshotParts(cpu);
        var moves = GameSession.Moves;
        var height = (float)(GameSession.Roster.BaseHeight * GameSession.Roster.FindOrFirst("ghost").Look.HeightScale);
        var lead = StanceRules.LeadSide(Stance.Southpaw) == BodySide.Left ? "GloveL" : "GloveR";
        var rear = lead == "GloveL" ? "GloveR" : "GloveL";
        await WaitUntil(() => camera.Phase == CameraPhase.Follow && fight.Bout.Brain.State == AiState.Stalk, 600, "the camera intro and the CPU to stop at its engage gap");
        await WalkToGap(fight, fight.HeadReachLimit(FighterState.Jab) - 0.03);
        await Tap(InputActions.FightJab);
        await WaitUntil(() => fight.Bout.Cpu.IsEvading, 12, "the CPU slip");
        await Frames(2);
        Expect(cpu.GetNode<Node3D>("Head").Position.Y < rest["Head"].Origin.Y - 0.02f, "the slipping CPU's head did not dip");
        await WaitUntil(() => fight.ContactLabel.Visible, 20, "the player's contact text");
        Expect(fight.ContactLabel.Text == "Slipped: Jab", $"the CPU's slip did not evade the jab (text '{fight.ContactLabel.Text}')");

        await WaitUntil(() => fight.Bout.Cpu.State == FighterState.Cross && fight.Bout.Cpu.Phase == MovePhase.Active && fight.Bout.Cpu.PhaseFrame == 2, 40, "the CPU counter cross");
        Expect(fight.Bout.Cpu.ChainLength == 1 && fight.Bout.Brain.State == AiState.Recover, "the counter was not a chain of one followed by Recover");
        var minExtend = 0.5f * (float)moves.Visual.PunchExtendH * height;
        // Step 4: a counter in reach stops on the player, so it travels as far as its plan says (at least half of it), not the fixed extension.
        var travel = (float)(_main!.GetNode<OpponentController>("OpponentFootwork").LastPlan?.TravelM ?? 0);
        Expect(travel > 0.02f && (cpu.GetNode<Node3D>(rear).Position - rest[rear].Origin).X <= -0.5f * travel, $"the counter's rear glove {rear} did not extend toward the player (plan travel {travel:0.000}, moved {(cpu.GetNode<Node3D>(rear).Position - rest[rear].Origin).X:0.000})");
        Expect((cpu.GetNode<Node3D>(lead).Position - rest[lead].Origin).X >= -0.25f * minExtend, $"the counter moved the lead glove {lead}");
    }
}
