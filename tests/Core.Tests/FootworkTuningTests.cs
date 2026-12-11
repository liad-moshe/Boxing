using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

public class FootworkTuningTests
{
    [Fact]
    public void Shipped_file_yields_every_key_with_the_shipped_numbers()
    {
        var t = TestData.Footwork();
        Assert.Equal(0.012, t.Idle.BounceH);
        Assert.Equal(36, t.Idle.BouncePeriodFrames);
        Assert.Equal(18, t.Idle.OpponentPhaseOffsetFrames);
        Assert.Equal(0.6, t.Step.CycleDistanceM);
        Assert.Equal(0.25, t.Step.MaxGapWideningM);
        Assert.Equal(0.03, t.Step.LiftH);
        Assert.Equal(0.0, t.Step.WalkBobH);
        Assert.Equal(8, t.Step.SettleFrames);
        Assert.Equal(0.02, t.Guard.CrouchH);
        Assert.Equal(0.4, t.Guard.BounceShare);
        Assert.Equal(0.02, t.Jab.HipShiftForwardH);
        Assert.Equal(0.015, t.Jab.HipDropH);
        Assert.Equal(0.015, t.Cross.HipShiftForwardH);
        Assert.Equal(0.01, t.Cross.HipDropH);
        Assert.Equal(40, t.Cross.RearFootPivotDeg);
        Assert.Equal(10, t.Cross.RearHeelLiftDeg);
        Assert.Equal(0.6, t.Cross.HipTurnShare);
        Assert.Equal(0.15, t.Slip.HipShiftSideW);
        Assert.Equal(0.04, t.Slip.HipDropH);
        Assert.Equal(12, t.Smoothing.TransitionFrames);
        Assert.Equal(4, t.Smoothing.UpperBodyFrames); // issue #27: was 5 (see Step1DataTests for the startup rule)
    }

    public static IEnumerable<object[]> BadCases()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        foreach (var key in new[] { "idle.bounceH", "idle.bouncePeriodFrames", "idle.opponentPhaseOffsetFrames", "step.cycleDistanceM", "step.maxGapWideningM", "step.liftH", "step.walkBobH", "step.settleFrames", "guard.crouchH", "guard.bounceShare", "jab.hipShiftForwardH", "jab.hipDropH", "cross.hipShiftForwardH", "cross.hipDropH", "cross.rearFootPivotDeg", "cross.rearHeelLiftDeg", "cross.hipTurnShare", "slip.hipShiftSideW", "slip.hipDropH", "smoothing.transitionFrames", "smoothing.upperBodyFrames" })
        {
            var (group, name) = Split(key);
            yield return Case(key, n => n[group]!.AsObject().Remove(name));
        }

        foreach (var key in new[] { "idle.bouncePeriodFrames", "step.cycleDistanceM", "step.maxGapWideningM", "step.settleFrames", "smoothing.transitionFrames", "smoothing.upperBodyFrames" })
        {
            var (group, name) = Split(key);
            yield return Case(key, n => n[group]![name] = 0);
        }

        foreach (var key in new[] { "idle.bounceH", "idle.opponentPhaseOffsetFrames", "step.liftH", "step.walkBobH", "guard.crouchH", "jab.hipShiftForwardH", "jab.hipDropH", "cross.hipShiftForwardH", "cross.hipDropH", "cross.rearFootPivotDeg", "cross.rearHeelLiftDeg", "slip.hipShiftSideW", "slip.hipDropH" })
        {
            var (group, name) = Split(key);
            yield return Case(key, n => n[group]![name] = -1);
        }

        foreach (var key in new[] { "guard.bounceShare", "cross.hipTurnShare" })
        {
            var (group, name) = Split(key);
            yield return Case(key, n => n[group]![name] = 1.5);
            yield return Case(key, n => n[group]![name] = -0.1);
        }

        yield return Case("step.maxGapWideningM", n => n["step"]!["maxGapWideningM"] = 0.7);
    }

    [Theory]
    [MemberData(nameof(BadCases))]
    public void Bad_data_throws_and_names_the_key(string key, Action<JsonNode> edit)
    {
        var text = TestData.FootworkEdited(edit);
        var ex = Assert.Throws<FootworkDataException>(() => FootworkTuning.Parse(text));
        Assert.Contains(key.Split('.')[1], ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Zero_walk_bob_is_valid()
    {
        var text = TestData.FootworkEdited(n => n["step"]!["walkBobH"] = 0);
        Assert.Equal(0.0, FootworkTuning.Parse(text).Step.WalkBobH);
    }

    [Fact]
    public void Invalid_json_throws()
    {
        Assert.Throws<FootworkDataException>(() => FootworkTuning.Parse("{ nope"));
    }

    private static (string Group, string Name) Split(string key)
    {
        var parts = key.Split('.');
        return (parts[0], parts[1]);
    }
}
