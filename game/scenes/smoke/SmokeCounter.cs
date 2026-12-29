using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// Slice F4 AC22.5 (docs/specs/overcommit-counters.md R5): the "Counter!" and "CPU Counter!" text in the real engine. Every earlier section ran without overcommit, as the
/// build before F4. The rules are Core tests; here a scripted CPU (<see cref="Bout.CpuInputOverride"/>) and the player's keys make a Counter each way, and the hits that are none.
/// </summary>
public partial class Smoke
{
    private FighterInput _scripted;

    private async Task CounterScript()
    {
        GameSession.OvercommitEnabled = true;
        GameSession.RulesOverride = null; // health on: the layout check needs the bars, the clock and the end text
        GameSession.StaminaOverride = null;
        GameSession.AiOverride = GameSession.Ai with { AttackChance = 0, GuardChance = 0, SlipChance = 0 };

        await Timed("counter/player", () => CounterBy(byPlayer: true));
        await Timed("counter/cpu", () => CounterBy(byPlayer: false));
        await Timed("counter/none", NoCounterHits);
        await Timed("counter/layout", CounterLayout);

        GameSession.OvercommitEnabled = false;
        GameSession.AiOverride = null;
        GameSession.StaminaOverride = GameSession.Stamina with { Enabled = false };
        GameSession.RulesOverride = GameSession.Rules with { Health = GameSession.Rules.Health with { Enabled = false } };
        AiSwitch.Enabled = false;
        GetWindow().Size = new Vector2I(1280, 720);
        GD.Print("SMOKE: counter ok");
    }

    /// <summary>A new ring with the boxers close in, the CPU doing only what <see cref="_scripted"/> says (once per set value).</summary>
    private async Task<FightController> CounterRing()
    {
        var (fight, _, _) = await DefenceRing();
        _scripted = default;
        fight.Bout.CpuInputOverride = _ =>
        {
            var input = _scripted;
            _scripted = _scripted with { JabPressed = false, RearHookPressed = false, SlipLeftPressed = false };
            return input;
        };

        // Close enough for a head jab to touch (Design 3a), with room for the opponent's bounce moving the limit; body punches reach from here too.
        await WalkToGap(fight, Math.Max(GameSession.Moves.MinSeparationM, Math.Min(0.84, fight.HeadReachLimit(FighterState.Jab) - 0.04)));
        await Frames(30);
        return fight;
    }

    /// <summary>Both press on the same tick: one a body jab (Active first), the other a body rear hook, whose Startup the jab meets. The hook then lands as an ordinary hit.</summary>
    private async Task StartTrade(bool jabByPlayer)
    {
        Input.ActionPress(InputActions.FightBody);
        Input.ActionPress(jabByPlayer ? InputActions.FightJab : InputActions.FightRearHook);
        _scripted = jabByPlayer ? new FighterInput(RearHookPressed: true, BodyHeld: true) : new FighterInput(JabPressed: true, BodyHeld: true);
        await NextFrame();
        Input.ActionRelease(InputActions.FightBody);
        Input.ActionRelease(InputActions.FightJab);
        Input.ActionRelease(InputActions.FightRearHook);
    }

    private async Task CounterBy(bool byPlayer)
    {
        var fight = await CounterRing();
        var bout = fight.Bout;
        var label = fight.CounterLabel;
        var text = byPlayer ? "Counter!" : "CPU Counter!";
        var colour = byPlayer ? new Color(1f, 1f, 1f) : FightController.HitTakenColor;
        var ticks = GameSession.Moves.ContactTextFrames;

        Expect(!label.Visible, "the counter label shows before any punch");
        await StartTrade(byPlayer);
        for (var i = 0; (byPlayer ? bout.PlayerStrike : bout.CpuStrike) is null; i++)
        {
            Expect(i < 30 && !label.Visible, $"{text}: no contact, or the label shows before it");
            await NextFrame();
        }

        var strike = (byPlayer ? bout.PlayerStrike : bout.CpuStrike)!.Value;
        Expect(strike.Counter, $"{text}: the jab into the hook's Startup was not a Counter");

        // Visible on the contact tick and the next ticks - 1, then gone; the ordinary hook that lands meanwhile does not replace it.
        var ordinary = 0;
        for (var shown = 1; shown <= ticks; shown++)
        {
            Expect(label.Visible && label.Text == text, $"tick {shown} of the text: label '{label.Text}', visible {label.Visible}");
            Expect(label.GetThemeColor("font_color") == colour, $"{text}: wrong colour {label.GetThemeColor("font_color")}");
            if ((byPlayer ? bout.CpuStrike : bout.PlayerStrike) is { } back)
            {
                Expect(!back.Counter && back.Outcome == HitOutcome.Landed, $"{text}: the hook back was {back.Outcome}, Counter {back.Counter}");
                ordinary++;
            }

            await NextFrame();
        }

        Expect(ordinary == 1, $"{text}: {ordinary} ordinary hits followed, expected 1");
        Expect(!label.Visible, $"{text}: still shown after {ticks} ticks");
    }

    private async Task NoCounterHits()
    {
        var fight = await CounterRing();
        var bout = fight.Bout;
        foreach (var (name, cpu, expected) in new[]
        {
            ("ordinary", default(FighterInput), HitOutcome.Landed),
            ("blocked", new FighterInput(GuardHeld: true), HitOutcome.Blocked),
            ("slipped", new FighterInput(SlipLeftPressed: true), HitOutcome.Slipped),
        })
        {
            await WaitUntil(() => bout.Player.State == FighterState.Idle && bout.Cpu.State == FighterState.Idle, 120, $"{name}: both at rest");
            _scripted = expected == HitOutcome.Slipped ? default : cpu;
            await Frames(20); // the guard comes up; the reset after the last punch ends
            if (expected == HitOutcome.Slipped)
            {
                _scripted = cpu;
            }

            await Tap(InputActions.FightJab);
            var strikes = new List<Strike>();
            for (var i = 0; i < 40; i++)
            {
                if (bout.PlayerStrike is { } strike)
                {
                    strikes.Add(strike);
                }

                Expect(!fight.CounterLabel.Visible, $"{name}: the counter label shows '{fight.CounterLabel.Text}'");
                await NextFrame();
            }

            Expect(strikes.Count == 1 && strikes[0].Outcome == expected && !strikes[0].Counter, $"{name}: strikes [{string.Join(", ", strikes)}]");
            _scripted = default;
        }
    }

    /// <summary>A CPU Counter that ends the fight, so every HUD text is on screen at once: at 16:9, 4:3 and the game's default window nothing overlaps the counter text.</summary>
    private async Task CounterLayout()
    {
        foreach (var size in new[] { new Vector2I(1280, 720), new Vector2I(960, 720), new Vector2I(1152, 648) })
        {
            GetWindow().Size = size;
            var fight = await CounterRing();
            fight.Bout.PlayerHealth!.Set(0.01);
            await StartTrade(jabByPlayer: false);
            await WaitUntil(() => fight.Bout.Result is not null, 30, "the CPU Counter to end the fight");
            await Frames(3);
            var label = fight.CounterLabel;
            var when = $"{size.X}x{size.Y}";
            Expect(label.Visible && label.Text == "CPU Counter!" && fight.HealthHud.EndText.Visible, $"{when}: after the ending Counter the label reads '{label.Text}' (visible {label.Visible})");

            var counter = TextRect(label, label.Text);
            var others = new List<(string Name, Rect2 Rect)>
            {
                ("clock", TextRect(fight.HealthHud.Clock, fight.HealthHud.Clock.Text)),
                ("contact text", TextRect(fight.ContactLabel, "Contact: Lead Uppercut")),
                ("combo text", TextRect(fight.ComboLabel, "Combo: Jab to the Head, Jab to the Body")),
                ("hit text", TextRect(fight.HitTakenLabel, "Hit by CPU: Lead Uppercut")),
                ("end text", TextRect(fight.HealthHud.EndText, fight.HealthHud.EndText.Text)),
                ("aim text", new Rect2(fight.AimLabel.Position, fight.AimLabel.Size)),
                ("hint", new Rect2(fight.HintLabel.Position, fight.HintLabel.Size)),
            };
            foreach (var (side, health, stamina) in new[] { ("YOU", fight.HealthHud.You, fight.StaminaHud.You), ("CPU", fight.HealthHud.Cpu, fight.StaminaHud.Cpu) })
            {
                others.Add(($"{side} health", new Rect2(health.Back.Position, health.Back.Size)));
                others.Add(($"{side} stamina", new Rect2(stamina.Back.Position, stamina.Back.Size)));
                others.Add(($"{side} tag", new Rect2(stamina.Tag.Position, stamina.Tag.Size)));
                others.Add(($"{side} word", new Rect2(stamina.Word.Position, stamina.Word.Size)));
            }

            foreach (var (name, rect) in others)
            {
                Expect(!counter.Intersects(rect), $"{when}: the counter text {counter} overlaps the {name} {rect}");
            }

            var end = others.Find(o => o.Name == "end text").Rect;
            var aim = others.Find(o => o.Name == "aim text").Rect;
            Expect(!end.Intersects(aim) && end.Position.Y >= counter.End.Y, $"{when}: the end text {end} is not between the counter text and the aim label {aim}");
            GD.Print($"SMOKE: counter layout {when}: counter {counter}, end text {end}");
        }
    }

    /// <summary>The rectangle the glyphs of a horizontally centred label take with this text, top-aligned in the label (the label itself spans the window).</summary>
    private static Rect2 TextRect(Label label, string text)
    {
        var before = label.Text;
        label.Text = text;
        var size = label.GetMinimumSize();
        label.Text = before;
        return new Rect2(label.Position.X + ((label.Size.X - size.X) / 2f), label.Position.Y, size.X, size.Y);
    }
}
