using System;

namespace Boxing.Core;

/// <summary>Sizes a text to the room it has (issue #57). The measuring is the caller's, so this has no engine reference.</summary>
public static class TextFit
{
    /// <summary>The largest font size up to <paramref name="baseSize"/> whose measured width fits <paramref name="availableWidth"/>; never below 1.</summary>
    public static int FontSize(int baseSize, double availableWidth, Func<int, double> widthAtSize)
    {
        var size = baseSize;
        while (size > 1 && widthAtSize(size) > availableWidth)
        {
            size--;
        }

        return size;
    }
}
