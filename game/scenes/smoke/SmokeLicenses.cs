using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// Issue #3: the Licenses menu entry and screen, driven by real key and mouse events through the real scene changes.
/// A stand-in node is made the current scene, so the menu's scene changes replace it and not the smoke.
/// </summary>
public partial class Smoke
{
    private static readonly Vector2I[] LicenseSizes = { new(360, 360), new(360, 640), new(800, 600), new(1280, 720), new(360, 360) };

    private async Task LicensesScript()
    {
        CheckLicenseInputMap();

        // No ring may be left: its Escape handling would change the scene too.
        foreach (var child in GetChildren())
        {
            child.QueueFree();
        }

        _main = null;
        var standIn = new Node { Name = "SmokeStandIn" };
        GetTree().Root.AddChild(standIn);
        GetTree().CurrentScene = standIn;
        GetTree().ChangeSceneToFile(ScenePaths.Menu);

        var menu = await Arrive<Menu>("the menu");
        var items = menu.GetNode("Column").GetChildren().OfType<Button>().Select(b => b.Text).ToArray();
        Expect(items.SequenceEqual(new[] { "New Game", "Licenses", "Exit" }), $"the menu reads {string.Join(", ", items)}");
        Expect(menu.SelectedIndex == (int)MainMenuItem.NewGame, "the menu does not start on New Game");

        var screen = await OpenWithKeyboard();
        CheckLicenseText(screen);
        CheckLicenseScreenControls(screen);
        await CheckLicenseKeys(screen);
        await CheckLicenseMouse(screen);
        await CheckLicenseSizes(screen);

        // Escape, held for about two seconds: one return to the menu, no quit (AC12, AC13).
        await KeyDown(Key.Escape);
        menu = await Arrive<Menu>("the menu after Escape");
        for (var i = 0; i < 40; i++)
        {
            await KeyDown(Key.Escape, echo: true);
        }

        await KeyUp(Key.Escape);
        Expect(GetTree().CurrentScene == menu && menu.SelectedIndex == (int)MainMenuItem.Licenses, "Escape did not return once to the menu with Licenses selected");

        // Enter on the screen is Back (AC12); the screen opens at the top again.
        await KeyTap(Key.Enter);
        screen = await Arrive<LicensesScreen>("Licenses by Enter");
        Expect(screen.Body.GetVScrollBar().Value == 0, "the screen did not open at the top");
        await KeyTap(Key.Enter);
        menu = await Arrive<Menu>("the menu after Enter");
        Expect(menu.SelectedIndex == (int)MainMenuItem.Licenses, "Licenses is not selected after Enter");

        // Click the Licenses item, then click Back (AC7, AC12).
        await Click(menu.GetNode<Button>("Column/Licenses"));
        screen = await Arrive<LicensesScreen>("Licenses by click");
        await Click(screen.Back);
        menu = await Arrive<Menu>("the menu after a click on Back");
        await PumpFrames(5);
        Expect(menu.SelectedIndex == (int)MainMenuItem.Licenses, "Licenses is not selected after clicking Back");

        // The choice is used once: New Game, then back from Character Select (AC14).
        await KeyTap(Key.Up);
        await KeyTap(Key.Enter);
        await Arrive<CharacterSelect>("Character Select");
        await KeyTap(Key.Escape);
        menu = await Arrive<Menu>("the menu after Character Select");
        Expect(menu.SelectedIndex == (int)MainMenuItem.NewGame, "New Game is not selected after Character Select");

        GetTree().CurrentScene = this;
        menu.QueueFree();
        GetWindow().Size = new Vector2I(1280, 720);
        await PumpFrames(3);
        GD.Print("SMOKE: licenses ok");
    }

    /// <summary>AC16.</summary>
    private static void CheckLicenseInputMap()
    {
        foreach (var (action, key) in new[] { ("menu_page_up", Key.Pageup), ("menu_page_down", Key.Pagedown), ("menu_home", Key.Home), ("menu_end", Key.End) })
        {
            Expect(InputMap.HasAction(action), $"{action} is not in the input map");
            var events = InputMap.ActionGetEvents(action);
            Expect(events.Count == 1 && events[0] is InputEventKey e && e.PhysicalKeycode == key, $"{action} is not the physical {key} key");
        }
    }

    private async Task<LicensesScreen> OpenWithKeyboard()
    {
        await KeyTap(Key.Down);
        var start = Time.GetTicksMsec();
        await KeyDown(Key.Enter);
        var screen = await Arrive<LicensesScreen>("Licenses by Down, Enter");
        var took = Time.GetTicksMsec() - start;
        GD.Print($"SMOKE: licenses opened in {took} ms");
        Expect(took < 2000, $"the screen took {took} ms to open");
        for (var i = 0; i < 5; i++)
        {
            await KeyDown(Key.Enter, echo: true);
        }

        await KeyUp(Key.Enter);
        Expect(GetTree().CurrentScene == screen, "a held Enter closed the screen");
        Expect(screen.Body.GetVScrollBar().Value == 0, "the screen did not open at the top");
        Expect(screen.SectionLabel.Text == "Section 1 of 4: Godot Engine", $"the header reads '{screen.SectionLabel.Text}'");
        return screen;
    }

    /// <summary>AC8: the text against the running engine, and the paragraph positions the section jumps use.</summary>
    private static void CheckLicenseText(LicensesScreen screen)
    {
        var text = screen.Body.GetParsedText();
        Expect(text == screen.Document.PlainText, "the screen text is not the document's text");
        Expect(screen.Body.GetParagraphCount() == text.Count(c => c == '\n') + 1, "paragraph count does not match the line breaks");
        Expect(text.Contains(Engine.GetLicenseText(), StringComparison.Ordinal), "Godot's license text is missing");

        var components = Engine.GetCopyrightInfo();
        foreach (var component in components)
        {
            var name = component["name"].AsString();
            Expect(text.Contains(name + "\n", StringComparison.Ordinal), $"component {name} is missing");
            foreach (var part in component["parts"].AsGodotArray())
            {
                var dict = part.AsGodotDictionary();
                var license = dict["license"].AsString();
                Expect(text.Contains("License: " + license + "\n", StringComparison.Ordinal), $"{name}: license id {license} is missing");
                foreach (var line in dict["copyright"].AsStringArray())
                {
                    Expect(text.Contains("Copyright: " + line + "\n", StringComparison.Ordinal), $"{name}: a copyright line is missing");
                }
            }
        }

        var licenses = Engine.GetLicenseInfo();
        foreach (var (id, body) in licenses)
        {
            Expect(text.Contains(id.AsString() + "\n" + body.AsString(), StringComparison.Ordinal), $"license text {id.AsString()} is missing");
        }

        Expect(text.EndsWith(LicenseDocument.DotNetNotice + "\n", StringComparison.Ordinal), "the .NET notice does not end the text");
        Expect(components.Count > 10 && licenses.Count > 3, "the engine reports unexpectedly few notices");
        GD.Print($"SMOKE: licenses text {text.Length} characters, {components.Count} components, {licenses.Count} license texts");

        var (headings, max) = screen.TextLayout();
        Expect(headings[0] == 0 && headings.Zip(headings.Skip(1)).All(p => p.Second > p.First + 50), $"heading positions: {string.Join(", ", headings)}");
        Expect(max > headings[2], "the text does not scroll far enough");

        // Blank lines keep their height.
        var blank = screen.Body.GetParagraphOffset(3) - screen.Body.GetParagraphOffset(2);
        Expect(blank > 10, $"a blank line is {blank} px high");
    }

    private void CheckLicenseScreenControls(LicensesScreen screen)
    {
        var bar = screen.Body.GetVScrollBar();
        Expect(screen.Back.FocusMode == Control.FocusModeEnum.None && screen.Body.FocusMode == Control.FocusModeEnum.None && bar.FocusMode == Control.FocusModeEnum.None, $"a control can take keyboard focus: Back {screen.Back.FocusMode}, Body {screen.Body.FocusMode}, scrollbar {bar.FocusMode}");
        Expect(GetViewport().GuiGetFocusOwner() is null, "something has keyboard focus");
        Expect(bar.IsVisibleInTree() && bar.Size.X >= 12, $"the scrollbar is {bar.Size.X} px wide, visible {bar.IsVisibleInTree()}");
        Expect(screen.Body.GetThemeFontSize("normal_font_size") >= 16 && !screen.Body.BbcodeEnabled, "body font or BBCode setting is wrong");
        Expect(screen.Hint.Text == LicensesScreen.HintText, "the hint is missing");
        Expect(screen.Body.Size.X <= 800 && Mathf.Abs(screen.Body.GetGlobalRect().GetCenter().X - 640) <= 1, $"the text column {screen.Body.GetGlobalRect()} is not at most 800 px and centred");
        Expect(screen.Back.GetThemeStylebox("normal") is StyleBoxFlat box && box.BorderWidthTop > 0, "Back is not drawn as selected");
    }

    /// <summary>AC9 and AC10.</summary>
    private async Task CheckLicenseKeys(LicensesScreen screen)
    {
        var bar = screen.Body.GetVScrollBar();
        var (headings, max) = screen.TextLayout();
        var line = LicenseScroll.LineStep(screen.LineHeight());
        var page = LicenseScroll.PageStep(screen.Body.Size.Y, screen.LineHeight());

        async Task Press(Key key, double expected, int section, string what)
        {
            await KeyTap(key);
            Expect(Math.Abs(bar.Value - expected) <= 1.5, $"{what}: scrolled to {bar.Value}, expected {expected}");
            Expect(screen.SectionLabel.Text == LicenseDocument.SectionLabel(section), $"{what}: the header reads '{screen.SectionLabel.Text}'");
        }

        await Press(Key.Down, line, 0, "Down");
        await Press(Key.Pagedown, bar.Value + page, 0, "PgDn");
        await Press(Key.Right, headings[1], 1, "Right");
        await Press(Key.Right, headings[2], 2, "Right again");
        await Press(Key.Right, Math.Min(headings[3], max), 3, "Right to the notice");
        await Press(Key.Right, Math.Min(headings[3], max), 3, "Right at the last section");
        await Press(Key.End, max, 3, "End");
        Expect(Math.Abs(bar.Value + bar.Page - screen.Body.GetContentHeight()) <= 2, "End does not show the last line");
        var atEnd = bar.Value;
        await Press(Key.Up, atEnd - line, LicenseScroll.CurrentSection(headings, atEnd - line, max), "Up");
        var afterUp = bar.Value;
        await Press(Key.Pageup, afterUp - page, LicenseScroll.CurrentSection(headings, afterUp - page, max), "PgUp");
        await KeyTap(Key.Home);
        await Press(Key.Right, headings[1], 1, "Right from the top");
        await Press(Key.Down, headings[1] + line, 1, "Down within section 2");
        await Press(Key.Left, headings[1], 1, "Left to the section start");
        await Press(Key.Left, 0, 0, "Left to section 1");
        await Press(Key.Left, 0, 0, "Left at the top");
        await Press(Key.Home, 0, 0, "Home");

        // Held keys repeat; Right does not.
        foreach (var (key, step) in new[] { (Key.Down, line), (Key.Pagedown, page) })
        {
            await KeyTap(Key.Home);
            await KeyDown(key);
            for (var i = 0; i < 4; i++)
            {
                await KeyDown(key, echo: true);
            }

            await KeyUp(key);
            Expect(Math.Abs(bar.Value - (5 * step)) <= 3, $"held {key}: scrolled to {bar.Value}, expected {5 * step}");
        }

        await KeyTap(Key.Home);
        await KeyDown(Key.Right);
        await KeyDown(Key.Right, echo: true);
        await KeyUp(Key.Right);
        Expect(Math.Abs(bar.Value - headings[1]) <= 1.5, "a held Right jumped more than once");
        await KeyTap(Key.Home);
    }

    /// <summary>AC11: the wheel and a drag on the scrollbar.</summary>
    private async Task CheckLicenseMouse(LicensesScreen screen)
    {
        var bar = screen.Body.GetVScrollBar();
        var centre = screen.Body.GetGlobalRect().GetCenter();
        await SendInput(new InputEventMouseMotion { Position = centre, GlobalPosition = centre });
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true, Factor = 1, Position = centre, GlobalPosition = centre });
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = false, Position = centre, GlobalPosition = centre });
        Expect(bar.Value > 0, "the mouse wheel did not scroll");

        await KeyTap(Key.Home);
        var grab = bar.GetGlobalRect().Position + new Vector2(bar.Size.X / 2, 4);
        var drop = grab + new Vector2(0, bar.Size.Y * 0.8f);
        await SendInput(new InputEventMouseMotion { Position = grab, GlobalPosition = grab });
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true, Position = grab, GlobalPosition = grab });
        await SendInput(new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = drop, GlobalPosition = drop, Relative = drop - grab });
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = drop, GlobalPosition = drop });
        var (headings, max) = screen.TextLayout();
        Expect(bar.Value > headings[1], $"dragging the scrollbar moved to {bar.Value}");
        Expect(screen.SectionLabel.Text == LicenseDocument.SectionLabel(LicenseScroll.CurrentSection(headings, bar.Value, max)), "the header did not follow the scrollbar");
        await KeyTap(Key.Home);
    }

    /// <summary>AC15, and resizing keeps the section.</summary>
    private async Task CheckLicenseSizes(LicensesScreen screen)
    {
        var bar = screen.Body.GetVScrollBar();
        await KeyTap(Key.Right);
        await KeyTap(Key.Right);
        await KeyTap(Key.Pagedown);
        var section = LicenseDocument.SectionLabel(2);
        foreach (var size in LicenseSizes)
        {
            GetWindow().Size = size;
            await PumpFrames(5);
            var when = $"at {size.X}x{size.Y}";
            var view = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
            Expect(view.Size == new Vector2(size.X, size.Y), $"{when}: the viewport is {view.Size}");
            var parts = new Control[] { screen.GetNode<Control>("Column/Title"), screen.SectionLabel, screen.Body, screen.Back, screen.Hint };
            for (var i = 0; i < parts.Length; i++)
            {
                var rect = parts[i].GetGlobalRect();
                Expect(view.Encloses(rect), $"{when}: {parts[i].Name} {rect} leaves the window");
                Expect(i == 0 || rect.Position.Y >= parts[i - 1].GetGlobalRect().End.Y, $"{when}: {parts[i].Name} overlaps {parts[Math.Max(0, i - 1)].Name}");
            }

            Expect(screen.Body.Size.Y >= 4 * screen.LineHeight(), $"{when}: only {screen.Body.Size.Y} px of text");
            Expect(bar.IsVisibleInTree() && bar.Size.X >= 12 && view.Encloses(bar.GetGlobalRect()), $"{when}: the scrollbar is not fully visible");
            Expect(screen.Body.GetContentWidth() <= screen.Body.Size.X, $"{when}: the text is {screen.Body.GetContentWidth()} px wide in {screen.Body.Size.X}");
            Expect(screen.SectionLabel.Text == section, $"{when}: the header reads '{screen.SectionLabel.Text}', expected '{section}'");
            var (headings, max) = screen.TextLayout();
            Expect(LicenseScroll.CurrentSection(headings, bar.Value, max) == 2, $"{when}: the view left section 3 (at {bar.Value}, headings {string.Join(", ", headings)})");
        }

        await KeyTap(Key.End);
        GetWindow().Size = new Vector2I(800, 600);
        await PumpFrames(5);
        Expect(Math.Abs(bar.Value - screen.TextLayout().Max) <= 1.5, "resizing at the bottom left the bottom");
        GetWindow().Size = new Vector2I(1280, 720);
        await PumpFrames(5);
        await KeyTap(Key.Home);
    }

    /// <summary>Waits (at most 2 s) for a scene change to <typeparamref name="T"/>.</summary>
    private async Task<T> Arrive<T>(string what)
        where T : Node
    {
        await WaitUntil(() => GetTree().CurrentScene is T scene && scene.IsNodeReady(), 120, what);
        await PumpFrames(2);
        return (T)GetTree().CurrentScene;
    }

    private async Task PumpFrames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task SendInput(InputEvent @event)
    {
        Input.ParseInputEvent(@event);
        await PumpFrames(2);
    }

    private Task KeyDown(Key key, bool echo = false) => SendInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true, Echo = echo });

    private Task KeyUp(Key key) => SendInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });

    private async Task KeyTap(Key key)
    {
        await KeyDown(key);
        await KeyUp(key);
    }

    private async Task Click(Control control)
    {
        var at = control.GetGlobalRect().GetCenter();
        await SendInput(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true, Position = at, GlobalPosition = at });

        // The release changes the scene, so the control may be gone afterwards.
        await SendInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at });
    }
}
