using System;
using System.Collections.Generic;
using System.Linq;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// The Licenses screen (docs/specs/licenses-screen.md), built entirely from code-only Controls. The text is
/// <see cref="LicenseDocument"/> filled with what the running engine reports; the scroll rules are
/// <see cref="LicenseScroll"/>. This node only wires the engine, the keys and the controls to them.
/// No control takes keyboard focus, so the built-in UI actions never scroll a second time.
/// </summary>
public partial class LicensesScreen : Control
{
    public const string HintText = "Up/Down scroll | PgUp/PgDn page | Left/Right section | Home/End top/bottom | Esc back";
    public const int BodyFontSize = 16;

    private const int HeadingFontSize = 26;
    private const int SubheadingFontSize = 20;
    private const int TitleFontSize = 32;
    private const int SectionFontSize = 18;
    private const int HintFontSize = 14;
    private const int BackFontSize = 22;
    private const int ScreenMargin = 12;
    private const int Gap = 8;
    private const double MaxColumnWidth = 800;
    private const float ScrollBarWidth = 14f;
    private static readonly Vector2 BackSize = new(200f, 44f);
    private static readonly Color BodyColor = new(0.82f, 0.82f, 0.85f);

    private static readonly StringName BackAction = "ui_back";
    private static readonly StringName ConfirmAction = "menu_confirm";
    private static readonly StringName UpAction = "menu_up";
    private static readonly StringName DownAction = "menu_down";
    private static readonly StringName PageUpAction = "menu_page_up";
    private static readonly StringName PageDownAction = "menu_page_down";
    private static readonly StringName HomeAction = "menu_home";
    private static readonly StringName EndAction = "menu_end";

    private ScrollAnchor _anchor;
    private double _seenScroll;
    private bool _reflowing;
    private bool _leaving;

    public LicenseDocument Document { get; private set; } = null!;

    public RichTextLabel Body { get; private set; } = null!;

    public Label SectionLabel { get; private set; } = null!;

    public Label Hint { get; private set; } = null!;

    public Button Back { get; private set; } = null!;

    public override void _Ready()
    {
        InputActions.EnsureRegistered();
        Document = BuildDocument();

        var background = new ColorRect { Name = "Background", Color = Menu.BackgroundColor, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var column = new VBoxContainer { Name = "Column", MouseFilter = MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, ScreenMargin);
        column.AddThemeConstantOverride("separation", Gap);
        AddChild(column);

        column.AddChild(MakeLabel("Title", "Licenses", TitleFontSize, Menu.TitleColor));
        SectionLabel = MakeLabel("Section", string.Empty, SectionFontSize, Menu.SelectedBorder);
        column.AddChild(SectionLabel);

        // A plain Control, not a container: the text column is sized here, so a wide column never stops the window shrinking.
        var textArea = new Control { Name = "TextArea", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(textArea);
        Body = new RichTextLabel
        {
            Name = "Body",
            BbcodeEnabled = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            FocusMode = FocusModeEnum.None,
            ScrollActive = true,
            SelectionEnabled = false,
            ContextMenuEnabled = false,
        };
        Body.AddThemeFontSizeOverride("normal_font_size", BodyFontSize);
        Body.AddThemeColorOverride("default_color", BodyColor);
        textArea.AddChild(Body);
        textArea.Resized += () => PlaceText(textArea);

        Back = new Button
        {
            Name = "Back",
            Text = "Back",
            CustomMinimumSize = BackSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None,
        };
        Back.AddThemeFontSizeOverride("font_size", BackFontSize);
        Menu.StyleAsSelected(Back);
        Back.Pressed += Leave;
        column.AddChild(Back);

        Hint = MakeLabel("Hint", HintText, HintFontSize, BodyColor);
        column.AddChild(Hint);

        Fill(Body, Document);
        Body.GetVScrollBar().CustomMinimumSize = new Vector2(ScrollBarWidth, 0f);
        Body.GetVScrollBar().FocusMode = FocusModeEnum.None;
        Body.Resized += OnBodyResized;
        SectionLabel.Text = LicenseDocument.SectionLabel(0);
    }

    public override void _Process(double delta)
    {
        // The wheel and the scrollbar move the text without going through this script; polling picks those up.
        if (!_reflowing && !Mathf.IsEqualApprox(Body.GetVScrollBar().Value, _seenScroll))
        {
            Sync();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_leaving)
        {
            return;
        }

        // Echo (key repeat) counts only for the scroll keys; the others act on a fresh press.
        if (@event.IsActionPressed(BackAction))
        {
            if (ScreenFlow.OnBack(Screen.Licenses) == BackResult.GoToMenu)
            {
                Handled();
                Leave();
            }
        }
        else if (@event.IsActionPressed(ConfirmAction))
        {
            Handled();
            Leave();
        }
        else if (@event.IsActionPressed(UpAction, allowEcho: true))
        {
            Handled();
            ScrollBy(-LicenseScroll.LineStep(LineHeight()));
        }
        else if (@event.IsActionPressed(DownAction, allowEcho: true))
        {
            Handled();
            ScrollBy(LicenseScroll.LineStep(LineHeight()));
        }
        else if (@event.IsActionPressed(PageUpAction, allowEcho: true))
        {
            Handled();
            ScrollBy(-LicenseScroll.PageStep(Body.Size.Y, LineHeight()));
        }
        else if (@event.IsActionPressed(PageDownAction, allowEcho: true))
        {
            Handled();
            ScrollBy(LicenseScroll.PageStep(Body.Size.Y, LineHeight()));
        }
        else if (@event.IsActionPressed(InputActions.Left))
        {
            Handled();
            var (headings, max) = TextLayout();
            ScrollTo(LicenseScroll.PreviousSection(headings, Body.GetVScrollBar().Value, max));
        }
        else if (@event.IsActionPressed(InputActions.Right))
        {
            Handled();
            var (headings, max) = TextLayout();
            ScrollTo(LicenseScroll.NextSection(headings, Body.GetVScrollBar().Value, max));
        }
        else if (@event.IsActionPressed(HomeAction))
        {
            Handled();
            ScrollTo(0);
        }
        else if (@event.IsActionPressed(EndAction))
        {
            Handled();
            ScrollTo(TextLayout().Max);
        }
    }

    /// <summary>The section heading positions and the largest scroll position of the text as it is wrapped now.</summary>
    public (double[] Headings, double Max) TextLayout()
    {
        // Asking for a paragraph offset also brings the wrapping and the scrollbar up to date.
        var headings = Document.SectionParagraphs.Select(p => (double)Body.GetParagraphOffset(p)).ToArray();
        var bar = Body.GetVScrollBar();
        return (headings, Math.Max(0, bar.MaxValue - bar.Page));
    }

    public double LineHeight() => Body.GetThemeFont("normal_font").GetHeight(BodyFontSize) + Body.GetThemeConstant("line_separation");

    private void Handled() => GetViewport().SetInputAsHandled();

    private void Leave()
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        GameSession.MenuStart.ReturnTo(MainMenuItem.Licenses);
        GetTree().ChangeSceneToFile(ScenePaths.Menu);
    }

    private void ScrollBy(double pixels) => ScrollTo(Body.GetVScrollBar().Value + pixels);

    private void ScrollTo(double position)
    {
        Body.GetVScrollBar().Value = LicenseScroll.Clamp(position, TextLayout().Max);
        Sync();
    }

    /// <summary>Remembers where the view is and names its section in the header.</summary>
    private void Sync()
    {
        var (headings, max) = TextLayout();
        _seenScroll = Body.GetVScrollBar().Value;
        _anchor = LicenseScroll.AnchorAt(headings, _seenScroll, max);
        ShowSection(headings, max);
    }

    private void ShowSection(double[] headings, double max) =>
        SectionLabel.Text = LicenseDocument.SectionLabel(LicenseScroll.CurrentSection(headings, _seenScroll, max));

    private void PlaceText(Control area)
    {
        var side = (float)LicenseScroll.SideMargin(area.Size.X, MaxColumnWidth);
        Body.Position = new Vector2(side, 0f);
        Body.Size = new Vector2(area.Size.X - (2f * side), area.Size.Y);
    }

    private void OnBodyResized()
    {
        if (_reflowing)
        {
            return;
        }

        // The wrapping changes after this signal; put the view back in its section once it has.
        _reflowing = true;
        Callable.From(Reanchor).CallDeferred();
    }

    private void Reanchor()
    {
        var (headings, max) = TextLayout();
        Body.GetVScrollBar().Value = LicenseScroll.Restore(_anchor, headings, max);
        _seenScroll = Body.GetVScrollBar().Value;
        _reflowing = false;
        ShowSection(headings, max); // the anchor is kept, so repeated resizing does not drift
    }

    private static Label MakeLabel(string name, string text, int size, Color color)
    {
        var label = new Label
        {
            Name = name,
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    /// <summary>Writes the document as literal text (AddText never reads BBCode), one line break after each block.</summary>
    private static void Fill(RichTextLabel body, LicenseDocument document)
    {
        foreach (var block in document.Blocks)
        {
            var size = block.Kind switch
            {
                LicenseBlockKind.Heading => HeadingFontSize,
                LicenseBlockKind.Subheading => SubheadingFontSize,
                _ => 0,
            };
            if (size > 0)
            {
                body.PushFontSize(size);
                body.PushColor(Menu.SelectedBorder);
            }

            body.AddText(block.Text);
            if (size > 0)
            {
                body.Pop();
                body.Pop();
            }

            body.Newline();
        }
    }

    /// <summary>The engine's own notices, in the engine's order. The source file lists of the copyright entries are left out.</summary>
    private static LicenseDocument BuildDocument()
    {
        var components = new List<CopyrightComponent>();
        foreach (var component in Engine.GetCopyrightInfo())
        {
            var parts = new List<CopyrightPart>();
            foreach (var entry in component["parts"].AsGodotArray())
            {
                var part = entry.AsGodotDictionary();
                parts.Add(new CopyrightPart(part["copyright"].AsStringArray(), part["license"].AsString()));
            }

            components.Add(new CopyrightComponent(component["name"].AsString(), parts));
        }

        var licenses = new List<LicenseEntry>();
        foreach (var (id, text) in Engine.GetLicenseInfo())
        {
            licenses.Add(new LicenseEntry(id.AsString(), text.AsString()));
        }

        return LicenseDocument.Build(Engine.GetLicenseText(), components, licenses);
    }
}
