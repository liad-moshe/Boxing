using Xunit;

namespace Boxing.Core.Tests;

public class LicenseScrollTests
{
    private static readonly double[] Headings = { 0, 500, 3000, 9000 };
    private const double Max = 9400;

    // Section 4 is shorter than the view: its heading cannot reach the top.
    private const double ShortEndMax = 8800;

    [Theory]
    [InlineData(0, 500)] // from the top
    [InlineData(200, 500)] // mid-section
    [InlineData(500, 3000)] // on a heading
    [InlineData(3000.4, 9000)] // on a heading, as rounded by the scrollbar
    [InlineData(9000, 9000)] // last heading: no wrap
    [InlineData(Max, Max)] // bottom: no wrap
    public void Right_GoesToTheNextHeadingBelowTheTop(double scroll, double target)
    {
        Assert.Equal(target, LicenseScroll.NextSection(Headings, scroll, Max));
    }

    [Theory]
    [InlineData(0, 0)] // top: no wrap
    [InlineData(200, 0)] // mid-section: this section's start
    [InlineData(700, 500)]
    [InlineData(500, 0)] // on a heading: the one before
    [InlineData(2999.6, 500)]
    [InlineData(Max, 9000)] // bottom
    public void Left_GoesToTheNearestHeadingAbove(double scroll, double target)
    {
        Assert.Equal(target, LicenseScroll.PreviousSection(Headings, scroll, Max));
    }

    [Fact]
    public void AHeadingTooNearTheEnd_ScrollsToTheBottom_NeverPastIt()
    {
        Assert.Equal(ShortEndMax, LicenseScroll.NextSection(Headings, 3000, ShortEndMax));
        Assert.Equal(ShortEndMax, LicenseScroll.NextSection(Headings, ShortEndMax, ShortEndMax));
        Assert.Equal(3000, LicenseScroll.PreviousSection(Headings, ShortEndMax, ShortEndMax));
    }

    [Fact]
    public void Targets_AreNeverBelowZeroOrPastTheMaximum()
    {
        Assert.Equal(0, LicenseScroll.PreviousSection(Headings, -50, Max));
        Assert.Equal(0, LicenseScroll.NextSection(Headings, 0, 0));
        Assert.Equal(0, LicenseScroll.Clamp(-5, Max));
        Assert.Equal(Max, LicenseScroll.Clamp(Max + 5, Max));
        Assert.Equal(0, LicenseScroll.Clamp(5, -1));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(499, 1)] // within the scrollbar's rounding of the heading
    [InlineData(498, 0)]
    [InlineData(500, 1)]
    [InlineData(2000, 1)]
    [InlineData(3000, 2)]
    [InlineData(9000, 3)]
    public void CurrentSection_IsTheLastHeadingAtOrAboveTheTop(double scroll, int section)
    {
        Assert.Equal(section, LicenseScroll.CurrentSection(Headings, scroll, Max));
    }

    [Fact]
    public void CurrentSection_AtTheBottom_IsTheLast()
    {
        Assert.Equal(3, LicenseScroll.CurrentSection(Headings, ShortEndMax, ShortEndMax));
    }

    [Fact]
    public void Steps_AreThreeLines_AndOneViewLessTwoLines()
    {
        Assert.Equal(69, LicenseScroll.LineStep(23));
        Assert.Equal(354, LicenseScroll.PageStep(400, 23));
        Assert.Equal(23, LicenseScroll.PageStep(30, 23)); // a tiny view still moves
    }

    [Theory]
    [InlineData(0)]
    [InlineData(250)]
    [InlineData(500)]
    [InlineData(2990)]
    [InlineData(6000)]
    [InlineData(9200)]
    public void Reflow_KeepsTheSectionAndTheRelativePlace(double scroll)
    {
        var narrow = new double[] { 0, 900, 6000, 18000 };
        const double narrowMax = 19000;
        var anchor = LicenseScroll.AnchorAt(Headings, scroll, Max);
        var restored = LicenseScroll.Restore(anchor, narrow, narrowMax);
        Assert.Equal(LicenseScroll.CurrentSection(Headings, scroll, Max), LicenseScroll.CurrentSection(narrow, restored, narrowMax));
        Assert.Equal(scroll, LicenseScroll.Restore(anchor, Headings, Max), 6);
    }

    [Fact]
    public void Reflow_KeepsHalfwayAndTheBottom()
    {
        var narrow = new double[] { 0, 900, 6000, 18000 };
        Assert.Equal(3450, LicenseScroll.Restore(LicenseScroll.AnchorAt(Headings, 1750, Max), narrow, 19000), 6);
        Assert.Equal(19000, LicenseScroll.Restore(LicenseScroll.AnchorAt(Headings, Max, Max), narrow, 19000));
    }

    [Theory]
    [InlineData(300, 0)]
    [InlineData(800, 0)]
    [InlineData(1200, 200)]
    public void SideMargin_CentresAColumnOfAtMostTheLimit(double width, double margin)
    {
        Assert.Equal(margin, LicenseScroll.SideMargin(width, 800));
    }
}
