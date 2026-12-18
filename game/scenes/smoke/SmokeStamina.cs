using System;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The stamina bars of the smoke test (issue #48 slice F1, docs/specs/stamina-condition.md AC-F1-6). Every earlier script runs with stamina off (as the build before F1);
/// this one switches it on for its own rings. The spending and condition rules are Core tests; here the real engine checks that the bars exist, sit in the outer thirds,
/// follow the Core meters on every sampled frame, hide when stamina is off and start full after a new ring.
/// </summary>
public partial class Smoke
{
    private async Task StaminaScript()
    {
        GameSession.StaminaOverride = null;
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0 };
        var (fight, _, _) = await DefenceRing();
        Expect(fight.Bout.Player.Stamina is not null && fight.Bout.Cpu.Stamina is not null, "stamina is on but a boxer has no meter");
        var tuning = GameSession.Stamina;

        // Both bars start full and FRESH, at 16:9 and at 4:3.
        foreach (var size in new[] { new Vector2I(1280, 720), new Vector2I(960, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            CheckBars(fight, tuning, $"{size.X}x{size.Y} start");
            Expect(fight.StaminaHud.You.Word.Text == "FRESH" && fight.StaminaHud.Cpu.Word.Text == "FRESH", "a new ring did not start FRESH");
            Expect(Math.Abs(fight.StaminaHud.You.Fill.Size.X - fight.StaminaHud.You.Back.Size.X) <= 1f, "the YOU bar did not start full");
        }

        // A scripted fight that spends stamina: the player taps the jab key, the CPU's scripted input throws a punch every few ticks.
        fight.Bout.CpuInputOverride = view => view.Tick % 7 == 0 ? new FighterInput(JabPressed: true) : default;
        var sawTired = false;
        var sawWord = StaminaCondition.Fresh;
        for (var i = 0; i < 300; i++)
        {
            await Tap(InputActions.FightJab);
            await NextFrame();
            CheckBars(fight, tuning, $"fight frame {i}");
            var condition = fight.Bout.Player.Stamina!.Condition;
            sawTired |= condition != StaminaCondition.Fresh;
            sawWord = condition == StaminaCondition.Fresh ? sawWord : condition;
        }

        Expect(sawTired && sawWord != StaminaCondition.Fresh, "mashing the jab never made the player TIRED");
        Expect(fight.Bout.Cpu.Stamina!.Current < fight.Bout.Cpu.Stamina.Max, "the CPU's punches did not spend its stamina");
        Expect(fight.Bout.Player.Stamina!.Current >= 0 && fight.Bout.Cpu.Stamina.Current >= 0, "stamina went below zero");

        // New Game after a fight: a fresh ring starts full and FRESH again.
        Input.ActionRelease(InputActions.FightJab);
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var again = _main!.GetNode<FightController>("Fight");
        await Frames(3);
        CheckBars(again, tuning, "new ring");
        Expect(again.StaminaHud.You.Word.Text == "FRESH" && again.StaminaHud.Cpu.Word.Text == "FRESH", "the new ring did not start FRESH");
        Expect(Math.Abs(again.StaminaHud.You.Fill.Size.X - again.StaminaHud.You.Back.Size.X) <= 1f, "the new ring's YOU bar was not full");

        // enabled false: both bars hidden and no meters.
        GameSession.StaminaOverride = GameSession.Stamina with { Enabled = false };
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var off = _main!.GetNode<FightController>("Fight");
        await Frames(3);
        Expect(off.Bout.Player.Stamina is null && off.Bout.Cpu.Stamina is null, "stamina disabled but a meter exists");
        Expect(!off.StaminaHud.You.Back.Visible && !off.StaminaHud.Cpu.Back.Visible && !off.StaminaHud.You.Fill.Visible && !off.StaminaHud.Cpu.Word.Visible, "stamina disabled but a bar is visible");

        GameSession.StaminaOverride = GameSession.Stamina with { Enabled = false };
        GameSession.AiOverride = null;
        AiSwitch.Enabled = false;
        GetWindow().Size = new Vector2I(1280, 720);
        GD.Print("SMOKE: stamina ok");
    }

    /// <summary>AC-F1-6 on one sampled frame: layout in the outer thirds, marks, fill width, word.</summary>
    private void CheckBars(FightController fight, StaminaTuning tuning, string when)
    {
        var width = fight.GetViewport().GetVisibleRect().Size.X;
        var you = fight.StaminaHud.You;
        var cpu = fight.StaminaHud.Cpu;
        Expect(you.Back.Visible && cpu.Back.Visible, $"{when}: a stamina bar is hidden");
        Expect(you.Tag.Text == "YOU" && cpu.Tag.Text == "CPU", $"{when}: the bar tags are {you.Tag.Text} / {cpu.Tag.Text}");
        Expect(you.Back.Position.X >= 0f && you.Back.Position.X + you.Back.Size.X <= width / 3f + 0.5f, $"{when}: the YOU bar is not inside the left third of {width}");
        Expect(cpu.Back.Position.X >= (2f * width / 3f) - 0.5f && cpu.Back.Position.X + cpu.Back.Size.X <= width + 0.5f, $"{when}: the CPU bar is not inside the right third of {width}");
        Expect(you.Back.Position.X + you.Back.Size.X < cpu.Back.Position.X, $"{when}: the bars overlap or the YOU bar is not left of the CPU bar");
        foreach (var (view, meter) in new[] { (you, fight.Bout.Player.Stamina!), (cpu, fight.Bout.Cpu.Stamina!) })
        {
            Expect(Math.Abs(view.Fill.Size.X - (float)(meter.Share * view.Back.Size.X)) <= 1f, $"{when}: fill {view.Fill.Size.X} but share {meter.Share:0.000} x width {view.Back.Size.X}");
            Expect(view.Word.Text == meter.Condition.Word(), $"{when}: the word reads {view.Word.Text} but the condition is {meter.Condition}");
            var tired = view.TiredMark.Position.X + (view.TiredMark.Size.X / 2f) - view.Back.Position.X;
            var exhausted = view.ExhaustedMark.Position.X + (view.ExhaustedMark.Size.X / 2f) - view.Back.Position.X;
            Expect(Math.Abs(tired - (float)(tuning.TiredShare * view.Back.Size.X)) <= 1f, $"{when}: the TIRED mark is at {tired}");
            Expect(Math.Abs(exhausted - (float)(tuning.ExhaustedShare * view.Back.Size.X)) <= 1f, $"{when}: the EXHAUSTED mark is at {exhausted}");
        }
    }
}
