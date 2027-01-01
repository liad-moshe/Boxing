using System;
using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>A place in the Licenses text that survives a re-wrap: a section and how far through it the top of the view is.</summary>
public readonly record struct ScrollAnchor(int Section, double Fraction, bool AtBottom);

/// <summary>
/// Scroll positions of the Licenses screen. Positions are pixels from the top of the text; <c>headings</c> are the section
/// heading positions in ascending order, the first at 0; <c>max</c> is the largest scroll position.
/// </summary>
public static class LicenseScroll
{
    /// <summary>The scrollbar works in whole pixels, so a position this close to a heading is on it.</summary>
    public const double Tolerance = 1.0;

    public const int LinesPerStep = 3;
    public const int PageOverlapLines = 2;

    public static double Clamp(double scroll, double max) => Math.Clamp(scroll, 0, Math.Max(0, max));

    public static double LineStep(double lineHeight) => LinesPerStep * lineHeight;

    public static double PageStep(double viewHeight, double lineHeight) => Math.Max(lineHeight, viewHeight - (PageOverlapLines * lineHeight));

    /// <summary>The next heading below the top of the view, or where the view is if there is none (no wrap).</summary>
    public static double NextSection(IReadOnlyList<double> headings, double scroll, double max)
    {
        foreach (var heading in headings)
        {
            if (heading > scroll + Tolerance)
            {
                return Clamp(heading, max);
            }
        }

        return Clamp(scroll, max);
    }

    /// <summary>The nearest heading above the top of the view, or the top of the text (no wrap).</summary>
    public static double PreviousSection(IReadOnlyList<double> headings, double scroll, double max)
    {
        var target = 0.0;
        foreach (var heading in headings)
        {
            if (heading < scroll - Tolerance)
            {
                target = heading;
            }
        }

        return Clamp(target, max);
    }

    /// <summary>The last heading at or above the top of the view; at the very bottom, the last section.</summary>
    public static int CurrentSection(IReadOnlyList<double> headings, double scroll, double max) =>
        IsAtBottom(scroll, max) ? headings.Count - 1 : LastAtOrAbove(headings, scroll);

    public static ScrollAnchor AnchorAt(IReadOnlyList<double> headings, double scroll, double max)
    {
        var section = LastAtOrAbove(headings, scroll);
        var start = headings[section];
        var length = SectionEnd(headings, section, max) - start;
        var fraction = length > 0 ? Math.Clamp((scroll - start) / length, 0, 1) : 0;
        return new ScrollAnchor(section, fraction, IsAtBottom(scroll, max));
    }

    /// <summary>The position of <paramref name="anchor"/> after a re-wrap, in the same section.</summary>
    public static double Restore(ScrollAnchor anchor, IReadOnlyList<double> headings, double max)
    {
        if (anchor.AtBottom)
        {
            return Math.Max(0, max);
        }

        var start = headings[anchor.Section];
        var target = start + (anchor.Fraction * (SectionEnd(headings, anchor.Section, max) - start));
        if (anchor.Section < headings.Count - 1)
        {
            // Stay clear of the next heading, so rounding cannot move the player into the next section.
            target = Math.Min(target, Math.Max(start, headings[anchor.Section + 1] - (2 * Tolerance)));
        }

        return Clamp(target, max);
    }

    /// <summary>The margin on each side that centres a column of at most <paramref name="maxColumn"/> in <paramref name="width"/>.</summary>
    public static double SideMargin(double width, double maxColumn) => Math.Max(0, (width - maxColumn) / 2);

    private static bool IsAtBottom(double scroll, double max) => scroll > Tolerance && scroll >= max - Tolerance;

    private static double SectionEnd(IReadOnlyList<double> headings, int section, double max) =>
        section < headings.Count - 1 ? headings[section + 1] : Math.Max(max, headings[section]);

    private static int LastAtOrAbove(IReadOnlyList<double> headings, double scroll)
    {
        var section = 0;
        for (var i = 1; i < headings.Count; i++)
        {
            if (headings[i] <= scroll + Tolerance)
            {
                section = i;
            }
        }

        return section;
    }
}
