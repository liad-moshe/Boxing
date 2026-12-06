using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC1 of docs/specs/guard-open-impact-puff.md: the guardOpen and puff blocks parse with the shipped numbers and bad copies throw naming the key.</summary>
public class GuardOpenTuningTests
{
    [Fact]
    public void Shipped_file_yields_every_guard_open_and_puff_key_and_the_old_keys_are_unchanged()
    {
        var t = TestData.HitReaction();
        var g = t.GuardOpen;
        Assert.Equal(new GuardOpenPose(0.40, -0.10, 0.04, 0.6, 0.5), g.Head);
        Assert.Equal(new GuardOpenPose(0.45, 0.08, 0.08, 0.557, 0.30), g.Body);
        Assert.Equal(new GuardOpenTiming(1, 4, 16), g.Jab);
        Assert.Equal(new GuardOpenTiming(1, 6, 20), g.Cross);
        Assert.Equal(0.01, g.ClearToleranceM);
        Assert.Equal(0.01, g.OpeningOverlapM);

        var p = t.Puff;
        Assert.Equal(new PuffSize(0.45, 0.9, 2, 6), p.Jab);
        Assert.Equal(new PuffSize(0.6, 1.2, 2, 9), p.Cross);
        Assert.Equal(0.14, p.RayThicknessGloveShare);
        Assert.Equal(8, p.RayCount);
        Assert.Equal("#fff4c2", p.Color);

        Assert.Equal(new PunchReaction(12, 4.5, 4, 0.012, 4, 2, 26), t.Reaction.Jab);
        Assert.Equal(0.01, t.Contact.TouchToleranceM);
        Assert.Equal(0.45, t.Aim.HeadHeightShare);
    }

    public static IEnumerable<object[]> BadCases()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        foreach (var pose in new[] { "head", "body" })
        {
            foreach (var key in new[] { "outwardW", "upH", "backH", "elbowOutwardShare", "elbowUpShare" })
            {
                yield return Case($"guardOpen.{pose}.{key}", n => n["guardOpen"]![pose]!.AsObject().Remove(key));
            }

            yield return Case($"guardOpen.{pose}.outwardW", n => n["guardOpen"]![pose]!["outwardW"] = -0.01);
            yield return Case($"guardOpen.{pose}.outwardW", n => n["guardOpen"]![pose]!["outwardW"] = 0.51);
            yield return Case($"guardOpen.{pose}.backH", n => n["guardOpen"]![pose]!["backH"] = -0.01);
            yield return Case($"guardOpen.{pose}.backH", n => n["guardOpen"]![pose]!["backH"] = 0.11);
            yield return Case($"guardOpen.{pose}.elbowOutwardShare", n => n["guardOpen"]![pose]!["elbowOutwardShare"] = -0.1);
            yield return Case($"guardOpen.{pose}.elbowOutwardShare", n => n["guardOpen"]![pose]!["elbowOutwardShare"] = 1.51);
            yield return Case($"guardOpen.{pose}.elbowUpShare", n => n["guardOpen"]![pose]!["elbowUpShare"] = -0.1);
            yield return Case($"guardOpen.{pose}.elbowUpShare", n => n["guardOpen"]![pose]!["elbowUpShare"] = 1.51);
        }

        yield return Case("guardOpen.head.upH", n => n["guardOpen"]!["head"]!["upH"] = -0.21);
        yield return Case("guardOpen.head.upH", n => n["guardOpen"]!["head"]!["upH"] = 0.01);
        yield return Case("guardOpen.body.upH", n => n["guardOpen"]!["body"]!["upH"] = -0.01);
        yield return Case("guardOpen.body.upH", n => n["guardOpen"]!["body"]!["upH"] = 0.16);

        foreach (var kind in new[] { "jab", "cross" })
        {
            foreach (var key in new[] { "attackFrames", "holdFrames", "returnFrames" })
            {
                yield return Case($"guardOpen.{kind}.{key}", n => n["guardOpen"]![kind]!.AsObject().Remove(key));
                yield return Case($"guardOpen.{kind}.{key}", n => n["guardOpen"]![kind]![key] = 2.5);
            }

            foreach (var key in new[] { "attackFrames", "returnFrames" })
            {
                yield return Case($"guardOpen.{kind}.{key}", n => n["guardOpen"]![kind]![key] = 0);
            }

            yield return Case($"guardOpen.{kind}.holdFrames", n => n["guardOpen"]![kind]!["holdFrames"] = -1);
        }

        foreach (var key in new[] { "clearToleranceM", "openingOverlapM" })
        {
            yield return Case($"guardOpen.{key}", n => n["guardOpen"]!.AsObject().Remove(key));
            yield return Case($"guardOpen.{key}", n => n["guardOpen"]![key] = 0);
            yield return Case($"guardOpen.{key}", n => n["guardOpen"]![key] = -0.01);
        }

        yield return Case("guardOpen", n => n.AsObject().Remove("guardOpen"));
        yield return Case("puff", n => n.AsObject().Remove("puff"));

        foreach (var kind in new[] { "jab", "cross" })
        {
            foreach (var key in new[] { "coreRadiusGloveShare", "rayLengthGloveShare", "growFrames", "fadeFrames" })
            {
                yield return Case($"puff.{kind}.{key}", n => n["puff"]![kind]!.AsObject().Remove(key));
            }

            yield return Case($"puff.{kind}.coreRadiusGloveShare", n => n["puff"]![kind]!["coreRadiusGloveShare"] = 0);
            yield return Case($"puff.{kind}.coreRadiusGloveShare", n => n["puff"]![kind]!["coreRadiusGloveShare"] = 1.51);
            yield return Case($"puff.{kind}.rayLengthGloveShare", n => n["puff"]![kind]!["rayLengthGloveShare"] = -0.1);
            yield return Case($"puff.{kind}.rayLengthGloveShare", n => n["puff"]![kind]!["rayLengthGloveShare"] = 3.01);
            yield return Case($"puff.{kind}.growFrames", n => n["puff"]![kind]!["growFrames"] = 0);
            yield return Case($"puff.{kind}.fadeFrames", n => n["puff"]![kind]!["fadeFrames"] = 1.5);
        }

        foreach (var key in new[] { "rayThicknessGloveShare", "rayCount", "color" })
        {
            yield return Case($"puff.{key}", n => n["puff"]!.AsObject().Remove(key));
        }

        yield return Case("puff.rayThicknessGloveShare", n => n["puff"]!["rayThicknessGloveShare"] = 0);
        yield return Case("puff.rayThicknessGloveShare", n => n["puff"]!["rayThicknessGloveShare"] = 0.51);
        yield return Case("puff.rayCount", n => n["puff"]!["rayCount"] = -1);
        yield return Case("puff.rayCount", n => n["puff"]!["rayCount"] = 17);
        yield return Case("puff.rayCount", n => n["puff"]!["rayCount"] = 4.5);
        foreach (var odd in new[] { 1, 3, 7, 15 })
        {
            yield return Case("puff.rayCount", n => n["puff"]!["rayCount"] = odd);
        }

        foreach (var bad in new[] { "fff4c2", "#fff4c", "#fff4c2f", "#gggggg", "" })
        {
            yield return Case("puff.color", n => n["puff"]!["color"] = bad);
        }

        // The cross puff is never smaller or shorter than the jab puff.
        foreach (var key in new[] { "coreRadiusGloveShare", "rayLengthGloveShare" })
        {
            yield return Case($"puff.cross.{key}", n => n["puff"]!["cross"]![key] = (double)n["puff"]!["jab"]![key]! - 0.01);
        }

        foreach (var key in new[] { "growFrames", "fadeFrames" })
        {
            yield return Case($"puff.cross.{key}", n => n["puff"]!["cross"]![key] = (double)n["puff"]!["jab"]![key]! - 1);
        }
    }

    [Theory]
    [MemberData(nameof(BadCases))]
    public void Bad_copy_throws_and_names_the_key(string key, Action<JsonNode> edit)
    {
        var text = TestData.HitReactionEdited(edit);
        var ex = Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse(text));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("guardOpen.head.outwardW", 0.0)]
    [InlineData("guardOpen.head.outwardW", 0.5)]
    [InlineData("guardOpen.head.upH", -0.2)]
    [InlineData("guardOpen.head.upH", 0.0)]
    [InlineData("guardOpen.body.upH", 0.15)]
    [InlineData("guardOpen.body.backH", 0.1)]
    [InlineData("guardOpen.body.elbowUpShare", 1.5)]
    [InlineData("guardOpen.jab.holdFrames", 0)]
    [InlineData("puff.rayCount", 0)]
    [InlineData("puff.rayCount", 16)]
    [InlineData("puff.rayThicknessGloveShare", 0.5)]
    [InlineData("puff.cross.rayLengthGloveShare", 3.0)]
    public void Edge_values_are_allowed(string path, double value)
    {
        var parts = path.Split('.');
        var text = TestData.HitReactionEdited(n =>
        {
            var node = n;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                node = node[parts[i]]!;
            }

            node[parts[^1]] = value;
        });
        HitReactionTuning.Parse(text);
    }
}
