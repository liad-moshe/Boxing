using System;

namespace Boxing.Core;

/// <summary>
/// Pure curve and ray layout of the impact puff (issue #22, extra X1). n counts physics ticks, n = 1 on the contact tick. The whole puff scales by
/// <see cref="Scale"/>: smoothstep up to full size at growFrames, smoothstep down to exactly 0 at growFrames + fadeFrames.
/// </summary>
public static class ImpactPuff
{
    /// <summary>Ticks the puff is visible (growFrames + fadeFrames); it is done for every n above it.</summary>
    public static int Lifetime(PuffSize size) => size.GrowFrames + size.FadeFrames;

    public static bool IsDone(PuffSize size, int n) => n > Lifetime(size);

    public static double Scale(PuffSize size, int n)
    {
        if (n <= 0 || n >= Lifetime(size))
        {
            return 0;
        }

        return n <= size.GrowFrames ? Smooth((double)n / size.GrowFrames) : 1 - Smooth((double)(n - size.GrowFrames) / size.FadeFrames);
    }

    /// <summary>Unit ray directions in the world X-Y plane at (k + 0.5) x 360 / count degrees from +X, so none points along the punch line.</summary>
    public static Vec3[] RayDirections(int count)
    {
        var rays = new Vec3[count];
        for (var k = 0; k < count; k++)
        {
            var angle = (k + 0.5) * 2 * Math.PI / count;
            rays[k] = new Vec3(Math.Cos(angle), Math.Sin(angle), 0.0);
        }

        return rays;
    }

    private static double Smooth(double u) => u * u * (3 - (2 * u));
}
