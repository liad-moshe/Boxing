using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

public class CameraTuningTests
{
    private static readonly string[] AllKeys =
    {
        "baseline.distanceM", "baseline.heightM", "baseline.lookHeightM", "baseline.fovDeg",
        "ring.halfWidthM", "ring.halfDepthM",
        "intro.holdSeconds", "intro.zoomSeconds", "intro.easing", "intro.startDistanceM", "intro.endDistanceM",
        "intro.startHeightM", "intro.endHeightM", "intro.startLookHeightM", "intro.endLookHeightM", "intro.startFovDeg", "intro.endFovDeg",
        "follow.playerShare", "follow.smoothSeconds", "follow.maxCameraOffsetM", "follow.edgeMarginM", "follow.maxFrameDeltaSeconds",
        "punchIn.jabM", "punchIn.crossM", "punchIn.maxM", "punchIn.attackSeconds", "punchIn.holdSeconds", "punchIn.returnSeconds",
    };

    private static (string Group, string Name) Split(string key)
    {
        var dot = key.IndexOf('.', StringComparison.Ordinal);
        return (key[..dot], key[(dot + 1)..]);
    }

    [Fact]
    public void Shipped_file_yields_every_key_with_the_shipped_numbers()
    {
        var t = TestData.Camera();
        Assert.Equal(7.0, t.Baseline.DistanceM);
        Assert.Equal(1.6, t.Baseline.HeightM);
        Assert.Equal(0.8, t.Baseline.LookHeightM);
        Assert.Equal(50.0, t.Baseline.FovDeg);
        Assert.Equal(3.0, t.Ring.HalfWidthM);
        Assert.Equal(3.0, t.Ring.HalfDepthM);
        Assert.Equal(0.8, t.Intro.HoldSeconds);
        Assert.Equal(0.9, t.Intro.ZoomSeconds);
        Assert.Equal(CameraEasing.EaseOutCubic, t.Intro.Easing);
        Assert.Equal(9.5, t.Intro.StartDistanceM);
        Assert.Equal(3.1, t.Intro.EndDistanceM);
        Assert.Equal(3.0, t.Intro.StartHeightM);
        Assert.Equal(1.6, t.Intro.EndHeightM);
        Assert.Equal(0.5, t.Intro.StartLookHeightM);
        Assert.Equal(1.0, t.Intro.EndLookHeightM);
        Assert.Equal(50.0, t.Intro.StartFovDeg);
        Assert.Equal(50.0, t.Intro.EndFovDeg);
        Assert.Equal(0.65, t.Follow.PlayerShare);
        Assert.Equal(0.3, t.Follow.SmoothSeconds);
        Assert.Equal(1.5, t.Follow.MaxCameraOffsetM);
        Assert.Equal(0.4, t.Follow.EdgeMarginM);
        Assert.Equal(0.1, t.Follow.MaxFrameDeltaSeconds);
        Assert.Equal(0.12, t.PunchIn.JabM);
        Assert.Equal(0.2, t.PunchIn.CrossM);
        Assert.Equal(0.3, t.PunchIn.MaxM);
        Assert.Equal(0.1, t.PunchIn.AttackSeconds);
        Assert.Equal(0.08, t.PunchIn.HoldSeconds);
        Assert.Equal(0.3, t.PunchIn.ReturnSeconds);
    }

    [Theory]
    [InlineData("easeOutCubic", CameraEasing.EaseOutCubic)]
    [InlineData("smoothstep", CameraEasing.Smoothstep)]
    [InlineData("linear", CameraEasing.Linear)]
    public void Every_allowed_easing_name_parses(string name, CameraEasing expected)
    {
        var t = CameraTuning.Parse(TestData.CameraEdited(n => n["intro"]!["easing"] = name));
        Assert.Equal(expected, t.Intro.Easing);
    }

    public static IEnumerable<object[]> BadCases()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        foreach (var key in AllKeys)
        {
            var (group, name) = Split(key);
            yield return Case(key, n => n[group]!.AsObject().Remove(name));
        }

        static Action<JsonNode> Set(string key, JsonNode? value)
        {
            var (group, name) = Split(key);
            return n => n[group]![name] = value;
        }

        yield return Case("intro.zoomSeconds", Set("intro.zoomSeconds", 0));
        yield return Case("intro.zoomSeconds", Set("intro.zoomSeconds", 1.6));
        yield return Case("intro.holdSeconds", Set("intro.holdSeconds", -0.1));
        yield return Case("intro.easing", Set("intro.easing", "bounce"));
        yield return Case("intro.easing", Set("intro.easing", 3));
        yield return Case("intro.endDistanceM", Set("intro.endDistanceM", 9.5));
        yield return Case("intro.endDistanceM", Set("intro.endDistanceM", 7.0));
        yield return Case("intro.endDistanceM", Set("intro.endDistanceM", 8.0));

        foreach (var key in new[]
        {
            "baseline.distanceM", "baseline.heightM", "baseline.fovDeg", "ring.halfWidthM", "ring.halfDepthM",
            "intro.startDistanceM", "intro.endDistanceM", "intro.startHeightM", "intro.endHeightM", "intro.startFovDeg", "intro.endFovDeg",
            "follow.smoothSeconds", "follow.maxFrameDeltaSeconds", "punchIn.attackSeconds", "punchIn.returnSeconds",
        })
        {
            yield return Case(key, Set(key, 0));
            yield return Case(key, Set(key, -1));
        }

        foreach (var value in new double[] { 0, 1, -0.1, 1.2 })
        {
            yield return Case("follow.playerShare", Set("follow.playerShare", value));
        }

        yield return Case("follow.edgeMarginM", Set("follow.edgeMarginM", -0.1));
        yield return Case("follow.maxCameraOffsetM", Set("follow.maxCameraOffsetM", -0.1));
        yield return Case("follow.maxCameraOffsetM", Set("follow.maxCameraOffsetM", 3.5));
        yield return Case("punchIn.jabM", Set("punchIn.jabM", -0.01));
        yield return Case("punchIn.crossM", Set("punchIn.crossM", -0.01));
        yield return Case("punchIn.holdSeconds", Set("punchIn.holdSeconds", -0.01));
        yield return Case("punchIn.maxM", Set("punchIn.maxM", 0.1));
        yield return Case("punchIn.maxM", Set("punchIn.maxM", 0.19));
        yield return Case("punchIn.maxM", Set("punchIn.maxM", 0.32));
        yield return Case("punchIn.maxM", Set("punchIn.maxM", 0.45));
        yield return Case("intro.startFovDeg", Set("intro.startFovDeg", "wide"));
    }

    [Theory]
    [MemberData(nameof(BadCases))]
    public void A_bad_file_throws_naming_the_bad_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<CameraDataException>(() => CameraTuning.Parse(TestData.CameraEdited(edit)));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_that_is_not_json_throws_a_camera_data_error()
    {
        Assert.Throws<CameraDataException>(() => CameraTuning.Parse("{ nope"));
    }

    [Fact]
    public void The_boundary_values_that_are_allowed_parse()
    {
        // zoomSeconds exactly 1.5, holdSeconds 0, edgeMarginM 0, maxCameraOffsetM equal to the ring half width, maxM exactly 0.1 x end distance.
        var t = CameraTuning.Parse(TestData.CameraEdited(n =>
        {
            n["intro"]!["zoomSeconds"] = 1.5;
            n["intro"]!["holdSeconds"] = 0;
            n["follow"]!["edgeMarginM"] = 0;
            n["follow"]!["maxCameraOffsetM"] = 3.0;
            n["punchIn"]!["maxM"] = 0.31;
        }));
        Assert.Equal(1.5, t.Intro.ZoomSeconds);
        Assert.Equal(0.31, t.PunchIn.MaxM);
    }
}
