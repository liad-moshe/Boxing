using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The health HUD of the smoke test (issue #51 slice F2, docs/specs/health-ko-points.md AC-F2-6). Every earlier script runs with health off (as the build before F2); this one switches it on
/// for its own rings. Damage, KO and the decision are Core tests; here the real engine checks the layout of the bars, clock and end text, the fill widths, the end texts for each result,
/// the hidden state when health is off and a clean New Game.
/// </summary>
public partial class Smoke
{
    private async Task HealthScript()
    {
        GameSession.RulesOverride = null;
        GameSession.StaminaOverride = null; // the layout checks need the stamina bars the health bars sit above
        var rules = GameSession.Rules;
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0 };
        var (fight, _, _) = await DefenceRing();
        Expect(fight.Bout.PlayerHealth is not null && fight.Bout.CpuHealth is not null, "health is on but a boxer has no health");

        // Layout at 16:9 and 4:3; the clock reads 3:00 on the first frames.
        foreach (var size in new[] { new Vector2I(1280, 720), new Vector2I(960, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            CheckHealthLayout(fight, $"{size.X}x{size.Y} start");
            Expect(fight.HealthHud.Clock.Text == "3:00", $"the clock reads {fight.HealthHud.Clock.Text} at the start");
            Expect(!fight.HealthHud.EndText.Visible, "the end text shows at the start");
        }

        // A scripted fight that lands punches both ways: every sampled frame the fills are share x bar width.
        await GoToGap(fight, 0.9);
        fight.Bout.CpuInputOverride = view => view.Tick % 25 == 5 ? new FighterInput(JabPressed: true) : default;
        for (var i = 0; i < 150; i++)
        {
            if (i % 12 == 0)
            {
                await Tap(InputActions.FightJab);
            }

            await NextFrame();
            CheckHealthFills(fight, $"fight frame {i}");
        }

        Expect(fight.Bout.CpuHealth!.Current < rules.Health.Max && fight.Bout.PlayerHealth!.Current < rules.Health.Max, "the scripted fight did not hurt both boxers");
        Expect(fight.Bout.Result is null, "the scripted fight ended early");

        // The end text for each result, on a short round (1 s) so the decisions come quickly.
        var shortRules = rules with { BoutEnd = new BoutEndTuning(1) };
        var cases = new (string Name, Action<Bout> Setup, string[] Lines)[]
        {
            ("player KO", b => b.CpuHealth!.Set(0), new[] { "KO - YOU WIN", "RT", "Esc: menu" }),
            ("CPU KO", b => b.PlayerHealth!.Set(0), new[] { "KO - CPU WINS", "RT", "Esc: menu" }),
            ("double KO", b => { b.PlayerHealth!.Set(0); b.CpuHealth!.Set(0); }, new[] { "DOUBLE KO - DRAW", "RT", "Esc: menu" }),
            ("player points", b => b.SetPunchPoints(5, 3), new[] { "YOU WIN ON POINTS", "10-9   Punch points: YOU 5 - CPU 3", "Esc: menu" }),
            ("CPU points", b => b.SetPunchPoints(2, 4), new[] { "CPU WINS ON POINTS", "10-9   Punch points: YOU 2 - CPU 4", "Esc: menu" }),
            ("draw", b => b.SetPunchPoints(4, 4), new[] { "DRAW", "10-10   Punch points: YOU 4 - CPU 4", "Esc: menu" }),
        };
        foreach (var (name, setup, lines) in cases)
        {
            GameSession.RulesOverride = shortRules;
            await ReloadMain(Stance.Orthodox, Stance.Orthodox);
            var ring = _main!.GetNode<FightController>("Fight");
            Expect(!ring.HealthHud.EndText.Visible, $"{name}: the end text shows before the end");
            setup(ring.Bout);
            await WaitUntil(() => ring.Bout.Result is not null, 300, $"{name}: the bout to end");
            await Frames(3);
            var end = ring.Bout.Result!.Value.EndTick;
            var expected = new[] { lines[0], lines[1] == "RT" ? $"Round time {end / 3600}:{end / 60 % 60:00}" : lines[1], lines[2] };
            Expect(ring.HealthHud.EndText.Visible, $"{name}: no end text");
            Expect(ring.HealthHud.EndText.Text.Split('\n').AsSpan().SequenceEqual(expected), $"{name}: the end text reads [{ring.HealthHud.EndText.Text.Replace("\n", " / ", StringComparison.Ordinal)}]");

            // R7: every fight key does nothing once the bout is over.
            var x = ring.Fighter.X;
            var state = ring.Fighter.State;
            Input.ActionPress(InputActions.FightForward);
            Input.ActionPress(InputActions.FightJab);
            await Frames(10);
            Input.ActionRelease(InputActions.FightForward);
            Input.ActionRelease(InputActions.FightJab);
            Expect(ring.Fighter.X == x && ring.Fighter.State == state, $"{name}: the player still moved after the end");
            CheckHealthFills(ring, name);
        }

        // New Game after an ended bout: full bars, the clock at 3:00, no end text, and the keys work.
        GameSession.RulesOverride = null;
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var again = _main!.GetNode<FightController>("Fight");
        var hud = again.HealthHud;
        Expect(Math.Abs(hud.You.Fill.Size.X - hud.You.Back.Size.X) <= 1f && Math.Abs(hud.Cpu.Fill.Size.X - hud.Cpu.Back.Size.X) <= 1f, "a new ring's health bars are not full");
        Expect(hud.Clock.Text == "3:00" && !hud.EndText.Visible, "a new ring does not start at 3:00 with no end text");
        var startX = again.Fighter.X;
        Input.ActionPress(InputActions.FightForward);
        await Frames(20);
        Input.ActionRelease(InputActions.FightForward);
        Expect(again.Fighter.X > startX, "the fight keys do not work in the new ring");

        // health.enabled false: bars, clock and end text are hidden, and no health exists.
        GameSession.RulesOverride = rules with { Health = rules.Health with { Enabled = false } };
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var off = _main!.GetNode<FightController>("Fight");
        await Frames(3);
        Expect(off.Bout.PlayerHealth is null && off.Bout.Result is null, "health disabled but a health bar value exists");
        Expect(!off.HealthHud.You.Back.Visible && !off.HealthHud.Cpu.Fill.Visible && !off.HealthHud.Clock.Visible && !off.HealthHud.EndText.Visible, "health disabled but a bar, the clock or the end text is visible");

        GameSession.AiOverride = null;
        GameSession.StaminaOverride = GameSession.Stamina with { Enabled = false };
        GameSession.RulesOverride = rules with { Health = rules.Health with { Enabled = false } };
        AiSwitch.Enabled = false;
        GetWindow().Size = new Vector2I(1280, 720);
        GD.Print("SMOKE: health ok");
    }

    /// <summary>AC-F2-6 layout: the bars in the outer thirds, above the stamina line, the clock in the middle third above the Contact, Combo and Hit text, and no two HUD rects overlap.</summary>
    private void CheckHealthLayout(FightController fight, string when)
    {
        var width = fight.GetViewport().GetVisibleRect().Size.X;
        var you = fight.HealthHud.You;
        var cpu = fight.HealthHud.Cpu;
        Expect(you.Back.Visible && cpu.Back.Visible && fight.HealthHud.Clock.Visible, $"{when}: a health bar or the clock is hidden");
        Expect(you.Back.Position.X >= 0f && you.Back.Position.X + you.Back.Size.X <= (width / 3f) + 0.5f, $"{when}: the YOU health bar is not inside the left third of {width}");
        Expect(cpu.Back.Position.X >= (2f * width / 3f) - 0.5f && cpu.Back.Position.X + cpu.Back.Size.X <= width + 0.5f, $"{when}: the CPU health bar is not inside the right third of {width}");
        Expect(you.Back.Position.X + you.Back.Size.X < cpu.Back.Position.X, $"{when}: the YOU health bar is not left of the CPU one");
        var clock = fight.HealthHud.Clock;
        Expect(clock.Position.X >= (width / 3f) - 0.5f && clock.Position.X + clock.Size.X <= (2f * width / 3f) + 0.5f, $"{when}: the clock is not inside the middle third");
        var text = new[] { fight.ContactLabel, fight.ComboLabel, fight.HitTakenLabel };
        foreach (var label in text)
        {
            Expect(clock.Position.Y + clock.Size.Y <= label.Position.Y + 0.5f, $"{when}: the clock overlaps {label.Name} (clock bottom {clock.Position.Y + clock.Size.Y}, label top {label.Position.Y})");
        }

        var rects = new List<(string Name, Rect2 Rect)> { ("clock", new Rect2(clock.Position, clock.Size)) };
        foreach (var (side, health, stamina) in new[] { ("YOU", you, fight.StaminaHud.You), ("CPU", cpu, fight.StaminaHud.Cpu) })
        {
            Expect(health.Back.Size.Y >= stamina.Back.Size.Y, $"{when}: the {side} health bar is shorter than the stamina bar");
            Expect(Math.Abs(health.Back.Size.X - stamina.Back.Size.X) <= 0.5f && Math.Abs(health.Back.Position.X - stamina.Back.Position.X) <= 0.5f, $"{when}: the {side} health bar is not the stamina bar's width");
            Expect(health.Back.Position.Y + health.Back.Size.Y <= stamina.Tag.Position.Y + 0.5f && health.Back.Position.Y + health.Back.Size.Y <= stamina.Word.Position.Y + 0.5f, $"{when}: the {side} health bar is not above the tag and word line");
            rects.Add(($"{side} health", new Rect2(health.Back.Position, health.Back.Size)));
            rects.Add(($"{side} stamina", new Rect2(stamina.Back.Position, stamina.Back.Size)));
            rects.Add(($"{side} tag", new Rect2(stamina.Tag.Position, stamina.Tag.Size)));
            rects.Add(($"{side} word", new Rect2(stamina.Word.Position, stamina.Word.Size)));
        }

        for (var i = 0; i < rects.Count; i++)
        {
            for (var j = i + 1; j < rects.Count; j++)
            {
                Expect(!rects[i].Rect.Intersects(rects[j].Rect), $"{when}: HUD rects {rects[i].Name} and {rects[j].Name} overlap");
            }
        }
    }

    /// <summary>AC-F2-6 fills: each fill is share x bar width (+-1 px); the clock text is the Core text of the remaining time.</summary>
    private static void CheckHealthFills(FightController fight, string when)
    {
        var hud = fight.HealthHud;
        foreach (var (view, health) in new[] { (hud.You, fight.Bout.PlayerHealth!), (hud.Cpu, fight.Bout.CpuHealth!) })
        {
            Expect(Math.Abs(view.Fill.Size.X - (float)(health.Share * view.Back.Size.X)) <= 1f, $"{when}: health fill {view.Fill.Size.X} but share {health.Share:0.000} x width {view.Back.Size.X}");
        }

        Expect(hud.Clock.Text == fight.Bout.ClockText, $"{when}: the clock reads {hud.Clock.Text} but the bout says {fight.Bout.ClockText}");
    }
}
