using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>The body-surface profile of docs/specs/punch-contact.md (AC3, Core side; the smoke compares it with the built meshes).</summary>
public class BodySurfaceTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly StruckPose Rest = default;

    private static BodySurface For(string id) => BodySurface.Build(Roster.Body, Roster.FindOrFirst(id).Look, Roster.BaseHeight, Roster.BaseWidth);

    [Theory]
    [InlineData("anvil")]
    [InlineData("ghost")]
    public void Front_depths_match_the_numbers_the_builder_uses(string id)
    {
        var look = Roster.FindOrFirst(id).Look;
        var b = Roster.Body;
        var h = Roster.BaseHeight * look.HeightScale;
        var w = Roster.BaseWidth * look.WidthScale;
        var s = For(id);
        var torsoTop = ((b["footHeightH"] + b["lowerLegLengthH"] + b["upperLegLengthH"] + (b["shortsHeightH"] * 0.5) - b["waistbandHeightH"] + b["torsoHeightH"]) * h);
        var headRx = b["headRadiusH"] * h * look.HeadScale;
        var headY = torsoTop + (b["neckHeightH"] * h) + (headRx * b["headStretchY"] * 0.8);

        Assert.Equal(headRx, s.Depth(StruckPart.Head, headY, Rest), 1e-3);
        Assert.Equal(b["torsoDepthW"] * 0.5 * w, s.Depth(StruckPart.Torso, torsoTop, Rest), 1e-9);
        Assert.Equal(b["neckRadiusW"] * w * look.NeckScale, s.Depth(StruckPart.Neck, torsoTop + (b["neckHeightH"] * h * 1.3), Rest), 1e-9);
        Assert.True(double.IsNaN(s.Depth(StruckPart.Head, headY + (headRx * 5), Rest)));
    }

    [Fact]
    public void Strike_picks_the_deepest_part_whose_height_range_overlaps_the_glove()
    {
        var s = For("anvil");
        Assert.Equal(StruckPart.Head, s.Strike(s.SkullBaseY + 0.12, 0.02, Rest).Part);
        var chest = s.Strike(s.WaistY + 0.2, 0.02, Rest);
        Assert.Equal(StruckPart.Torso, chest.Part);
        Assert.True(chest.Depth > 0.1);

        // A glove tall enough to overlap head, neck and torso gets the deepest front among them, at the glove's own height clamped into each part.
        var y = s.SkullBaseY;
        var wide = s.Strike(y, 0.5, Rest);
        var deepest = StruckPart.Head;
        var depth = double.NegativeInfinity;
        foreach (var part in new[] { StruckPart.Head, StruckPart.Neck, StruckPart.Torso })
        {
            var d = FrontAtNearestHeight(s, part, y);
            if (d > depth)
            {
                (deepest, depth) = (part, d);
            }
        }

        Assert.Equal(deepest, wide.Part);
        Assert.Equal(depth, wide.Depth, 3e-3);
    }

    private static double FrontAtNearestHeight(BodySurface s, StruckPart part, double y)
    {
        for (var step = 0; step < 2000; step++)
        {
            foreach (var sign in new[] { 1, -1 })
            {
                var d = s.Depth(part, y + (sign * step * 0.001), Rest);
                if (!double.IsNaN(d))
                {
                    return d;
                }
            }
        }

        return double.NegativeInfinity;
    }

    [Fact]
    public void Offsets_move_the_surface_and_pitch_tips_it_back()
    {
        var s = For("ghost");
        var y = s.WaistY + 0.25;
        var rest = s.Depth(StruckPart.Torso, y, Rest);
        Assert.Equal(rest - 0.05, s.Depth(StruckPart.Torso, y, new StruckPose(-0.05, 0, 0, 0)), 1e-9);
        Assert.Equal(rest, s.Depth(StruckPart.Torso, y - 0.01, new StruckPose(0, -0.01, 0, 0)), 1e-9);

        var pitched = s.Depth(StruckPart.Torso, y, new StruckPose(0, 0, 8, 0));
        Assert.InRange(rest - pitched, 0.2 * 0.25 * Math.Sin(8 * Math.PI / 180), 1.2 * 0.25 * Math.Sin(8 * Math.PI / 180));

        var headY = s.SkullBaseY + 0.12;
        var headRest = s.Depth(StruckPart.Head, headY, Rest);
        var tipped = s.Depth(StruckPart.Head, headY, new StruckPose(0, 0, 0, 12));
        Assert.InRange(headRest - tipped, 0.005, 0.08);
        Assert.Equal(headRest, s.Depth(StruckPart.Head, headY, new StruckPose(0, 0, 0, 0)), 1e-12);
    }
}
