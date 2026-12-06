using System;
using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>
/// The struck boxer's upper body as posed this tick, in its own forward coordinates (u toward the attacker, y up from the floor):
/// the whole upper body slides by (<paramref name="OffsetU"/>, <paramref name="OffsetY"/>) (idle bounce, rock back) after leaning back
/// <paramref name="TorsoPitchDeg"/> about the waist; the head also tips back <paramref name="HeadPitchDeg"/> about the base of the skull.
/// Positive pitch moves the top away from the attacker (toward -u).
/// </summary>
public readonly record struct StruckPose(double OffsetU, double OffsetY, double TorsoPitchDeg, double HeadPitchDeg);

/// <summary>
/// A boxer's front silhouette on its centre line, from the same numbers <c>FighterBuilder</c> builds the meshes from: head (ellipsoid), neck
/// and torso (tapered elliptic cylinder). Used to find where a landing glove meets the struck boxer (issue #21). The guard gloves and arms are not
/// part of the surface (a landed punch is an unblocked hit); the hair and the nose, which stand a centimetre or two proud, are ignored.
/// </summary>
public sealed class BodySurface
{
    private readonly (StruckPart Part, (double U, double Y)[] Line)[] _parts;

    private BodySurface((StruckPart, (double, double)[])[] parts, double waistY, double skullBaseY)
    {
        _parts = parts;
        WaistY = waistY;
        SkullBaseY = skullBaseY;
    }

    /// <summary>Height of the waist pivot the upper body leans about (the waistband's centre).</summary>
    public double WaistY { get; }

    /// <summary>Height of the pivot the head tips back about.</summary>
    public double SkullBaseY { get; }

    public static BodySurface Build(FighterBody body, FighterLook look, double baseHeight, double baseWidth)
    {
        var h = baseHeight * look.HeightScale;
        var w = baseWidth * look.WidthScale;
        var hipY = (body["footHeightH"] + body["lowerLegLengthH"] + body["upperLegLengthH"]) * h;
        var shortsTop = hipY + (body["shortsHeightH"] * h * 0.5);
        var bandH = body["waistbandHeightH"] * h;
        var torsoBottom = shortsTop - bandH;
        var torsoTop = torsoBottom + (body["torsoHeightH"] * h);
        var neckH = body["neckHeightH"] * h;
        var neckR = body["neckRadiusW"] * w * look.NeckScale;
        var headRx = body["headRadiusH"] * h * look.HeadScale;
        var headRy = headRx * body["headStretchY"];
        var headY = torsoTop + neckH + (headRy * 0.8);

        var shoulderHalf = body["shoulderSpanW"] * w * look.ShoulderScale * 0.5;
        var waistHalf = Math.Min(shoulderHalf, body["torsoWidthW"] * w * 0.5 * 0.8);
        var torsoDepth = body["torsoDepthW"] * w * 0.5;

        var head = new (double, double)[33];
        for (var i = 0; i < head.Length; i++)
        {
            var t = (-Math.PI / 2) + (Math.PI * i / (head.Length - 1));
            head[i] = (headRx * Math.Cos(t), headY + (headRy * Math.Sin(t)));
        }

        var neckCentre = torsoTop + (neckH * 0.5);
        return new BodySurface(
            new[]
            {
                (StruckPart.Head, head),
                (StruckPart.Neck, new (double, double)[] { (neckR * 1.1, neckCentre - (neckH * 0.8)), (neckR, neckCentre + (neckH * 0.8)) }),
                (StruckPart.Torso, new (double, double)[] { (torsoDepth * waistHalf / shoulderHalf, torsoBottom), (torsoDepth, torsoTop) }),
            },
            shortsTop - ((bandH + 0.003) * 0.5),
            headY - (headRy * 0.8));
    }

    /// <summary>The part the glove meets and its front depth (u from the struck boxer's root): of the parts whose height range overlaps the glove's vertical extent, the deepest.</summary>
    public (StruckPart Part, double Depth) Strike(double gloveY, double gloveRadius, StruckPose pose)
    {
        var best = (Part: StruckPart.Torso, Depth: double.NegativeInfinity);
        var nearest = (Part: StruckPart.Torso, Distance: double.PositiveInfinity, Depth: 0.0);
        foreach (var (part, line) in _parts)
        {
            var (low, high) = Range(part, line, pose);
            var y = Math.Clamp(gloveY, low, high);
            var distance = Math.Abs(gloveY - y);
            var depth = DepthAt(Posed(part, line, pose), y);
            if (distance <= gloveRadius && depth > best.Depth)
            {
                best = (part, depth);
            }

            if (distance < nearest.Distance)
            {
                nearest = (part, distance, depth);
            }
        }

        return double.IsNegativeInfinity(best.Depth) ? (nearest.Part, nearest.Depth) : best;
    }

    /// <summary>The front depth of the deepest of the head, neck and torso at height <paramref name="y"/> (NaN when no part is at that height).</summary>
    public double DeepestDepth(double y, StruckPose pose)
    {
        var best = double.NaN;
        foreach (var (part, line) in _parts)
        {
            var d = DepthAt(Posed(part, line, pose), y);
            if (!double.IsNaN(d))
            {
                best = double.IsNaN(best) ? d : Math.Max(best, d);
            }
        }

        return best;
    }

    /// <summary>The height span (bottom, top) of <paramref name="part"/> as posed now: the chin and the top of the head, the torso's bottom and its shoulder line.</summary>
    public (double Low, double High) Span(StruckPart part, StruckPose pose)
    {
        foreach (var (p, line) in _parts)
        {
            if (p == part)
            {
                return Range(p, line, pose);
            }
        }

        throw new ArgumentException($"unknown part {part}", nameof(part));
    }

    /// <summary>Front depth of <paramref name="part"/> at height <paramref name="y"/> (NaN when the part is not at that height).</summary>
    public double Depth(StruckPart part, double y, StruckPose pose)
    {
        foreach (var (p, line) in _parts)
        {
            if (p == part)
            {
                return DepthAt(Posed(p, line, pose), y);
            }
        }

        throw new ArgumentException($"unknown part {part}", nameof(part));
    }

    private static double DepthAt(IReadOnlyList<(double U, double Y)> line, double y)
    {
        var best = double.NaN;
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var (a, b) = (line[i], line[i + 1]);
            if ((a.Y - y) * (b.Y - y) > 0 || a.Y == b.Y)
            {
                continue;
            }

            var u = a.U + ((b.U - a.U) * (y - a.Y) / (b.Y - a.Y));
            best = double.IsNaN(best) ? u : Math.Max(best, u);
        }

        return best;
    }

    private (double Low, double High) Range(StruckPart part, (double U, double Y)[] line, StruckPose pose)
    {
        double low = double.MaxValue, high = double.MinValue;
        foreach (var (_, y) in Posed(part, line, pose))
        {
            low = Math.Min(low, y);
            high = Math.Max(high, y);
        }

        return (low, high);
    }

    private (double U, double Y)[] Posed(StruckPart part, (double U, double Y)[] line, StruckPose pose)
    {
        var result = new (double U, double Y)[line.Length];
        for (var i = 0; i < line.Length; i++)
        {
            var p = line[i];
            if (part == StruckPart.Head)
            {
                p = Rotate(p, SkullBaseY, pose.HeadPitchDeg);
            }

            p = Rotate(p, WaistY, pose.TorsoPitchDeg);
            result[i] = (p.U + pose.OffsetU, p.Y + pose.OffsetY);
        }

        return result;
    }

    // Counter-clockwise in (u, y) about (0, pivotY): the top of the body moves toward -u for a positive angle.
    private static (double U, double Y) Rotate((double U, double Y) p, double pivotY, double deg)
    {
        var (sin, cos) = Math.SinCos(deg * Math.PI / 180.0);
        var dy = p.Y - pivotY;
        return ((p.U * cos) - (dy * sin), pivotY + (p.U * sin) + (dy * cos));
    }
}
