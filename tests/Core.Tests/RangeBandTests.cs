using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F3 (issue #53, docs/specs/range-bands-reach.md): the rangeBands and reach data (AC1.1, AC1.2), the band rule and its hysteresis (AC12.1 to AC12.3, R1).</summary>
public class RangeBandTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly RangeTuning T = TestData.Range();
    private static readonly AiTuning Idle = TestData.AiNoDefence() with { AttackChance = 0 };

    private static void EditAndExpect(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<RangeDataException>(() => RangeTuning.Parse(TestData.FightFeelEdited(edit), Moves, Roster.StatMax));
        Assert.Contains(key, ex.Message);
    }

    [Fact]
    public void AC1_1_TheShippedBlocksAreReadWithTheirValues()
    {
        var root = JsonNode.Parse(TestData.FightFeelText())!;
        Assert.Equal((double)root["rangeBands"]!["pocketMaxM"]!, T.PocketMaxM);
        Assert.Equal((double)root["rangeBands"]!["midMaxM"]!, T.MidMaxM);
        Assert.Equal((double)root["rangeBands"]!["hysteresisM"]!, T.HysteresisM);
        Assert.Equal((int)root["reach"]!["neutralStat"]!, T.NeutralStat);
        Assert.Equal((double)root["reach"]!["perStatPointShare"]!, T.PerStatPointShare);
        Assert.Equal((double)root["reach"]!["maxShare"]!, T.MaxShare);
    }

    [Theory]
    [InlineData("rangeBands", "pocketMaxM")]
    [InlineData("rangeBands", "midMaxM")]
    [InlineData("rangeBands", "hysteresisM")]
    [InlineData("reach", "neutralStat")]
    [InlineData("reach", "perStatPointShare")]
    [InlineData("reach", "maxShare")]
    public void AC1_1_And_AC1_2_AMissingOrWrongTypeKeyThrowsNamingIt(string block, string key)
    {
        EditAndExpect($"{block}.{key}", r => ((JsonObject)r[block]!).Remove(key));
        EditAndExpect($"{block}.{key}", r => r[block]![key] = "x");
    }

    [Theory]
    [InlineData("rangeBands", "pocketMaxM", 0.3)]
    [InlineData("rangeBands", "pocketMaxM", 1.3)] // pocketMaxM + hysteresisM must stay below midMaxM
    [InlineData("rangeBands", "midMaxM", 1.3)] // below the longest base reach x (1 + maxShare) = 1.325
    [InlineData("rangeBands", "midMaxM", 1.7)]
    [InlineData("rangeBands", "hysteresisM", 0.01)]
    [InlineData("rangeBands", "hysteresisM", 0.2)]
    [InlineData("reach", "neutralStat", 5.5)]
    [InlineData("reach", "neutralStat", 11)]
    [InlineData("reach", "perStatPointShare", -0.01)]
    [InlineData("reach", "perStatPointShare", 0.05)]
    [InlineData("reach", "maxShare", 0.1)]
    public void AC1_1_And_AC1_2_AnOutOfRangeOrRuleBreakingValueThrowsNamingTheKey(string block, string key, double value)
    {
        EditAndExpect($"{block}.{key}", r => r[block]![key] = value);
    }

    [Fact]
    public void AC1_2_E3_AStalkZoneThatReachesOutsideThrowsNamingTheEngageGapWhenTheBoutIsBuilt()
    {
        var setup = new RangeSetup(T, 5, 5);
        _ = new Bout(Moves, Idle, -1.5, 1.5, null, null, null, setup);
        var wide = Idle with { ReengageMarginM = T.MidMaxM - Idle.EngageGapM + 0.05 };
        var ex = Assert.Throws<RangeDataException>(() => new Bout(Moves, wide, -1.5, 1.5, null, null, null, setup));
        Assert.Contains("approach.engageGapM", ex.Message);
        Assert.True(Idle.EngageGapM + Idle.ReengageMarginM <= T.MidMaxM, "shipped E3");
    }

    [Fact]
    public void AC12_1_TheBandFollowsTheScriptedGapSequenceWithHysteresisOnlyWhenMovingFarther()
    {
        var (p, m, h) = (T.PocketMaxM, T.MidMaxM, T.HysteresisM);
        var gaps = new[] { 3.0, m + 0.01, m, p + 0.01, p, p - 0.1, p + 0.01, p + h, p + h + 0.01, m, m + h, m + h + 0.01, m + 0.01, m };
        var expected = new[]
        {
            RangeBand.Outside, RangeBand.Outside, RangeBand.Mid, RangeBand.Mid, RangeBand.Pocket, RangeBand.Pocket, RangeBand.Pocket,
            RangeBand.Pocket, RangeBand.Mid, RangeBand.Mid, RangeBand.Mid, RangeBand.Outside, RangeBand.Outside, RangeBand.Mid,
        };

        var band = T.PlainBand(3.0);
        Assert.Equal(RangeBand.Outside, band);
        var probeGap = 3.0;
        var calls = 0;
        var bout = new Bout(Moves, Idle, -1.5, 1.5, (_, _) =>
        {
            calls++;
            return probeGap;
        }, null, null, new RangeSetup(T, 5, 5));
        Assert.Equal(RangeBand.Outside, bout.Band);
        for (var i = 0; i < gaps.Length; i++)
        {
            band = T.Next(band, gaps[i]);
            probeGap = gaps[i];
            bout.Tick(default);
            Assert.Equal(expected[i], band);
            Assert.Equal(expected[i], bout.Band);
            Assert.Equal(i + 1, calls);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AC12_2_AGapOscillatingByHalfTheHysteresisNeverChangesTheBandAndOneAndAHalfChangesItOncePerCrossing(bool pocketBoundary)
    {
        var (boundary, near, far) = pocketBoundary ? (T.PocketMaxM, RangeBand.Pocket, RangeBand.Mid) : (T.MidMaxM, RangeBand.Mid, RangeBand.Outside);
        var h = T.HysteresisM;
        var band = near;
        for (var tick = 0; tick < 600; tick++)
        {
            band = T.Next(band, boundary + ((tick % 2 == 0 ? 1 : -1) * h / 2));
            Assert.Equal(near, band);
        }

        var changes = 0;
        for (var tick = 0; tick < 600; tick++)
        {
            var before = band;
            band = T.Next(band, boundary + ((tick % 2 == 0 ? 1 : -1) * h * 1.5));
            Assert.Equal(tick % 2 == 0 ? far : near, band);
            changes += band != before ? 1 : 0;
        }

        Assert.True(changes >= 599);
    }

    [Fact]
    public void AC12_2_ANewBoutStartsInThePlainBandOfItsStartGap()
    {
        foreach (var gap in new[] { Moves.MinSeparationM, T.PocketMaxM, T.MidMaxM, 3.0 })
        {
            var bout = new Bout(Moves, Idle, Roster.PlayerX, Roster.PlayerX + gap, null, null, null, new RangeSetup(T, 5, 5));
            Assert.Equal(T.PlainBand(gap), bout.Band);
        }

        Assert.Null(new Bout(Moves, Idle, -1.5, 1.5).Band);
    }

    [Fact]
    public void AC12_3_AnEndedBoutKeepsItsBand()
    {
        var health = new HealthSetup(TestData.Health() with { BoutEnd = new BoutEndTuning(30) }, 5, 5, 5, 5);
        var probeGap = 0.9;
        var bout = new Bout(Moves, Idle, -0.45, 0.45, (_, _) => probeGap, null, health, new RangeSetup(T, 5, 5));
        while (bout.Result is null)
        {
            bout.Tick(default);
        }

        var ended = bout.Band;
        Assert.Equal(RangeBand.Pocket, ended);
        probeGap = 3.0;
        for (var i = 0; i < 600; i++)
        {
            bout.Tick(new FighterInput(MoveAxis: -1));
            Assert.Equal(ended, bout.Band);
        }
    }
}
