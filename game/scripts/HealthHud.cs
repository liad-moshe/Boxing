using System.Collections.Generic;
using System.Linq;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>One boxer's health bar: a dark back and a solid fill (slice F2 R9). No number, marks or animation.</summary>
public sealed class HealthBarView
{
    public HealthBarView(bool player)
    {
        Player = player;
        Back = new ColorRect { Name = "HealthBack", Color = new Color(0.08f, 0.08f, 0.1f, 0.85f), MouseFilter = Control.MouseFilterEnum.Ignore };
        Fill = new ColorRect { Name = "HealthFill", Color = HealthHud.FillColor, MouseFilter = Control.MouseFilterEnum.Ignore };
    }

    public bool Player { get; }

    public ColorRect Back { get; }

    public ColorRect Fill { get; }
}

/// <summary>
/// Slice F2 R9: the two health bars (YOU top-left, CPU top-right, each above its stamina bar), the round clock at the top of the middle third and the end-of-bout text.
/// A thin adapter: the geometry comes from <see cref="StaminaBarLayout"/>, the texts and shares from <see cref="Bout"/> (Boxing.Core), and it is read-only. With no bout or health off everything is hidden.
/// </summary>
public sealed class HealthHud
{
    /// <summary>The height the clock takes at the top of the screen; the Contact, Combo and Hit-by-CPU labels sit below it.</summary>
    public const float ClockHeight = 48f;

    /// <summary>One plain solid colour, clearly different from the three stamina colours (M2 restyles).</summary>
    public static readonly Color FillColor = new(0.25f, 0.55f, 0.95f);

    /// <summary>The end text starts here, just below the "Counter!" line (slice F4 R5), so a Counter that ends the fight stays readable on a 648 px high window too.</summary>
    private const float EndTextTop = 262f;

    /// <summary>The end text's size where the window is wide enough; a narrower window shrinks it (issue #57).</summary>
    private const int EndTextFontSize = 56;

    /// <summary>The room kept free on each side of the end text, enough for its outline.</summary>
    private const float EndTextMargin = 16f;

    private const float BarY = 12f;
    private const float BarHeight = 16f;
    private const float ClockY = 4f;

    private readonly CanvasLayer _layer;
    private float _endTextWindowWidth;

    public HealthHud(CanvasLayer layer)
    {
        _layer = layer;
        You = new HealthBarView(player: true);
        Cpu = new HealthBarView(player: false);
        Clock = FightController.MakeLabel("RoundClock", string.Empty, 36);
        EndText = FightController.MakeLabel("EndText", string.Empty, EndTextFontSize);
        EndText.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        EndText.OffsetTop = EndTextTop;
        EndText.VerticalAlignment = VerticalAlignment.Top;
        foreach (var bar in new[] { You, Cpu })
        {
            layer.AddChild(bar.Back);
            layer.AddChild(bar.Fill);
        }

        layer.AddChild(Clock);
        layer.AddChild(EndText);
        SetVisible(false);
    }

    public HealthBarView You { get; }

    public HealthBarView Cpu { get; }

    /// <summary>The remaining round time as M:SS.</summary>
    public Label Clock { get; }

    /// <summary>The three end lines, one per line; hidden until the bout ends.</summary>
    public Label EndText { get; }

    /// <summary>Redraws everything from the bout as it is after the tick; a null bout, or one without health, hides it all.</summary>
    public void Refresh(Bout? bout)
    {
        if (bout?.PlayerHealth is not { } you || bout.CpuHealth is not { } cpu)
        {
            SetVisible(false);
            return;
        }

        SetVisible(true);
        var width = _layer.GetViewport().GetVisibleRect().Size.X;
        Draw(You, you, width);
        Draw(Cpu, cpu, width);
        Clock.Position = new Vector2(width / 3f, ClockY);
        Clock.Size = new Vector2(width / 3f, ClockHeight);
        Clock.Text = bout.ClockText ?? string.Empty;
        var lines = bout.EndLines;
        EndText.Visible = lines is not null;
        var text = lines is null ? string.Empty : string.Join('\n', lines);

        // Measuring shapes the text, so it is done only when the text or the window width changes (a resize while it shows included).
        if (lines is not null && (text != EndText.Text || width != _endTextWindowWidth))
        {
            FitEndText(lines, width);
        }

        EndText.Text = text;
    }

    private void FitEndText(IReadOnlyList<string> lines, float windowWidth)
    {
        _endTextWindowWidth = windowWidth;
        var font = EndText.GetThemeFont("font");
        var size = TextFit.FontSize(EndTextFontSize, windowWidth - (2 * EndTextMargin), fontSize => lines.Max(line => font.GetStringSize(line, fontSize: fontSize).X));
        EndText.AddThemeFontSizeOverride("font_size", size);
    }

    private void SetVisible(bool visible)
    {
        foreach (var bar in new[] { You, Cpu })
        {
            bar.Back.Visible = visible;
            bar.Fill.Visible = visible;
        }

        Clock.Visible = visible;
        EndText.Visible = false;
    }

    private static void Draw(HealthBarView view, Health health, double windowWidth)
    {
        var bar = StaminaBarLayout.Bar(view.Player, windowWidth);
        view.Back.Position = new Vector2((float)bar.X, BarY);
        view.Back.Size = new Vector2((float)bar.Width, BarHeight);
        view.Fill.Position = new Vector2((float)bar.X, BarY);
        view.Fill.Size = new Vector2((float)StaminaBarLayout.FillWidth(health.Share, bar.Width), BarHeight);
    }
}
