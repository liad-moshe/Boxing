using System;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The hook part of the smoke test (issue #27 step 2, docs/specs/punch-variety-and-pace.md AC29 and AC30; the held-key and out-of-range checks also cover the uppercuts, AC39). The landing numbers (touch, penetration, reaction
/// peaks, both stances, head and body) run in <c>LandedPunches</c> with the hooks included; here: the glove swings out to its own side during Startup, the
/// Contact text names the hook, one hold throws one hook, and a hook out of range shows nothing.
/// </summary>
public partial class Smoke
{
    private async Task HooksScript()
    {
        var tuning = GameSession.HitReaction;
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            var (player, opponent, fight, _) = await Fresh("anvil", "ghost", stance, look: true, footwork: true);
            var moves = GameSession.Moves;
            var fighter = fight.Fighter;

            // AC30 and AC39: held 2 seconds throws exactly one hook (uppercut); out of range there is no Contact text and no reaction.
            ContactImpact? impact = null;
            fight.ImpactLanded += i => impact = i;
            foreach (var (action, state) in new[]
            {
                (InputActions.FightLeadHook, FighterState.LeadHook), (InputActions.FightRearHook, FighterState.RearHook),
                (InputActions.FightLeadUppercut, FighterState.LeadUppercut), (InputActions.FightRearUppercut, FighterState.RearUppercut),
            })
            {
                Input.ActionPress(action);
                var starts = 0;
                for (var i = 0; i < 120; i++)
                {
                    await NextFrame();
                    starts += fighter.State == state && fighter.Phase == MovePhase.Startup && fighter.PhaseFrame == 1 ? 1 : 0;
                    Expect(!fight.ContactLabel.Visible, $"{stance} {state}: a Contact text for a hook out of range");
                }

                Input.ActionRelease(action);
                Expect(starts == 1, $"{stance} {state} held for 2 seconds started {starts} hooks");
                Expect(impact is null, $"{stance} {state}: a hit reaction for a hook out of range");
                await WaitUntil(() => fighter.State == FighterState.Idle, 60, "idle after the held hook");
            }

            // AC29: in range, the glove goes out to its own side during Startup, then lands with the hook's Contact text.
            await WalkToGap(fight, moves.Get(FighterState.LeadHook).ReachM - 0.05);
            foreach (var (action, state, text) in new[] { (InputActions.FightLeadHook, FighterState.LeadHook, "Contact: Lead Hook"), (InputActions.FightRearHook, FighterState.RearHook, "Contact: Rear Hook") })
            {
                await WaitUntil(() => fighter.State == FighterState.Idle && !fight.ContactLabel.Visible, 200, "idle before the hook");
                var side = StanceRules.PunchSide(state, stance) == BodySide.Left ? "GloveL" : "GloveR";
                var glove = player.GetNode<MeshInstance3D>(side);
                var restOut = Math.Abs(glove.GlobalPosition.Z - player.GlobalPosition.Z);
                var def = moves.Get(state);
                impact = null;
                await Tap(action);
                var mostOut = restOut;
                var shown = false;
                for (var i = 0; i < def.TotalFrames + 6 && !(shown && fighter.State == FighterState.Idle); i++)
                {
                    await NextFrame();
                    if (fighter.State == state && fighter.Phase == MovePhase.Startup)
                    {
                        mostOut = Math.Max(mostOut, Math.Abs(glove.GlobalPosition.Z - player.GlobalPosition.Z));
                    }

                    shown |= fight.ContactLabel.Visible && fight.ContactLabel.Text == text;
                }

                Expect(mostOut > restOut + 0.02, $"{stance} {state}: the glove never moved out to its own side in Startup ({mostOut:0.000} vs rest {restOut:0.000})");
                Expect(shown, $"{stance} {state}: the Contact text never read '{text}'");
                Expect(impact is { Part: StruckPart.Head } && impact.Value.Kind == (state == FighterState.LeadHook ? ContactKind.LeadHook : ContactKind.RearHook), $"{stance} {state}: ImpactLanded did not carry the head hook");
                Expect(opponent.Position.X == (float)GameSession.Roster.OpponentX, $"{stance} {state}: the opponent's root moved");
                await Frames(tuning.Reaction.Hook.AttackFrames + tuning.Reaction.Hook.HoldFrames + tuning.Reaction.Hook.ReturnFrames + 6);
            }
        }

        GD.Print("SMOKE: hooks and uppercuts ok (the uppercut landings run in the contact sweep)");
    }
}
