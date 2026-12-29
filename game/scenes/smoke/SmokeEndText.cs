using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// Issue #57: every end-of-bout text fits inside the window and overlaps no other HUD text, bar or clock, at narrow and wide windows, also when the window is
/// resized while the text is showing.
/// </summary>
public partial class Smoke
{
    /// <summary>The window sizes of issue #57; the last step shrinks the window again while the text is showing.</summary>
    private static readonly Vector2I[] EndTextSizes = { new(800, 600), new(960, 720), new(1024, 768), new(1280, 720), new(1920, 1080), new(800, 600) };

    private async Task EndTextScript()
    {
        GameSession.StaminaOverride = null; // the bars, tags and words are part of the layout
        GameSession.RulesOverride = null;
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0, GuardChance = 0, SlipChance = 0 };
        var rules = GameSession.Rules;
        var shortRules = rules with { BoutEnd = new BoutEndTuning(1) };
        var decimalRules = shortRules with { Scoring = shortRules.Scoring with { JabWeight = 1.5 } }; // the longest format: "120.5"
        var cases = new (string Title, HealthRules Rules, Action<Bout> Setup)[]
        {
            ("KO - YOU WIN", shortRules, b => b.CpuHealth!.Set(0)),
            ("KO - CPU WINS", shortRules, b => b.PlayerHealth!.Set(0)),
            ("DOUBLE KO - DRAW", shortRules, b => { b.PlayerHealth!.Set(0); b.CpuHealth!.Set(0); }),
            ("YOU WIN ON POINTS", shortRules, b => b.SetPunchPoints(120, 101)),
            ("CPU WINS ON POINTS", shortRules, b => b.SetPunchPoints(101, 120)),
            ("DRAW", shortRules, b => b.SetPunchPoints(100, 100)),
            ("YOU WIN ON POINTS", decimalRules, b => b.SetPunchPoints(120.5, 100.5)),
            ("DRAW", decimalRules, b => b.SetPunchPoints(100.5, 100.5)),
        };

        var failures = new List<string>();
        foreach (var (title, caseRules, setup) in cases)
        {
            GameSession.RulesOverride = caseRules;
            GetWindow().Size = EndTextSizes[0]; // the bout ends in a narrow window
            var (fight, _, _) = await DefenceRing();
            setup(fight.Bout);
            await WaitUntil(() => fight.Bout.Result is not null, 300, $"{title}: the bout to end");
            foreach (var size in EndTextSizes)
            {
                GetWindow().Size = size;
                await Frames(3);
                CheckEndTextLayout(fight, title, size, failures);
            }
        }

        Expect(failures.Count == 0, $"{failures.Count} end text layout failures:\n{string.Join('\n', failures)}");

        GameSession.AiOverride = null;
        GameSession.StaminaOverride = GameSession.Stamina with { Enabled = false };
        GameSession.RulesOverride = rules with { Health = rules.Health with { Enabled = false } };
        AiSwitch.Enabled = false;
        GetWindow().Size = new Vector2I(1280, 720);
        GD.Print("SMOKE: end text ok");
    }

    private void CheckEndTextLayout(FightController fight, string title, Vector2I size, List<string> failures)
    {
        var label = fight.HealthHud.EndText;
        var when = $"{title} at {size.X}x{size.Y}";
        var view = fight.GetViewport().GetVisibleRect().Size;
        Expect(view == new Vector2(size.X, size.Y), $"{when}: the viewport is {view}");
        Expect(label.Visible && label.Text == string.Join('\n', fight.Bout.EndLines!) && label.Text.StartsWith(title + "\n", StringComparison.Ordinal), $"{when}: the end text reads [{label.Text}] (visible {label.Visible})");

        var end = TextRect(label, label.Text);
        var outline = label.GetThemeConstant("outline_size");
        var fontSize = label.GetThemeFontSize("font_size");
        if (end.Position.X < outline || end.End.X > view.X - outline || end.End.Y > view.Y)
        {
            failures.Add($"{when}: the end text {end} (font {fontSize}) does not fit");
        }

        // Where 56 pt fits (16:9 at 1280 and wider) the text keeps its size.
        if (size.X >= 1280 && fontSize != 56)
        {
            failures.Add($"{when}: the end text shrank to font {fontSize}");
        }

        foreach (var (name, rect) in HudRects(fight))
        {
            if (end.Intersects(rect))
            {
                failures.Add($"{when}: the end text {end} overlaps the {name} {rect}");
            }
        }
    }

    /// <summary>Every other HUD text, bar and the clock, hidden text labels with their longest wording.</summary>
    private static List<(string Name, Rect2 Rect)> HudRects(FightController fight)
    {
        var rects = new List<(string Name, Rect2 Rect)>
        {
            ("clock", TextRect(fight.HealthHud.Clock, fight.HealthHud.Clock.Text)),
            ("contact text", TextRect(fight.ContactLabel, "Contact: Lead Uppercut")),
            ("combo text", TextRect(fight.ComboLabel, "Combo: Jab to the Head, Jab to the Body")),
            ("hit text", TextRect(fight.HitTakenLabel, "Hit by CPU: Lead Uppercut")),
            ("counter text", TextRect(fight.CounterLabel, "CPU Counter!")),
            ("aim text", new Rect2(fight.AimLabel.Position, fight.AimLabel.Size)),
            ("hint", new Rect2(fight.HintLabel.Position, fight.HintLabel.Size)),
        };
        foreach (var (side, health, stamina) in new[] { ("YOU", fight.HealthHud.You, fight.StaminaHud.You), ("CPU", fight.HealthHud.Cpu, fight.StaminaHud.Cpu) })
        {
            rects.Add(($"{side} health", new Rect2(health.Back.Position, health.Back.Size)));
            rects.Add(($"{side} stamina", new Rect2(stamina.Back.Position, stamina.Back.Size)));
            rects.Add(($"{side} tag", new Rect2(stamina.Tag.Position, stamina.Tag.Size)));
            rects.Add(($"{side} word", new Rect2(stamina.Word.Position, stamina.Word.Size)));
        }

        return rects;
    }
}
