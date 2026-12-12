using System;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC1 of docs/specs/ai-opponent.md: the shipped values parse, every bad copy throws AiDataException naming the key.</summary>
public class AiTuningTests
{
    [Fact]
    public void ShippedFileYieldsEveryValue()
    {
        var t = TestData.Ai();
        Assert.Equal((60, 18, 0.10, 0.15), (t.IdleFrames, t.DelayFrames, t.InsideReachM, t.RangeSlackM));
        Assert.Equal((30, 75, 0.6, 15), (t.MeasureMinFrames, t.MeasureMaxFrames, t.MeasureGuardChance, t.TellFrames));
        Assert.Equal((5.0, 3.0, 2.0, 0.25), (t.JabWeight, t.CrossWeight, t.OneTwoWeight, t.BodyChance));
        Assert.Equal((20, 40, 20, 45, 15), (t.BackOffMinFrames, t.BackOffMaxFrames, t.PauseMinFrames, t.PauseMaxFrames, t.GuardFrames));
        Assert.Equal((0.35, 0.15, 30, 0.2, 45), (t.DefendGuardChance, t.DefendSlipChance, t.DefendGuardHoldFrames, t.DefendMaxGapOverReachM, t.CpuTextFrames));
    }

    public static TheoryData<string, string, object?> Bad() => new()
    {
        { "start.idleFrames", "start.idleFrames", null },
        { "start.idleFrames", "start.idleFrames", 181 },
        { "start.idleFrames", "start.idleFrames", 10.5 },
        { "perception.delayFrames", "perception.delayFrames", 5 },
        { "approach.insideReachM", "approach.insideReachM", 0.31 },
        { "approach.rangeSlackM", "approach.rangeSlackM", 0.04 },
        { "measure.minFrames", "measure.minFrames", 14 },
        { "measure.maxFrames", "measure.maxFrames", 29 },
        { "measure.maxFrames", "measure.maxFrames", 181 },
        { "measure.guardChance", "measure.guardChance", 1.1 },
        { "measure.tellFrames", "measure.tellFrames", 31 },
        { "measure.tellFrames", "measure.tellFrames", 5 },
        { "attack.jabWeight", "attack.jabWeight", -1 },
        { "attack.crossWeight", "attack.crossWeight", 11 },
        { "attack.bodyChance", "attack.bodyChance", 0.61 },
        { "recover.backOffMinFrames", "recover.backOffMinFrames", 61 },
        { "recover.backOffMaxFrames", "recover.backOffMaxFrames", 19 },
        { "recover.pauseMinFrames", "recover.pauseMinFrames", 9 },
        { "recover.pauseMaxFrames", "recover.pauseMaxFrames", 19 },
        { "recover.guardFrames", "recover.guardFrames", 31 },
        { "recover.guardFrames", "recover.guardFrames", 21 },
        { "defend.guardChance", "defend.guardChance", -0.1 },
        { "defend.slipChance", "defend.slipChance", 0.7 },
        { "defend.guardHoldFrames", "defend.guardHoldFrames", 9 },
        { "defend.maxGapOverReachM", "defend.maxGapOverReachM", 0.6 },
        { "feedback.cpuTextFrames", "feedback.cpuTextFrames", 19 },
    };

    [Theory]
    [MemberData(nameof(Bad))]
    public void BadValueThrowsNamingTheKey(string key, string expectedInMessage, object? value)
    {
        var parts = key.Split('.');
        var text = TestData.AiEdited(r =>
        {
            var block = r[parts[0]]!.AsObject();
            if (value is null)
            {
                block.Remove(parts[1]);
            }
            else
            {
                block[parts[1]] = JsonValue.Create(value);
            }
        });
        var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(text));
        Assert.Contains(expectedInMessage, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AllWeightsZeroThrows()
    {
        var text = TestData.AiEdited(r =>
        {
            foreach (var k in new[] { "jabWeight", "crossWeight", "oneTwoWeight" })
            {
                r["attack"]![k] = 0;
            }
        });
        Assert.Contains("attack", Assert.Throws<AiDataException>(() => AiTuning.Parse(text)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NotJsonThrows() => Assert.Throws<AiDataException>(() => AiTuning.Parse("{"));
}
