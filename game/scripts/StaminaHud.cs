using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>One boxer's stamina bar: a dark back, a fill, two threshold marks, the tag (YOU or CPU) and the condition word (slice F1 R6).</summary>
public sealed class StaminaBarView
{
    public StaminaBarView(string tag, bool player)
    {
        Player = player;
        Back = Rect("Back", new Color(0.08f, 0.08f, 0.1f, 0.85f));
        Fill = Rect("Fill", FreshColor);
        TiredMark = Rect("TiredMark", MarkColor);
        ExhaustedMark = Rect("ExhaustedMark", MarkColor);
        Tag = MakeLabel("Tag", tag, HorizontalAlignment.Left);
        Word = MakeLabel("Word", StaminaCondition.Fresh.Word(), HorizontalAlignment.Right);
    }

    public static readonly Color FreshColor = new(0.35f, 0.8f, 0.35f);
    public static readonly Color TiredColor = new(0.95f, 0.75f, 0.2f);
    public static readonly Color ExhaustedColor = new(0.85f, 0.2f, 0.2f);
    private static readonly Color MarkColor = new(1f, 1f, 1f);

    public bool Player { get; }

    public ColorRect Back { get; }

    public ColorRect Fill { get; }

    public ColorRect TiredMark { get; }

    public ColorRect ExhaustedMark { get; }

    public Label Tag { get; }

    public Label Word { get; }

    public void SetVisible(bool visible)
    {
        Back.Visible = visible;
        Fill.Visible = visible;
        TiredMark.Visible = visible;
        ExhaustedMark.Visible = visible;
        Tag.Visible = visible;
        Word.Visible = visible;
    }

    private static ColorRect Rect(string name, Color color) => new() { Name = name, Color = color, MouseFilter = Control.MouseFilterEnum.Ignore };

    private static Label MakeLabel(string name, string text, HorizontalAlignment alignment)
    {
        var label = new Label { Name = name, Text = text, HorizontalAlignment = alignment, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", 22);
        label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f));
        label.AddThemeConstantOverride("outline_size", 6);
        return label;
    }
}

/// <summary>
/// Slice F1 R6: the two stamina bars (YOU top-left, CPU top-right) drawn from plain rectangles. A thin adapter: the numbers come from
/// <see cref="StaminaBarLayout"/> and the meters of Boxing.Core, and it is read-only (it writes nothing back to the bout). A boxer without a meter (stamina off) hides his bar.
/// </summary>
public sealed class StaminaHud
{
    private const float TextY = 40f;
    private const float BarY = 74f;
    private const float BarHeight = 14f;
    private const float MarkWidth = 2f;
    private const float MarkOverhang = 4f;

    private readonly CanvasLayer _layer;
    private readonly StaminaTuning _tuning;

    public StaminaHud(CanvasLayer layer, StaminaTuning tuning)
    {
        _layer = layer;
        _tuning = tuning;
        You = new StaminaBarView("YOU", player: true);
        Cpu = new StaminaBarView("CPU", player: false);
        foreach (var bar in new[] { You, Cpu })
        {
            layer.AddChild(bar.Back);
            layer.AddChild(bar.Fill);
            layer.AddChild(bar.TiredMark);
            layer.AddChild(bar.ExhaustedMark);
            layer.AddChild(bar.Tag);
            layer.AddChild(bar.Word);
        }
    }

    public StaminaBarView You { get; }

    public StaminaBarView Cpu { get; }

    /// <summary>Redraws both bars from the meters as they are after the tick; a null meter hides its bar.</summary>
    public void Refresh(Stamina? you, Stamina? cpu)
    {
        var width = _layer.GetViewport().GetVisibleRect().Size.X;
        Draw(You, you, width);
        Draw(Cpu, cpu, width);
    }

    private void Draw(StaminaBarView view, Stamina? meter, double windowWidth)
    {
        view.SetVisible(meter is not null);
        if (meter is null)
        {
            return;
        }

        var bar = StaminaBarLayout.Bar(view.Player, windowWidth);
        var x = (float)bar.X;
        var width = (float)bar.Width;
        view.Back.Position = new Vector2(x, BarY);
        view.Back.Size = new Vector2(width, BarHeight);
        view.Fill.Position = new Vector2(x, BarY);
        view.Fill.Size = new Vector2((float)StaminaBarLayout.FillWidth(meter.Share, bar.Width), BarHeight);
        view.Fill.Color = meter.Condition switch
        {
            StaminaCondition.Tired => StaminaBarView.TiredColor,
            StaminaCondition.Exhausted => StaminaBarView.ExhaustedColor,
            _ => StaminaBarView.FreshColor,
        };
        PlaceMark(view.TiredMark, StaminaBarLayout.MarkX(bar, _tuning.TiredShare));
        PlaceMark(view.ExhaustedMark, StaminaBarLayout.MarkX(bar, _tuning.ExhaustedShare));
        view.Tag.Position = new Vector2(x, TextY);
        view.Tag.Size = new Vector2(width / 2f, 30f);
        view.Word.Position = new Vector2(x + (width / 2f), TextY);
        view.Word.Size = new Vector2(width / 2f, 30f);
        view.Word.Text = meter.Condition.Word();
    }

    private static void PlaceMark(ColorRect mark, double x)
    {
        mark.Position = new Vector2((float)x - (MarkWidth / 2f), BarY - MarkOverhang);
        mark.Size = new Vector2(MarkWidth, BarHeight + (2f * MarkOverhang));
    }
}
