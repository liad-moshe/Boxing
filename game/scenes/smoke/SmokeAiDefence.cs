using System;
using System.Linq;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The defence part of the smoke test (issue #35 step 2, docs/specs/ai-opponent.md AC24), best effort and small: the player's held guard against a CPU One-Two to the
/// head, a slip against a CPU jab, and a scripted guarding CPU against the player's head jab. The full outcome table is a Core test (DefenceRulesTests); here the real
/// engine checks the texts, that a defended punch gives no reaction and no camera push-in, and that nothing changes the fighters' rules.
/// </summary>
public partial class Smoke
{
    private async Task AiDefenceScript()
    {
        var shipped = GameSession.Ai;
        foreach (var plan in new[] { "One-Two", "Jab" })
        {
            GameSession.AiOverride = shipped with { AttackChance = 1, Plans = shipped.Plans.Where(p => p.Name == plan).ToList() };
            await Timed($"ai-defence/{plan}", () => plan == "One-Two" ? PlayerGuardsOneTwo() : PlayerSlipsJab());
        }

        // A scripted guard stands in for the CPU here, so the real brain's own defences (step 3) are off for this one.
        GameSession.AiOverride = shipped with { AttackChance = 0, GuardChance = 0, SlipChance = 0 };
        await Timed("ai-defence/cpu-guards", CpuGuardsJab);
        GameSession.AiOverride = null;
        AiSwitch.Enabled = false;
        GD.Print("SMOKE: ai-defence ok");
    }

    private async Task<(FightController Fight, FightCamera Camera, OpponentController Controller)> DefenceRing(Stance cpuStance = Stance.Orthodox)
    {
        GameSession.PlayerId = "anvil";
        GameSession.OpponentId = "ghost";
        AiSwitch.Enabled = true; // before the ring is built: the CPU's head-reach table is built at setup (step 4)
        await ReloadMain(Stance.Orthodox, cpuStance);
        HitReactionSwitch.Enabled = true;
        FootworkSwitch.Enabled = true;
        var main = _main!;
        var camera = main.GetNode<FightCamera>("Camera");
        camera.ResetPeak();
        return (main.GetNode<FightController>("Fight"), camera, main.GetNode<OpponentController>("OpponentFootwork"));
    }

    private static bool Still(ReactionPose pose) => pose.HeadPitchDeg == 0 && pose.HeadYawDeg == 0 && pose.TorsoPitchDeg == 0 && pose.RockBackH == 0;

    /// <summary>A held guard: both head punches of the CPU's One-Two are Blocked, with the texts, no reaction of the player and no hit.</summary>
    private async Task PlayerGuardsOneTwo()
    {
        var (fight, camera, _) = await DefenceRing();
        Input.ActionPress(InputActions.FightGuard);
        var texts = new System.Collections.Generic.List<string>();
        for (var i = 0; i < 900 && texts.Count < 2; i++)
        {
            await NextFrame();
            Expect(Still(fight.LastReaction), "the player reacted although the guard blocked");
            Expect(fight.Bout.CpuHit is null, "a blocked CPU punch counted as a hit");
            if (fight.Bout.CpuStrike is { } strike)
            {
                Expect(strike.Outcome == HitOutcome.Blocked && fight.Bout.Player.State == FighterState.Guarding, $"CPU {strike.Kind} was {strike.Outcome}");
                texts.Add(fight.HitTakenLabel.Text);
                Expect(fight.HitTakenLabel.Visible, "the blocked text is not shown");
            }
        }

        Input.ActionRelease(InputActions.FightGuard);
        Expect(texts.SequenceEqual(new[] { "You blocked: Jab", "You blocked: Cross" }), $"the guard texts were [{string.Join(", ", texts)}]");
        await Frames(10);
        Expect(!fight.ContactLabel.Visible && camera.PeakPushInM == 0, "a blocked CPU punch showed the player's Contact text or pushed the camera in");
    }

    /// <summary>A slip pressed as the CPU's jab starts: its Active window covers the contact tick, so the jab is Slipped and nothing hits.</summary>
    private async Task PlayerSlipsJab()
    {
        var (fight, _, _) = await DefenceRing();
        var bout = fight.Bout;
        var pressed = false;
        string? text = null;
        for (var i = 0; i < 900 && text is null; i++)
        {
            await NextFrame();
            if (!pressed && bout.Cpu.State == FighterState.Jab && bout.Cpu.Phase == MovePhase.Startup && bout.Cpu.PhaseFrame == 1)
            {
                pressed = true;
                Input.ActionPress(InputActions.FightSlipLeft);
            }
            else if (pressed)
            {
                Input.ActionRelease(InputActions.FightSlipLeft);
            }

            Expect(Still(fight.LastReaction) && bout.CpuHit is null, "the slipped jab hit the player");
            if (bout.CpuStrike is { } strike)
            {
                Expect(strike.Outcome == HitOutcome.Slipped, $"the CPU jab was {strike.Outcome} with the slip pressed as it started");
                text = fight.HitTakenLabel.Text;
            }
        }

        Expect(text == "You slipped: Jab", $"the slip text was '{text}'");
    }

    /// <summary>A scripted guarding CPU (the real one defends from step 3): the player's head jab reads "Blocked: Jab", the CPU does not react, the camera does not push in.</summary>
    private async Task CpuGuardsJab()
    {
        var (fight, camera, controller) = await DefenceRing();
        fight.Bout.CpuInputOverride = _ => new FighterInput(GuardHeld: true);
        var impacts = 0;
        var contacts = 0;
        fight.ImpactLanded += _ => impacts++;
        fight.ContactLanded += _ => contacts++;
        await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro");
        camera.ResetPeak();
        await WalkToGap(fight, fight.HeadReachLimit(FighterState.Jab) - 0.05);
        await WaitUntil(() => fight.Bout.Cpu.State == FighterState.Guarding, 20, "the CPU guard");
        await Tap(InputActions.FightJab);
        for (var i = 0; i < 30 && fight.ContactLabel.Text != "Blocked: Jab"; i++)
        {
            await NextFrame();
        }

        Expect(fight.ContactLabel.Visible && fight.ContactLabel.Text == "Blocked: Jab", $"the Contact label read '{fight.ContactLabel.Text}'");
        Expect(fight.LastPlayerOutcome == HitOutcome.Blocked, "the player's outcome was not Blocked");
        for (var i = 0; i < 40; i++)
        {
            await NextFrame();
            Expect(Still(controller.LastReaction), "the guarding CPU reacted to a blocked jab");
        }

        Expect(impacts == 0 && contacts == 0 && camera.PeakPushInM == 0, $"a blocked jab raised ImpactLanded {impacts}x, ContactLanded {contacts}x or pushed the camera in ({camera.PeakPushInM})");
    }
}
