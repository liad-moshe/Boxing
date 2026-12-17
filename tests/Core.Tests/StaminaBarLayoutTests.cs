using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48) R6: where the two stamina bars sit and how wide their fill and marks are (the Godot HUD only draws these numbers).</summary>
public class StaminaBarLayoutTests
{
    private static readonly StaminaTuning T = TestData.Stamina();

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(960, 720)]
    [InlineData(1920, 1080)]
    public void EachBarIsWhollyInsideItsOuterThirdTheYouBarIsLeftOfTheCpuBarAndTheyDoNotOverlap(double width, double height)
    {
        Assert.True(height > 0);
        var you = StaminaBarLayout.Bar(player: true, width);
        var cpu = StaminaBarLayout.Bar(player: false, width);
        Assert.True(you.X >= 0 && you.X + you.Width <= width / 3);
        Assert.True(cpu.X >= 2 * width / 3 && cpu.X + cpu.Width <= width);
        Assert.True(you.X + you.Width < cpu.X);
        Assert.True(you.Width > 0 && cpu.Width > 0);
    }

    [Fact]
    public void TheFillIsShareTimesTheBarWidthAndTheMarksSitAtTheThresholdShares()
    {
        var bar = StaminaBarLayout.Bar(player: false, 1280);
        Assert.Equal(0.25 * bar.Width, StaminaBarLayout.FillWidth(0.25, bar.Width), 9);
        Assert.Equal(bar.Width, StaminaBarLayout.FillWidth(1.5, bar.Width));
        Assert.Equal(0, StaminaBarLayout.FillWidth(-1, bar.Width));
        Assert.Equal(bar.X + T.TiredShare * bar.Width, StaminaBarLayout.MarkX(bar, T.TiredShare), 9);
        Assert.Equal(bar.X + T.ExhaustedShare * bar.Width, StaminaBarLayout.MarkX(bar, T.ExhaustedShare), 9);
    }

    [Fact]
    public void TheWordsAreFreshTiredExhausted()
    {
        Assert.Equal("FRESH", StaminaCondition.Fresh.Word());
        Assert.Equal("TIRED", StaminaCondition.Tired.Word());
        Assert.Equal("EXHAUSTED", StaminaCondition.Exhausted.Word());
    }
}
