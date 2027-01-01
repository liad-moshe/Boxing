using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Main menu, built entirely from code-only Controls. Selection logic is <see cref="MenuSelection"/>;
/// Escape is decided by <see cref="ScreenFlow"/>. This node only wires input to them.
/// </summary>
public partial class Menu : Control
{
    private static readonly StringName UpAction = "menu_up";
    private static readonly StringName DownAction = "menu_down";
    private static readonly StringName ConfirmAction = "menu_confirm";
    private static readonly StringName BackAction = "ui_back";

    private static readonly string[] Labels = { "New Game", "Licenses", "Exit" }; // in MainMenuItem order
    private static readonly string[] FontColorNames = { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" };

    internal static readonly Color BackgroundColor = new(0.08f, 0.10f, 0.14f);
    internal static readonly Color TitleColor = new(0.92f, 0.92f, 0.95f);
    private static readonly Color NormalFill = new(0.22f, 0.23f, 0.26f);
    private static readonly Color NormalText = new(0.82f, 0.82f, 0.85f);
    private static readonly Color SelectedFill = new(0.78f, 0.28f, 0.16f);
    private static readonly Color SelectedPressedFill = new(0.60f, 0.20f, 0.11f);
    private static readonly Color SelectedText = new(1f, 1f, 1f);
    internal static readonly Color SelectedBorder = new(1f, 0.85f, 0.4f);
    private static readonly Vector2 ItemSize = new(280f, 56f);
    private const int ItemGap = 16;
    private const int TitleFontSize = 64;
    private const int ItemFontSize = 26;

    private MenuSelection _selection = null!;
    private readonly Button[] _buttons = new Button[Labels.Length];
    private readonly StyleBoxFlat _normalBox = MakeBox(NormalFill, false);
    private readonly StyleBoxFlat _selectedBox = MakeBox(SelectedFill, true);
    private readonly StyleBoxFlat _selectedPressedBox = MakeBox(SelectedPressedFill, true);
    private bool _leaving;
    private bool _mouseMoved;

    public int SelectedIndex => _selection.SelectedIndex;

    public override void _Ready()
    {
        _selection = new MenuSelection(Labels.Length, GameSession.MenuStart.Take());
        var background = new ColorRect { Name = "Background", Color = BackgroundColor };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        background.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(background);

        var column = new VBoxContainer { Name = "Column", Alignment = BoxContainer.AlignmentMode.Center };
        column.SetAnchorsPreset(LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", ItemGap);
        column.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(column);

        var title = new Label
        {
            Name = "Title",
            Text = "Boxing",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", TitleFontSize);
        title.AddThemeColorOverride("font_color", TitleColor);
        column.AddChild(title);

        for (var i = 0; i < Labels.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Name = Labels[i].Replace(" ", string.Empty),
                Text = Labels[i],
                CustomMinimumSize = ItemSize,
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.None, // our selection is the only highlight; no second focus state
            };
            button.AddThemeFontSizeOverride("font_size", ItemFontSize);
            button.MouseEntered += () => OnHover(index);
            button.Pressed += () => Activate(index);
            column.AddChild(button);
            _buttons[i] = button;
        }

        Refresh();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_leaving)
        {
            return;
        }

        // IsActionPressed ignores key echo by default (allowEcho = false).
        if (@event.IsActionPressed(BackAction))
        {
            GetViewport().SetInputAsHandled();
            if (ScreenFlow.OnBack(Screen.Menu) == BackResult.QuitApp)
            {
                _leaving = true;
                GetTree().Quit();
            }
        }
        else if (@event.IsActionPressed(UpAction))
        {
            _selection.MoveUp();
            Refresh();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(DownAction))
        {
            _selection.MoveDown();
            Refresh();
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed(ConfirmAction))
        {
            GetViewport().SetInputAsHandled();
            Activate(_selection.SelectedIndex);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion)
        {
            _mouseMoved = true;
        }
    }

    private void OnHover(int index)
    {
        // Ignore synthetic MouseEntered (cursor resting over a button after a scene change).
        if (_leaving || !_mouseMoved)
        {
            return;
        }

        _selection.Hover(index);
        Refresh();
    }

    private void Activate(int index)
    {
        if (_leaving)
        {
            return;
        }

        _selection.Hover(index);
        Refresh();
        _leaving = true;
        switch ((MainMenuItem)index)
        {
            case MainMenuItem.NewGame:
                GameSession.Clear();
                GetTree().ChangeSceneToFile(ScenePaths.CharacterSelect);
                break;
            case MainMenuItem.Licenses:
                GetTree().ChangeSceneToFile(ScenePaths.Licenses);
                break;
            default:
                GetTree().Quit();
                break;
        }
    }

    private void Refresh()
    {
        for (var i = 0; i < _buttons.Length; i++)
        {
            ApplyStyle(_buttons[i], i == _selection.SelectedIndex);
        }
    }

    /// <summary>Draws a button the way the selected menu item is drawn.</summary>
    internal static void StyleAsSelected(Button button) =>
        ApplyStyle(button, MakeBox(SelectedFill, true), MakeBox(SelectedPressedFill, true), SelectedText);

    private void ApplyStyle(Button button, bool selected) => ApplyStyle(
        button,
        selected ? _selectedBox : _normalBox,
        selected ? _selectedPressedBox : _normalBox,
        selected ? SelectedText : NormalText);

    private static void ApplyStyle(Button button, StyleBoxFlat normal, StyleBoxFlat pressed, Color text)
    {
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", normal);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("focus", normal);
        foreach (var name in FontColorNames)
        {
            button.AddThemeColorOverride(name, text);
        }
    }

    private static StyleBoxFlat MakeBox(Color fill, bool bordered)
    {
        var box = new StyleBoxFlat { BgColor = fill };
        if (bordered)
        {
            box.SetBorderWidthAll(4);
            box.BorderColor = SelectedBorder;
        }

        return box;
    }
}
