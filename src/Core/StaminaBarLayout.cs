using System;

namespace Boxing.Core;

/// <summary>A bar's left edge and width in window pixels.</summary>
public readonly record struct StaminaBarRect(double X, double Width);

/// <summary>
/// The stamina bars' geometry (slice F1 R6): the YOU bar in the left third of the window width, the CPU bar in the right third, each with a margin of
/// <see cref="MarginShare"/> of the window width on both sides, so the middle third stays free for the Contact, Combo and Hit text. The Godot HUD only draws these numbers.
/// </summary>
public static class StaminaBarLayout
{
    public const double MarginShare = 0.02;

    public static StaminaBarRect Bar(bool player, double windowWidth)
    {
        var margin = windowWidth * MarginShare;
        var third = windowWidth / 3;
        return new StaminaBarRect((player ? 0 : 2 * third) + margin, third - 2 * margin);
    }

    /// <summary>The width of the fill: <paramref name="share"/> (clamped to 0..1) of the bar.</summary>
    public static double FillWidth(double share, double barWidth) => Math.Min(1, Math.Max(0, share)) * barWidth;

    /// <summary>The x of a threshold mark: the bar's left edge plus <paramref name="share"/> of its width.</summary>
    public static double MarkX(StaminaBarRect bar, double share) => bar.X + share * bar.Width;
}
