using Xunit;

namespace Boxing.Core.Tests;

public class CameraEasingTests
{
    [Theory]
    [InlineData(CameraEasing.EaseOutCubic, 0.5, 0.875)]
    [InlineData(CameraEasing.Smoothstep, 0.5, 0.5)]
    [InlineData(CameraEasing.Linear, 0.5, 0.5)]
    [InlineData(CameraEasing.EaseOutCubic, 0.25, 1 - (0.75 * 0.75 * 0.75))]
    [InlineData(CameraEasing.Smoothstep, 0.25, (3 * 0.0625) - (2 * 0.015625))]
    public void Ease_gives_the_documented_value(CameraEasing easing, double u, double expected)
    {
        Assert.Equal(expected, easing.Apply(u), 12);
    }

    [Theory]
    [InlineData(CameraEasing.EaseOutCubic)]
    [InlineData(CameraEasing.Smoothstep)]
    [InlineData(CameraEasing.Linear)]
    public void Ease_runs_from_0_to_1_exactly_and_clamps_outside(CameraEasing easing)
    {
        Assert.Equal(0.0, easing.Apply(0));
        Assert.Equal(1.0, easing.Apply(1));
        Assert.Equal(0.0, easing.Apply(-0.5));
        Assert.Equal(1.0, easing.Apply(2));
    }

    [Theory]
    [InlineData(CameraEasing.EaseOutCubic, 3.0)]
    [InlineData(CameraEasing.Smoothstep, 1.5)]
    [InlineData(CameraEasing.Linear, 1.0)]
    public void MaxSlope_is_the_largest_slope_of_the_curve(CameraEasing easing, double expected)
    {
        Assert.Equal(expected, easing.MaxSlope());

        // The claim is true: no sampled step is steeper than the stated slope.
        var worst = 0.0;
        const int N = 10000;
        for (var i = 0; i < N; i++)
        {
            var slope = (easing.Apply((i + 1.0) / N) - easing.Apply((double)i / N)) * N;
            worst = System.Math.Max(worst, slope);
        }

        Assert.True(worst <= expected + 1e-3, $"sampled slope {worst} above {expected}");
        Assert.True(worst >= expected - 1e-2, $"sampled slope {worst} well below {expected}");
    }
}
