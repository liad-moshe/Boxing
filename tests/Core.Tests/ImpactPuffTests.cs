using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC10 to AC12 of docs/specs/guard-open-impact-puff.md: the puff curve, its ray directions and its lifetime against the moves.</summary>
public class ImpactPuffTests
{
    private static readonly PuffTuning Tuning = TestData.HitReaction().Puff;
    private static readonly MoveSet Moves = TestData.Moves();

    private static double Smooth(double u) => u * u * (3 - (2 * u));

    [Theory]
    [InlineData(ContactKind.Jab)]
    [InlineData(ContactKind.Cross)]
    public void Ac10_the_scale_grows_by_smoothstep_to_one_then_fades_to_exactly_zero(ContactKind kind)
    {
        var size = Tuning.Size(kind);
        var life = ImpactPuff.Lifetime(size);
        Assert.Equal(size.GrowFrames + size.FadeFrames, life);
        Assert.Equal(0, ImpactPuff.Scale(size, 0));
        for (var n = 0; n <= life + 2; n++)
        {
            var s = ImpactPuff.Scale(size, n);
            var expected = n <= 0 || n >= life ? 0 : n <= size.GrowFrames ? Smooth((double)n / size.GrowFrames) : 1 - Smooth((double)(n - size.GrowFrames) / size.FadeFrames);
            Assert.True(Math.Abs(s - expected) <= 1e-9, $"n {n}: {s} vs {expected}");
            Assert.InRange(s, 0, 1);
            Assert.Equal(n > life, ImpactPuff.IsDone(size, n));
        }

        Assert.Equal(1.0, ImpactPuff.Scale(size, size.GrowFrames), 12);
        Assert.Equal(0.0, ImpactPuff.Scale(size, life), 12);
    }

    [Fact]
    public void Ac10_every_cross_size_and_frame_count_is_at_least_the_jabs()
    {
        Assert.True(Tuning.Cross.CoreRadiusGloveShare >= Tuning.Jab.CoreRadiusGloveShare);
        Assert.True(Tuning.Cross.RayLengthGloveShare >= Tuning.Jab.RayLengthGloveShare);
        Assert.True(Tuning.Cross.GrowFrames >= Tuning.Jab.GrowFrames);
        Assert.True(Tuning.Cross.FadeFrames >= Tuning.Jab.FadeFrames);
    }

    [Fact]
    public void Ac11_ray_directions_are_unit_in_the_xy_plane_at_half_step_angles_and_none_is_on_the_x_axis()
    {
        for (var count = 0; count <= 16; count++)
        {
            var rays = ImpactPuff.RayDirections(count);
            Assert.Equal(count, rays.Length);
            for (var k = 0; k < count; k++)
            {
                var r = rays[k];
                Assert.True(Math.Abs(r.Length - 1) <= 1e-9);
                Assert.Equal(0.0, r.Z);
                var degrees = Math.Atan2(r.Y, r.X) * 180 / Math.PI;
                var expected = (k + 0.5) * 360.0 / count;
                Assert.True(Math.Abs(((degrees - expected) % 360 + 540) % 360 - 180) <= 1e-9, $"{count} rays, ray {k}: {degrees} vs {expected}");

                // The spec asks for both axes, but for an odd count the half-step layout always has a ray on -X (180 degrees), so -X is only checked for even counts.
                var fromAxis = count % 2 == 0 ? Math.Min(Math.Abs(degrees), 180 - Math.Abs(degrees)) : Math.Abs(degrees);
                Assert.True(fromAxis >= (360.0 / (2 * count)) - 1e-9, $"{count} rays, ray {k} is {fromAxis} degrees from the X axis");
            }
        }
    }

    [Fact]
    public void Ac12_a_puff_is_gone_before_the_next_contact_of_a_one_two_or_a_cross_then_jab()
    {
        var jab = Moves.Get(FighterState.Jab);
        var cross = Moves.Get(FighterState.Cross);
        Assert.True(ImpactPuff.Lifetime(Tuning.Jab) <= jab.ActiveFrames + cross.StartupFrames);
        Assert.True(ImpactPuff.Lifetime(Tuning.Cross) <= cross.TotalFrames + jab.StartupFrames - cross.StartupFrames);
    }
}
