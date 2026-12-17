using System;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The CPU's glove-stop part of the smoke test (issue #35 step 4, docs/specs/ai-opponent.md AC35 to AC37), small on purpose: in each CPU stance a scripted CPU
/// (<see cref="Bout.CpuInputOverride"/>) throws a Head cross, Head jab and Body jab at a standing player at the far end of its head reach, the middle of the landing gaps and the closest gap,
/// then a cross while the player walks in; the same surface checks as the player's landed punches run on the CPU's glove on every tick of each punch.
/// </summary>
public partial class Smoke
{
    private int _gloveChecks;

    private async Task AiGloveScript()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            await Timed($"ai-glove/{stance}", () => CpuGloveStops(stance));
        }

        GameSession.AiOverride = null;
        AiSwitch.Enabled = false;
        GD.Print($"SMOKE: ai-glove ok ({_gloveChecks} per-tick checks)");
    }

    /// <summary>Walks the player to the gap from above, so the gap ends at or just below it (never above: a head punch thrown at the limit must still land).</summary>
    private async Task GoToGap(FightController fight, double gap)
    {
        if (fight.Bout.Gap < gap)
        {
            Input.ActionPress(InputActions.FightBack);
            await WaitUntil(() => fight.Bout.Gap >= gap + 0.04, 120, "walking back to the gap");
            Input.ActionRelease(InputActions.FightBack);
            await Frames(2);
        }

        await WalkToGap(fight, gap);
    }

    private async Task CpuGloveStops(Stance cpuStance)
    {
        AiSwitch.Enabled = true; // before the ring is built: the CPU's head-reach table is built at setup
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0 };
        GameSession.PlayerId = "ghost";
        GameSession.OpponentId = "anvil";
        await ReloadMain(Stance.Orthodox, cpuStance);
        HitReactionSwitch.Enabled = true;
        FootworkSwitch.Enabled = true;
        var main = _main!;
        var fight = main.GetNode<FightController>("Fight");
        var ctl = main.GetNode<OpponentController>("OpponentFootwork");
        var player = main.GetNode<Node3D>("PlayerFighter");
        var cpu = main.GetNode<Node3D>("OpponentFighter");
        var roster = GameSession.Roster;
        var moves = GameSession.Moves;
        var tuning = GameSession.HitReaction;
        var bout = fight.Bout;
        var surface = BodySurface.Build(roster.Body, roster.FindOrFirst("ghost").Look, roster.BaseHeight, roster.BaseWidth);
        var cpuRest = SnapshotParts(cpu);
        FighterInput? next = null;
        bout.CpuInputOverride = _ =>
        {
            var press = next ?? default;
            next = null;
            return press;
        };

        // AC31 (adapter side) and AC35: the table was built once with two scans, and with no CPU punch no plan is solved.
        var table = ctl.HeadReach ?? throw new InvalidOperationException("no head-reach table with the AI on");
        Expect(ctl.HeadReachSetupCalls == 2, $"the setup made {ctl.HeadReachSetupCalls} head-reach scans, expected 2");
        await Frames(60);
        Expect(ctl.PlanSolves == 0 && ctl.LastPlan is null, "a CPU glove plan was solved with no CPU punch");

        async Task<bool> Throw(FighterState kind, bool body, double gap, bool walkIn = false)
        {
            await GoToGap(fight, gap);
            await WaitUntil(() => bout.Cpu.State == FighterState.Idle && Still(fight.LastReaction), 120, "the CPU idle and the player's reaction over");
            var side = StanceRules.PunchSide(kind, cpuStance) == BodySide.Left ? "L" : "R";
            var other = side == "L" ? "R" : "L";
            var glove = cpu.GetNode<MeshInstance3D>("Glove" + side);
            var gloveRest = cpuRest["Glove" + side].Basis.Y.Length();
            var look = HitReactionSwitch.Enabled;
            var targetPart = body ? StruckPart.Torso : StruckPart.Head;
            var who = $"{cpuStance} CPU {kind} {(body ? "body" : "head")} at gap {bout.Gap:0.000}";
            next = new FighterInput(JabPressed: kind == FighterState.Jab, CrossPressed: kind == FighterState.Cross, BodyHeld: body);
            if (walkIn)
            {
                Input.ActionPress(InputActions.FightForward);
            }

            var solves = ctl.PlanSolves;
            double? startGap = null;
            var minGap = double.MaxValue;
            var hit = false;
            var contactAt = -1;
            for (var f = 0; f < 90; f++)
            {
                await NextFrame();
                if (walkIn && bout.Cpu.Phase == MovePhase.Recovery)
                {
                    Input.ActionRelease(InputActions.FightForward);
                }

                // AC37: at most one plan solve per tick, and exactly one while the CPU's punch is in reach (none otherwise, none with the look off).
                var delta = ctl.PlanSolves - solves;
                solves = ctl.PlanSolves;
                Expect(delta == (look && bout.Cpu.PunchInReach ? 1 : 0), $"{who}: {delta} plan solves on frame {f} (punch in reach {bout.Cpu.PunchInReach})");
                if (bout.Cpu.State != kind)
                {
                    if (startGap is not null)
                    {
                        break;
                    }

                    continue;
                }

                startGap ??= bout.Gap;
                minGap = Math.Min(minGap, bout.Gap);
                if (!look)
                {
                    hit |= bout.CpuStrike is not null;
                    continue;
                }

                // AC36: the same checks as the player's landed punches, on the CPU's glove, every tick of the punch.
                var half = ((SphereMesh)glove.Mesh).Radius * glove.Transform.Basis.Y.Length();
                var frontX = glove.GlobalPosition.X - (Math.Abs(glove.Transform.Basis.Y.Normalized().X) * half);
                var depth = surface.DeepestDepth(glove.GlobalPosition.Y, fight.Struck);
                var inside = double.NaN;
                if (!double.IsNaN(depth))
                {
                    inside = (player.Position.X + depth) - frontX;
                    Expect(inside <= tuning.Contact.PenetrationToleranceM + 0.01, $"{who}: the glove front is {inside:0.000} m inside the player on frame {f}");
                }

                var upper = cpu.GetNode<Node3D>("UpperArm" + side).Transform.Basis.Y.Length();
                var fore = cpu.GetNode<Node3D>("Forearm" + side).Transform.Basis.Y.Length();
                Expect(Math.Abs(upper - fore) < 1e-4f && upper >= 1f - 1e-4f && upper <= 1f + (float)tuning.Contact.MaxArmStretch + 1e-4f, $"{who}: the arm limbs stretch by {upper - 1f:0.0000} and {fore - 1f:0.0000}");
                if (bout.Cpu.Phase == MovePhase.Active)
                {
                    // The other glove stays up: it rides the upper body's turn and lean only, so it moves forward by clearly less than the punching glove does.
                    var punchForward = -(glove.Position - cpuRest["Glove" + side].Origin).X;
                    var otherForward = -(cpu.GetNode<Node3D>("Glove" + other).Position - cpuRest["Glove" + other].Origin).X;
                    Expect(punchForward > 0.1f && otherForward <= 0.7f * punchForward, $"{who}: the punching glove moved {punchForward:0.000} forward and the other glove {otherForward:0.000}");
                }
                if (bout.CpuStrike is { } strike)
                {
                    hit = true;
                    contactAt = f;
                    Expect(strike.Outcome == HitOutcome.Landed, $"{who}: the strike was {strike.Outcome}");
                    var onPart = surface.Depth(targetPart, glove.GlobalPosition.Y, fight.Struck);
                    if (!double.IsNaN(onPart))
                    {
                        var error = (player.Position.X + onPart) - frontX;
                        var shortAllowed = (body ? tuning.Contact.TouchToleranceM : tuning.Aim.MaxShortfallM) + 0.01;
                        Expect(error <= tuning.Contact.PenetrationToleranceM + 0.01 && -error <= shortAllowed, $"{who}: on the contact tick the glove front is {error:0.000} m inside (negative: short of) the {targetPart}");
                    }
                }

                if (contactAt >= 0 && f == contactAt + 1)
                {
                    Expect(glove.Transform.Basis.Y.Length() < gloveRest - 1e-4f, $"{who}: the glove is not squashed after the contact");
                }

                _gloveChecks++;
            }

            Input.ActionRelease(InputActions.FightForward);
            Expect(startGap is not null, $"{who}: the CPU never threw");
            if (walkIn)
            {
                Expect(startGap!.Value - minGap >= 0.05, $"{who}: the gap changed by only {startGap.Value - minGap:0.000} m while the player walked in");
            }

            return hit;
        }

        var jabLimit = table.LimitOf(FighterState.Jab);
        var crossLimit = table.LimitOf(FighterState.Cross);
        var jabReach = moves.Get(FighterState.Jab).ReachM;
        var closest = moves.MinSeparationM;
        Expect(jabLimit < jabReach - 0.02, "this pairing has no short-miss window for the jab");

        // The limits first, then the player walks in while the CPU punches (AC37).
        Expect(await Throw(FighterState.Cross, false, crossLimit), $"{cpuStance}: the head cross at its limit {crossLimit:0.00} did not land");
        Expect(await Throw(FighterState.Cross, false, crossLimit, walkIn: true), $"{cpuStance}: the head cross with the player walking in did not land");

        // The stance only decides which glove throws, so the Southpaw run skips the look-off check and the middle gaps (the smoke runs at 60 frames a second in CI).
        var full = cpuStance == Stance.Orthodox;
        var mid = (closest + jabLimit) / 2;
        if (full)
        {
            // AC33 in the engine, with the look off: the rule alone decides (a head jab between its limit and its reach is a short miss, a body jab lands).
            var farGap = (jabLimit + jabReach) / 2;
            HitReactionSwitch.Enabled = false;
            Expect(!await Throw(FighterState.Jab, false, farGap), $"{cpuStance}: the head jab at {farGap:0.00} (limit {jabLimit:0.00}) landed with the look off");
            Expect(await Throw(FighterState.Jab, true, farGap), $"{cpuStance}: the body jab at {farGap:0.00} did not land with the look off");
            HitReactionSwitch.Enabled = true;
            Expect(await Throw(FighterState.Cross, false, (closest + crossLimit) / 2), $"{cpuStance}: the head cross in the middle did not land");
        }

        // AC36: head cross, head jab and body jab at the limit, the middle and the closest gap.
        foreach (var gap in full ? new[] { jabLimit, mid } : new[] { jabLimit })
        {
            Expect(await Throw(FighterState.Jab, false, gap), $"{cpuStance}: the head jab at {gap:0.00} did not land");
            Expect(await Throw(FighterState.Jab, true, gap), $"{cpuStance}: the body jab at {gap:0.00} did not land");
        }

        foreach (var (kind, body) in new[] { (FighterState.Cross, false), (FighterState.Jab, false), (FighterState.Jab, true) })
        {
            Expect(await Throw(kind, body, closest), $"{cpuStance}: the {kind} (body {body}) at the closest gap did not land");
        }

        Expect(ctl.HeadReachSetupCalls == 2, $"the head-reach scans grew to {ctl.HeadReachSetupCalls} during the fight");
        GD.Print($"SMOKE: ai-glove {cpuStance}: limits jab {jabLimit:0.00} cross {crossLimit:0.00}, {ctl.PlanSolves} plan solves, setup scans {ctl.HeadReachSetupCalls}");
    }
}
