using System;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// Slice F3 AC-F3-5 (docs/specs/range-bands-reach.md): Ghost against Anvil and back, AI on. Each punch (six kinds for the player, jab and cross for the CPU, head and body)
/// is thrown at the attacker's effective reach and 1 cm inside it, with the glove surface checks of SmokeContact and AC36 on every tick.
/// </summary>
public partial class Smoke
{
    private int _edgeChecks;

    private async Task RangeEdgeScript()
    {
        foreach (var (playerId, opponentId, stance) in new[] { ("ghost", "anvil", Stance.Orthodox), ("anvil", "ghost", Stance.Southpaw) })
        {
            await Timed($"range-edge/{playerId}-{opponentId}", () => EdgeOfReach(playerId, opponentId, stance));
        }

        GameSession.AiOverride = null;
        AiSwitch.Enabled = false;
        GD.Print($"SMOKE: range-edge ok ({_edgeChecks} per-tick checks)");
    }

    private async Task EdgeOfReach(string playerId, string opponentId, Stance stance)
    {
        AiSwitch.Enabled = true; // before the ring is built: the CPU's head-reach table is built at setup
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0 };
        (GameSession.PlayerId, GameSession.OpponentId) = (playerId, opponentId);
        await ReloadMain(stance, stance);
        (HitReactionSwitch.Enabled, FootworkSwitch.Enabled) = (true, true);
        var (fight, ctl) = (_main!.GetNode<FightController>("Fight"), _main.GetNode<OpponentController>("OpponentFootwork"));
        var (player, cpu) = (_main.GetNode<Node3D>("PlayerFighter"), _main.GetNode<Node3D>("OpponentFighter"));
        var (roster, tuning, bout) = (GameSession.Roster, GameSession.HitReaction, fight.Bout);
        FighterInput next = default;
        bout.CpuInputOverride = _ =>
        {
            var press = next;
            next = default;
            return press;
        };

        // The player's head-reach limit is the one the rule used on the tick the punch started.
        var rule = fight.Fighter.HeadReach!;
        var askedLimit = double.NaN;
        fight.Fighter.HeadReach = (move, gap) =>
        {
            askedLimit = fight.HeadReachLimit(move);
            return rule(move, gap);
        };

        async Task Throw(bool playerThrows, StringName action, FighterState kind, bool body, double inside)
        {
            var thrower = playerThrows ? bout.Player : bout.Cpu;
            var struckDef = roster.FindOrFirst(playerThrows ? opponentId : playerId);
            var surface = BodySurface.Build(roster.Body, struckDef.Look, roster.BaseHeight, roster.BaseWidth);
            var (attacker, struckRoot, facing) = playerThrows ? (player, cpu, 1.0) : (cpu, player, -1.0);
            var gap = thrower.EffectiveReachM(kind) - inside;
            var who = $"{(playerThrows ? playerId : opponentId)}->{struckDef.Id} {(playerThrows ? "player" : "CPU")} {kind} {(body ? "body" : "head")} at gap {gap:0.0000}";

            // Both boxers at rest (also past the reset after the last punch), then the exact gap and time for the bounce and stride to settle.
            await WaitUntil(() => bout.Player.State == FighterState.Idle && bout.Cpu.State == FighterState.Idle && Still(fight.LastReaction) && Still(ctl.LastReaction), 180, $"{who}: both boxers at rest");
            bout.PlacePlayerAtGap(gap);
            await Frames(30);

            var side = StanceRules.PunchSide(kind, stance) == BodySide.Left ? "L" : "R";
            var glove = attacker.GetNode<MeshInstance3D>("Glove" + side);
            if (!playerThrows)
            {
                next = new FighterInput(JabPressed: kind == FighterState.Jab, CrossPressed: kind == FighterState.Cross, BodyHeld: body);
            }
            else
            {
                if (body)
                {
                    Input.ActionPress(InputActions.FightBody);
                }

                Input.ActionPress(action);
            }

            var (started, lands, contacts) = (false, true, 0);
            var (limit, closest, stretchSeen) = (double.NaN, double.MaxValue, 0.0);
            for (var f = 0; f < 90; f++)
            {
                await NextFrame();
                Input.ActionRelease(action);
                if (thrower.State != kind)
                {
                    if (started)
                    {
                        break;
                    }

                    continue;
                }

                if (!started)
                {
                    started = true;
                    Input.ActionRelease(InputActions.FightBody); // only now: the body key's level is read on the tick the punch starts
                    limit = body ? double.NaN : playerThrows ? askedLimit : ctl.HeadReach!.LimitOf(kind);
                    lands = body || gap <= limit + 1e-9;
                }

                Expect(Math.Abs(bout.Gap - gap) < 1e-9 && thrower.PunchInReach, $"{who}: the gap is {bout.Gap:0.0000} or the punch is out of rule reach");

                var struck = playerThrows ? ctl.Struck : fight.Struck;
                var half = ((SphereMesh)glove.Mesh).Radius * glove.Transform.Basis.Y.Length();
                var front = playerThrows ? FrontX(glove) : glove.GlobalPosition.X - (Math.Abs(glove.Transform.Basis.Y.Normalized().X) * half);
                double Inside(double depth) => facing * (front - (struckRoot.Position.X - (facing * depth))); // negative: short of; NaN: beside the part

                var sunk = Inside(surface.DeepestDepth(glove.GlobalPosition.Y, struck));
                Expect(!(sunk > tuning.Contact.PenetrationToleranceM + 0.01), $"{who}: the glove front is {sunk:0.000} m inside the body on frame {f}");

                var upper = attacker.GetNode<Node3D>("UpperArm" + side).Transform.Basis.Y.Length();
                var fore = attacker.GetNode<Node3D>("Forearm" + side).Transform.Basis.Y.Length();
                Expect(Math.Abs(upper - fore) < 1e-4f && upper <= 1f + (float)tuning.Contact.MaxArmStretch + 1e-4f, $"{who}: the arm limbs stretch by {upper - 1f:0.0000} and {fore - 1f:0.0000}");
                stretchSeen = Math.Max(stretchSeen, upper - 1.0);

                var error = Inside(surface.Depth(body ? StruckPart.Torso : StruckPart.Head, glove.GlobalPosition.Y, struck));
                if (thrower.Phase == MovePhase.Active && !double.IsNaN(error))
                {
                    closest = Math.Min(closest, -error);
                }

                if ((playerThrows ? bout.PlayerStrike : bout.CpuStrike) is { } strike)
                {
                    contacts++;

                    // As SmokeContact and AC36: a head punch may end aim.maxShortfallM short (the head-reach rule), a body punch must touch.
                    var shortAllowed = (body ? tuning.Contact.TouchToleranceM : tuning.Aim.MaxShortfallM) + 0.01;
                    Expect(strike.Outcome == HitOutcome.Landed && error <= tuning.Contact.PenetrationToleranceM + 0.01 && -error <= shortAllowed, $"{who}: {strike.Outcome}, on the contact tick the glove front is {error:0.0000} m inside (negative: short of)");
                }

                _edgeChecks++;
            }

            Expect(started && contacts == (lands ? 1 : 0), $"{who}: started {started}, {contacts} contacts (head-reach limit {limit:0.0000})");

            // Design 4b: well beyond the head-reach limit the arm is at its stretch cap and the glove stops short of the face.
            if (!lands && gap > limit + 0.05)
            {
                Expect(stretchSeen >= tuning.Contact.MaxArmStretch - 0.01 && closest > tuning.Contact.TouchToleranceM, $"{who}: the short miss stretches {stretchSeen:0.000} and ends {closest:0.000} m short");
            }

            GD.Print($"SMOKE: range-edge {who}: {(lands ? "lands" : "short miss")}, limit {limit:0.0000}, closest {closest:0.0000} m short");
        }

        foreach (var (action, kind) in new[]
        {
            (InputActions.FightJab, FighterState.Jab), (InputActions.FightCross, FighterState.Cross), (InputActions.FightLeadHook, FighterState.LeadHook),
            (InputActions.FightRearHook, FighterState.RearHook), (InputActions.FightLeadUppercut, FighterState.LeadUppercut), (InputActions.FightRearUppercut, FighterState.RearUppercut),
        })
        {
            foreach (var (body, inside) in new[] { (false, 0.0), (false, 0.01), (true, 0.0), (true, 0.01) })
            {
                await Throw(true, action, kind, body, inside);
                if (kind is FighterState.Jab or FighterState.Cross)
                {
                    await Throw(false, action, kind, body, inside);
                }
            }
        }
    }
}
