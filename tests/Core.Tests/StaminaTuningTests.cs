using System;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48) AC1: the stamina block is read from data/balance/fight-feel.json and every bad copy names its key.</summary>
public class StaminaTuningTests
{
    private static readonly int StatMax = TestData.Roster().StatMax;

    private static JsonNode Shipped() => JsonNode.Parse(TestData.FightFeelText())!["stamina"]!;

    private static double N(JsonNode node, string key) => node[key]!.GetValue<double>();

    [Fact]
    public void EveryKeyOfTheShippedBlockIsReadWithItsShippedValue()
    {
        var t = TestData.Stamina();
        var b = Shipped();
        var c = b["costs"]!;
        Assert.Equal(b["enabled"]!.GetValue<bool>(), t.Enabled);
        Assert.Equal(N(b, "baseMax"), t.BaseMax);
        Assert.Equal((int)N(b, "neutralStat"), t.NeutralStat);
        Assert.Equal(N(b, "perStatPointShare"), t.PerStatPointShare);
        Assert.Equal(N(c, "jab"), t.Costs.Jab);
        Assert.Equal(N(c, "cross"), t.Costs.Cross);
        Assert.Equal(N(c, "hook"), t.Costs.Hook);
        Assert.Equal(N(c, "uppercut"), t.Costs.Uppercut);
        Assert.Equal(N(c, "slip"), t.Costs.Slip);
        Assert.Equal(N(c, "blockedHit"), t.Costs.BlockedHit);
        Assert.Equal(N(c, "whiffExtra"), t.Costs.WhiffExtra);
        Assert.Equal(N(b, "regenPerSecond"), t.RegenPerSecond);
        Assert.Equal((int)N(b, "regenDelayFrames"), t.RegenDelayFrames);
        Assert.Equal(N(b, "restRegenMult"), t.RestRegenMult);
        Assert.Equal(N(b, "guardRegenMult"), t.GuardRegenMult);
        Assert.Equal(N(b, "tiredShare"), t.TiredShare);
        Assert.Equal(N(b, "exhaustedShare"), t.ExhaustedShare);
        Assert.Equal(N(b, "conditionHysteresis"), t.ConditionHysteresis);
        Assert.Equal((int)N(b, "tiredStartupExtraFrames"), t.TiredStartupExtraFrames);
        Assert.Equal((int)N(b, "exhaustedStartupExtraFrames"), t.ExhaustedStartupExtraFrames);
        Assert.Equal(N(b, "tiredDamageMult"), t.TiredDamageMult);
        Assert.Equal(N(b, "exhaustedDamageMult"), t.ExhaustedDamageMult);
    }

    private static string Bad(string key, JsonNode? value, string? costKey = null) => TestData.FightFeelEdited(root =>
    {
        var holder = costKey is null ? root["stamina"]! : root["stamina"]!["costs"]!;
        holder.AsObject().Remove(costKey ?? key);
        if (value is not null)
        {
            holder[costKey ?? key] = value;
        }
    });

    private static void ExpectNames(string json, string key)
    {
        var ex = Assert.Throws<StaminaDataException>(() => StaminaTuning.Parse(json, StatMax));
        Assert.Contains(key, ex.Message);
    }

    [Theory]
    [InlineData("baseMax", 49.9)]
    [InlineData("baseMax", 200.1)]
    [InlineData("neutralStat", 0)]
    [InlineData("neutralStat", 11)]
    [InlineData("neutralStat", 5.5)]
    [InlineData("perStatPointShare", -0.01)]
    [InlineData("perStatPointShare", 0.081)]
    [InlineData("regenPerSecond", 0.9)]
    [InlineData("regenPerSecond", 41)]
    [InlineData("regenDelayFrames", -1)]
    [InlineData("regenDelayFrames", 181)]
    [InlineData("regenDelayFrames", 30.5)]
    [InlineData("restRegenMult", 0.9)]
    [InlineData("restRegenMult", 4.1)]
    [InlineData("guardRegenMult", -0.1)]
    [InlineData("guardRegenMult", 1.1)]
    [InlineData("tiredShare", 0.09)]
    [InlineData("tiredShare", 0.61)]
    [InlineData("exhaustedShare", 0.01)]
    [InlineData("conditionHysteresis", -0.01)]
    [InlineData("conditionHysteresis", 0.16)]
    [InlineData("tiredStartupExtraFrames", 5)]
    [InlineData("tiredStartupExtraFrames", 1.5)]
    [InlineData("exhaustedStartupExtraFrames", 7)]
    [InlineData("tiredDamageMult", 0.29)]
    [InlineData("tiredDamageMult", 1.01)]
    [InlineData("exhaustedDamageMult", 0.29)]
    public void AnOutOfRangeOrNonWholeValueThrowsNamingTheKey(string key, double value)
    {
        var max = StatMax;
        Assert.True(max > 0);
        ExpectNames(Bad(key, value), $"stamina.{key}");
    }

    [Theory]
    [InlineData("jab")]
    [InlineData("cross")]
    [InlineData("hook")]
    [InlineData("uppercut")]
    [InlineData("slip")]
    [InlineData("blockedHit")]
    [InlineData("whiffExtra")]
    public void ACostKeyMissingOfTheWrongTypeOrOutOfRangeThrowsNamingTheKey(string key)
    {
        ExpectNames(Bad(key, null, key), $"stamina.costs.{key}");
        ExpectNames(Bad(key, "4", key), $"stamina.costs.{key}");
        ExpectNames(Bad(key, -1, key), $"stamina.costs.{key}");
        ExpectNames(Bad(key, 30.5, key), $"stamina.costs.{key}");
    }

    [Fact]
    public void EveryKeyMissingOrOfTheWrongTypeThrowsNamingTheKey()
    {
        var block = Shipped().AsObject();
        foreach (var key in block.Select(p => p.Key).Where(k => !k.StartsWith('_') && k != "costs"))
        {
            ExpectNames(Bad(key, null), key);
            ExpectNames(Bad(key, "text"), key);
        }

        ExpectNames(Bad("costs", null), "costs");
    }

    [Fact]
    public void BreakingACrossKeyRuleThrowsNamingTheKey()
    {
        var t = TestData.Stamina();
        ExpectNames(Bad("exhaustedShare", t.TiredShare - t.ConditionHysteresis + 0.01), "stamina.exhaustedShare");
        ExpectNames(Bad("exhaustedStartupExtraFrames", t.TiredStartupExtraFrames - 1), "stamina.exhaustedStartupExtraFrames");
        ExpectNames(Bad("exhaustedDamageMult", t.TiredDamageMult + 0.01), "stamina.exhaustedDamageMult");

        // A stat in 1..statMax giving max below 0.5 x baseMax: neutral stat 10 with a steep slope puts stat 1 at 1 - 9 x 0.08 = 0.28.
        var steep = TestData.FightFeelEdited(root =>
        {
            root["stamina"]!["neutralStat"] = StatMax;
            root["stamina"]!["perStatPointShare"] = 0.08;
        });
        ExpectNames(steep, "stamina.perStatPointShare");
    }

    [Fact]
    public void MaxFollowsTheStatAndTheDataFile()
    {
        var t = TestData.Stamina();
        Assert.Equal(t.BaseMax, t.MaxFor(t.NeutralStat));
        Assert.Equal(t.BaseMax * (1 + 3 * t.PerStatPointShare), t.MaxFor(t.NeutralStat + 3), 9);
        Assert.Equal(t.BaseMax * (1 - 4 * t.PerStatPointShare), t.MaxFor(t.NeutralStat - 4), 9);
    }

    [Fact]
    public void ACopyThatIsNotJsonOrHasNoStaminaBlockThrows()
    {
        Assert.Throws<StaminaDataException>(() => StaminaTuning.Parse("{", StatMax));
        ExpectNames("{}", "stamina");
    }
}
