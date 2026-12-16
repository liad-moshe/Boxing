using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The AI attack part of the smoke test (issue #35 step 1b, docs/specs/ai-opponent.md AC20 to AC22), best effort: the CPU throws a One-Two in each
/// stance (the shipped plan list cut to that plan, every roll passing, so the run is short and certain), the player stands and is hit, and the
/// real engine checks the gloves, the player's reaction and the red text, and the longest tick of the fight nodes while the CPU attacks is measured (AC22). The scripted
/// 20 s fight and the head-reach call count of AC10 were cut by the spec size rule (see work/35/dev-notes.md).
/// </summary>
public partial class Smoke
{
    private readonly Dictionary<Stance, float> _cpuCrossTurn = new();
    private float _worstTickUsec;
    private int _slowTicks;
    private int _watchedTicks;

    private async Task AiAttackScript()
    {
        var shipped = GameSession.Ai;
        var oneTwo = shipped with { AttackChance = 1, Plans = shipped.Plans.Where(p => p.Name == "One-Two").ToList() };
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            GameSession.AiOverride = oneTwo;
            await Timed($"ai-attack/{stance}", () => CpuOneTwo(stance));
        }

        GameSession.AiOverride = null;
        Expect(Math.Abs(_cpuCrossTurn[Stance.Orthodox] - _cpuCrossTurn[Stance.Southpaw]) <= 0.1f * _cpuCrossTurn[Stance.Orthodox], $"the CPU's cross turn differs by stance ({_cpuCrossTurn[Stance.Orthodox]:0.0000} / {_cpuCrossTurn[Stance.Southpaw]:0.0000})");
        AiSwitch.Enabled = false;
        var maxMs = GameSession.Ai.MaxTickMs;
        GD.Print($"SMOKE: ai-attack ok (longest fight-node tick {_worstTickUsec / 1000f:0.00} ms, {_slowTicks} of {_watchedTicks} ticks over the {maxMs} ms limit; measured only, not enforced: see dev-notes)");
    }

    /// <summary>The CPU (in <paramref name="cpuStance"/>) walks in and throws a One-Two at a standing player: AC20 and AC21.</summary>
    private async Task CpuOneTwo(Stance cpuStance)
    {
        GameSession.PlayerId = "anvil";
        GameSession.OpponentId = "ghost";
        AiSwitch.Enabled = true; // before the ring is built: the CPU's head-reach table is built at setup (step 4)
        await ReloadMain(Stance.Orthodox, cpuStance);
        HitReactionSwitch.Enabled = true;
        FootworkSwitch.Enabled = true;
        var main = _main!;
        var fight = main.GetNode<FightController>("Fight");
        var camera = main.GetNode<FightCamera>("Camera");
        var player = main.GetNode<Node3D>("PlayerFighter");
        var cpu = main.GetNode<Node3D>("OpponentFighter");
        var roster = GameSession.Roster;
        var moves = GameSession.Moves;
        var restCpu = SnapshotParts(cpu);
        var restPlayer = SnapshotParts(player);
        var playerStart = player.Position;
        var lead = StanceRules.LeadSide(cpuStance) == BodySide.Left ? "GloveL" : "GloveR";
        var rear = lead == "GloveL" ? "GloveR" : "GloveL";
        var minExtend = 0.5f * (float)moves.Visual.PunchExtendH * (float)(roster.BaseHeight * roster.FindOrFirst("ghost").Look.HeightScale);
        var restTurn = restCpu["ShoulderL"].Origin.X - restCpu["ShoulderR"].Origin.X;
        camera.ResetPeak();

        var hits = 0;
        var jabSeen = false;
        var crossSeen = false;
        var headBefore = player.GetNode<Node3D>("Head").Position.X;
        var headShift = 0f;
        var sinceCross = -1;
        var labelFrames = 0;
        for (var i = 0; i < 900 && (sinceCross < 0 || sinceCross < 70); i++)
        {
            await NextFrame();
            WatchTick(fight, main.GetNode<OpponentController>("OpponentFootwork"), i);
            var bout = fight.Bout;
            if (!jabSeen && bout.Cpu.State == FighterState.Jab && bout.Cpu.Phase == MovePhase.Active && bout.Cpu.PhaseFrame == 2)
            {
                jabSeen = true;
                // Step 4: a punch in reach stops on the player, so it travels as far as the plan says (about half of it at least), not the fixed extension.
                var jabTravel = (float)(main.GetNode<OpponentController>("OpponentFootwork").LastPlan?.TravelM ?? 0);
                Expect(jabTravel > 0.02f && (cpu.GetNode<Node3D>(lead).Position - restCpu[lead].Origin).X <= -0.5f * jabTravel, $"{cpuStance} CPU jab: the lead glove {lead} did not extend toward the player (plan travel {jabTravel:0.000}, moved {(cpu.GetNode<Node3D>(lead).Position - restCpu[lead].Origin).X:0.000})");
                Expect((cpu.GetNode<Node3D>(rear).Position - restCpu[rear].Origin).X >= -0.25f * minExtend, $"{cpuStance} CPU jab: the rear glove {rear} moved forward by {(cpu.GetNode<Node3D>(rear).Position - restCpu[rear].Origin).X:0.0000} m");
            }

            if (!crossSeen && bout.Cpu.State == FighterState.Cross && bout.Cpu.Phase == MovePhase.Active && bout.Cpu.PhaseFrame == 2)
            {
                crossSeen = true;
                var crossTravel = (float)(main.GetNode<OpponentController>("OpponentFootwork").LastPlan?.TravelM ?? 0);
                Expect(crossTravel > 0.02f && (cpu.GetNode<Node3D>(rear).Position - restCpu[rear].Origin).X <= -0.5f * crossTravel, $"{cpuStance} CPU cross: the rear glove {rear} did not extend toward the player (plan travel {crossTravel:0.000}, moved {(cpu.GetNode<Node3D>(rear).Position - restCpu[rear].Origin).X:0.000})");
                Expect((cpu.GetNode<Node3D>(lead).Position - restCpu[lead].Origin).X >= -0.25f * minExtend, $"{cpuStance} CPU cross: the lead glove {lead} moved forward");
                _cpuCrossTurn[cpuStance] = Math.Abs((cpu.GetNode<Node3D>("ShoulderL").Position.X - cpu.GetNode<Node3D>("ShoulderR").Position.X) - restTurn);
                Expect(_cpuCrossTurn[cpuStance] > 0.01f, $"{cpuStance} CPU cross: the torso did not turn");
            }

            // AC20: the player's boxer reacts, the fighter does not (no hitstun), the labels and the camera are the player's own.
            if (fight.Bout.CpuHit is { } hit)
            {
                hits++;
                var expected = hits == 1 ? ContactKind.Jab : ContactKind.Cross;
                Expect(hit.Kind == expected && hit.Target == PunchTarget.Head, $"{cpuStance} CPU hit {hits} was {hit}");
                Expect(fight.HitTakenLabel.Visible && fight.HitTakenLabel.Text == $"Hit by CPU: {expected}", $"HitTakenLabel read '{fight.HitTakenLabel.Text}'");
                Expect(fight.HitTakenLabel.GetThemeColor("font_color") == FightController.HitTakenColor, "the hit text is not the warm red");
                if (hits == 2)
                {
                    sinceCross = 0;
                }
            }

            if (hits > 0)
            {
                Expect(fight.Fighter.State == FighterState.Idle && player.Position == playerStart, "a CPU hit changed the player's fighter or root (hitstun)");
                Expect(!fight.ContactLabel.Visible && !fight.ComboLabel.Visible, "a CPU hit showed the player's Contact or Combo text");
            }

            if (hits == 1 && sinceCross < 0)
            {
                headShift = Math.Max(headShift, headBefore - player.GetNode<Node3D>("Head").Position.X);
                if (fight.LastReaction.HeadPitchDeg > 0)
                {
                    Expect(fight.LastReaction.AwayX == -1, "the player's reaction does not move away from the CPU");
                }
            }
            else if (hits == 0)
            {
                headBefore = player.GetNode<Node3D>("Head").Position.X;
            }

            if (sinceCross >= 0)
            {
                sinceCross++;
                labelFrames += fight.HitTakenLabel.Visible ? 1 : 0;
            }
        }

        Expect(jabSeen && crossSeen && hits == 2, $"{cpuStance}: the CPU's One-Two gave {hits} hits (jab seen {jabSeen}, cross seen {crossSeen})");
        Expect(headShift > 0.003f, $"{cpuStance}: the player's head moved only {headShift:0.0000} m away from the CPU");
        Expect(Math.Abs(labelFrames - moves.ContactTextFrames) <= 1, $"HitTakenLabel stayed {labelFrames} ticks after the cross, expected {moves.ContactTextFrames}");
        Expect(camera.PeakPushInM == 0, "the camera pushed in on a CPU hit");

        // The reaction has ended and the player's upper body is back at its no-hit pose (rotations; the bounce moves only positions).
        Expect(fight.LastReaction.HeadPitchDeg == 0 && fight.LastReaction.TorsoPitchDeg == 0 && fight.LastReaction.RockBackH == 0, "the reaction did not end");
        foreach (var part in new[] { "Head", "Torso" })
        {
            Expect(player.GetNode<Node3D>(part).Transform.Basis.IsEqualApprox(restPlayer[part].Basis), $"{part} is not back at its no-hit orientation");
        }

        GD.Print($"SMOKE: ai-attack {cpuStance}: jab with {lead}, cross with {rear}, head moved {headShift:0.000} m, text shown {labelFrames} ticks");
    }

    /// <summary>Records the longest tick of the two fight nodes after the first 30 ticks of a run (warm-up).</summary>
    private void WatchTick(FightController fight, OpponentController controller, int frame)
    {
        if (frame >= 30)
        {
            var usec = fight.LastTickUsec + controller.LastTickUsec;
            _worstTickUsec = Math.Max(_worstTickUsec, usec);
            _slowTicks += usec > GameSession.Ai.MaxTickMs * 1000 ? 1 : 0;
            _watchedTicks++;
        }
    }
}
