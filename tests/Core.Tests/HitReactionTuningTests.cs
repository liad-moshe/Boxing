using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC1 of docs/specs/punch-contact.md: the hit-reaction data parses with the shipped numbers and bad copies throw naming the key.</summary>
public class HitReactionTuningTests
{
    [Fact]
    public void Shipped_file_yields_every_key_with_the_shipped_numbers()
    {
        var t = TestData.HitReaction();
        Assert.Equal(0.01, t.Contact.TouchToleranceM);
        Assert.Equal(0.01, t.Contact.PenetrationToleranceM);
        Assert.Equal(0.15, t.Contact.MaxArmStretch);
        Assert.Equal(0.85, t.Contact.SquashShare);
        Assert.Equal(2, t.Contact.SquashAttackFrames);
        Assert.Equal(1, t.Contact.SquashHoldFrames);
        Assert.Equal(4, t.Contact.SquashReturnFrames);
        Assert.InRange(t.Contact.LeanInMaxDeg, 12, 20);
        Assert.Equal(new PunchReaction(12, 4.5, 4, 0.012, 4, 2, 26), t.Reaction.Jab);
        Assert.Equal(new PunchReaction(20, 8, 8, 0.025, 6, 6, 44), t.Reaction.Cross);
        Assert.Equal(0.25, t.Reaction.BodyHitHeadShare);
        Assert.Equal(1.3, t.Reaction.StackCapShare);
        Assert.Equal(0.25, t.Reaction.MaxHeadDisplacementM);
    }

    public static IEnumerable<object[]> BadCases()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        string[] contactKeys = { "touchToleranceM", "penetrationToleranceM", "leanInMaxDeg", "maxArmStretch", "squashShare", "squashAttackFrames", "squashHoldFrames", "squashReturnFrames" };
        string[] kindKeys = { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH", "attackFrames", "holdFrames", "returnFrames" };

        foreach (var key in contactKeys)
        {
            yield return Case("contact." + key, n => n["contact"]!.AsObject().Remove(key));
            yield return Case("contact." + key, n => n["contact"]![key] = "x");
        }

        foreach (var kind in new[] { "jab", "cross" })
        {
            foreach (var key in kindKeys)
            {
                yield return Case($"reaction.{kind}.{key}", n => n["reaction"]![kind]!.AsObject().Remove(key));
            }

            foreach (var key in new[] { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH" })
            {
                yield return Case($"reaction.{kind}.{key}", n => n["reaction"]![kind]![key] = -0.5);
            }

            foreach (var key in new[] { "attackFrames", "returnFrames" })
            {
                yield return Case($"reaction.{kind}.{key}", n => n["reaction"]![kind]![key] = 0);
                yield return Case($"reaction.{kind}.{key}", n => n["reaction"]![kind]![key] = 2.5);
            }

            yield return Case($"reaction.{kind}.holdFrames", n => n["reaction"]![kind]!["holdFrames"] = -1);
            yield return Case($"reaction.{kind}.holdFrames", n => n["reaction"]![kind]!["holdFrames"] = 1.5);
        }

        foreach (var key in new[] { "bodyHitHeadShare", "stackCapShare", "maxHeadDisplacementM" })
        {
            yield return Case("reaction." + key, n => n["reaction"]!.AsObject().Remove(key));
        }

        yield return Case("contact.touchToleranceM", n => n["contact"]!["touchToleranceM"] = 0);
        yield return Case("contact.penetrationToleranceM", n => n["contact"]!["penetrationToleranceM"] = -0.01);
        yield return Case("contact.leanInMaxDeg", n => n["contact"]!["leanInMaxDeg"] = -1);
        yield return Case("contact.leanInMaxDeg", n => n["contact"]!["leanInMaxDeg"] = 35.5);
        yield return Case("contact.maxArmStretch", n => n["contact"]!["maxArmStretch"] = -0.01);
        yield return Case("contact.maxArmStretch", n => n["contact"]!["maxArmStretch"] = 0.31);
        yield return Case("contact.squashShare", n => n["contact"]!["squashShare"] = 0.49);
        yield return Case("contact.squashShare", n => n["contact"]!["squashShare"] = 1.01);
        yield return Case("contact.squashAttackFrames", n => n["contact"]!["squashAttackFrames"] = 0);
        yield return Case("contact.squashReturnFrames", n => n["contact"]!["squashReturnFrames"] = 0);
        yield return Case("contact.squashHoldFrames", n => n["contact"]!["squashHoldFrames"] = -1);
        yield return Case("reaction.stackCapShare", n => n["reaction"]!["stackCapShare"] = 0.99);
        yield return Case("reaction.bodyHitHeadShare", n => n["reaction"]!["bodyHitHeadShare"] = -0.1);
        yield return Case("reaction.bodyHitHeadShare", n => n["reaction"]!["bodyHitHeadShare"] = 1.1);
        yield return Case("reaction.maxHeadDisplacementM", n => n["reaction"]!["maxHeadDisplacementM"] = 0);

        // The cross is never smaller than the jab, in any amount or frame count.
        foreach (var key in kindKeys)
        {
            yield return Case($"reaction.cross.{key}", n => n["reaction"]!["cross"]![key] = (double)n["reaction"]!["jab"]![key]! - (key.EndsWith("Frames", StringComparison.Ordinal) ? 1 : 0.001));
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
    [InlineData("contact.leanInMaxDeg", 0.0)]
    [InlineData("contact.leanInMaxDeg", 35.0)]
    [InlineData("contact.maxArmStretch", 0.0)]
    [InlineData("contact.maxArmStretch", 0.3)]
    [InlineData("contact.squashShare", 0.5)]
    [InlineData("contact.squashShare", 1.0)]
    [InlineData("contact.squashHoldFrames", 0)]
    [InlineData("reaction.bodyHitHeadShare", 0.0)]
    [InlineData("reaction.bodyHitHeadShare", 1.0)]
    [InlineData("reaction.stackCapShare", 1.0)]
    [InlineData("reaction.jab.holdFrames", 0)]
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

    [Fact]
    public void Not_json_throws_a_data_exception()
    {
        Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse("{ nope"));
    }
}
