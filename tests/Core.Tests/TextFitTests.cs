using Boxing.Core;
using Xunit;

namespace Boxing.Core.Tests;

public class TextFitTests
{
    // A text 20 units wide per font size unit: 1120 wide at size 56.
    private static double Width(int fontSize) => 20.0 * fontSize;

    [Fact]
    public void ATextThatFitsKeepsTheBaseSize() => Assert.Equal(56, TextFit.FontSize(56, 1120, Width));

    [Theory]
    [InlineData(1119, 55)]
    [InlineData(768, 38)]
    public void ATooWideTextGetsTheLargestSizeThatFits(double available, int expected) => Assert.Equal(expected, TextFit.FontSize(56, available, Width));

    [Fact]
    public void TheSizeNeverGoesBelowOne() => Assert.Equal(1, TextFit.FontSize(56, 0, Width));
}
