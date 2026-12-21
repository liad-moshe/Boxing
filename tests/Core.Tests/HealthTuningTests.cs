using System;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F2 (issue #51): the F2 parser (AC1), the damage factors (AC34) and wear (AC28.3).</summary>
public class HealthTuningTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly int TickRate = TestData.Moves().TickRate;

    private static HealthRules Parse(Action<JsonNode> edit) => HealthRules.Parse(TestData.FightFeelEdited(edit), Roster.StatMax, TickRate);

    private static JsonObject Block(JsonNode root, string name) => root[name]!.AsObject();

    [Fact]
    public void EveryShippedKeyIsReadWithItsShippedValue()
    {
        var file = JsonNode.Parse(TestData.FightFeelText())!;
        var rules = TestData.Health();
        var h = file["health"]!;
        Assert.Equal(h["enabled"]!.GetValue<bool>(), rules.Health.Enabled);
        Assert.Equal(h["max"]!.GetValue<double>(), rules.Health.Max);
        Assert.Equal(h["neutralStat"]!.GetValue<int>(), rules.Health.NeutralStat);
        Assert.Equal(h["headDamage"]!["jab"]!.GetValue<double>(), rules.Health.JabDamage);
        Assert.Equal(h["headDamage"]!["cross"]!.GetValue<double>(), rules.Health.CrossDamage);
        Assert.Equal(h["headDamage"]!["hook"]!.GetValue<double>(), rules.Health.HookDamage);
        Assert.Equal(h["headDamage"]!["uppercut"]!.GetValue<double>(), rules.Health.UppercutDamage);
        Assert.Equal(h["powerPerPoint"]!.GetValue<double>(), rules.Health.PowerPerPoint);
        Assert.Equal(h["chinPerPoint"]!.GetValue<double>(), rules.Health.ChinPerPoint);
        Assert.Equal(h["bodyHealthShare"]!.GetValue<double>(), rules.Health.BodyHealthShare);
        Assert.Equal(h["wearShare"]!.GetValue<double>(), rules.Health.WearShare);
        Assert.Equal(h["wearMaxLossShare"]!.GetValue<double>(), rules.Health.WearMaxLossShare);
        var s = file["scoring"]!;
        Assert.Equal(s["jabWeight"]!.GetValue<double>(), rules.Scoring.JabWeight);
        Assert.Equal(s["powerWeight"]!.GetValue<double>(), rules.Scoring.PowerWeight);
        Assert.Equal(s["bodyWeight"]!.GetValue<double>(), rules.Scoring.BodyWeight);
        Assert.Equal(s["counterBonus"]!.GetValue<double>(), rules.Scoring.CounterBonus);
        Assert.Equal(s["evenMargin"]!.GetValue<double>(), rules.Scoring.EvenMargin);
        Assert.Equal(s["winnerPoints"]!.GetValue<int>(), rules.Scoring.WinnerPoints);
        Assert.Equal(s["loserPoints"]!.GetValue<int>(), rules.Scoring.LoserPoints);
        Assert.Equal(s["knockdownDeduct"]!.GetValue<int>(), rules.Scoring.KnockdownDeduct);
        Assert.Equal(s["roundFloorPoints"]!.GetValue<int>(), rules.Scoring.RoundFloorPoints);
        Assert.Equal(file["boutEnd"]!["roundSeconds"]!.GetValue<double>(), rules.BoutEnd.RoundSeconds);
    }

    public static TheoryData<string> AllKeys() => new()
    {
        "health.enabled", "health.max", "health.neutralStat", "health.headDamage", "health.headDamage.jab", "health.headDamage.cross", "health.headDamage.hook",
        "health.headDamage.uppercut", "health.powerPerPoint", "health.chinPerPoint", "health.bodyHealthShare", "health.wearShare", "health.wearMaxLossShare",
        "scoring.jabWeight", "scoring.powerWeight", "scoring.bodyWeight", "scoring.counterBonus", "scoring.evenMargin", "scoring.winnerPoints",
        "scoring.loserPoints", "scoring.knockdownDeduct", "scoring.roundFloorPoints", "boutEnd.roundSeconds",
    };

    private static JsonObject Parent(JsonNode root, string path, out string key)
    {
        var parts = path.Split('.');
        key = parts[^1];
        var node = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            node = node[parts[i]]!;
        }

        return node.AsObject();
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void AMissingKeyThrowsAndNamesIt(string path)
    {
        var ex = Assert.Throws<HealthDataException>(() => Parse(root => Parent(root, path, out var key).Remove(key)));
        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void AWrongTypeThrowsAndNamesTheKey(string path)
    {
        var ex = Assert.Throws<HealthDataException>(() => Parse(root =>
        {
            var parent = Parent(root, path, out var key);
            parent[key] = "wrong";
        }));
        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("health.max", 49)]
    [InlineData("health.max", 301)]
    [InlineData("health.neutralStat", 0)]
    [InlineData("health.headDamage.jab", 0.4)]
    [InlineData("health.headDamage.cross", 26)]
    [InlineData("health.headDamage.hook", 0)]
    [InlineData("health.headDamage.uppercut", -1)]
    [InlineData("health.powerPerPoint", 0.11)]
    [InlineData("health.chinPerPoint", -0.01)]
    [InlineData("health.bodyHealthShare", 1.1)]
    [InlineData("health.wearShare", 0.31)]
    [InlineData("health.wearMaxLossShare", 0.41)]
    [InlineData("scoring.jabWeight", 6)]
    [InlineData("scoring.counterBonus", -1)]
    [InlineData("scoring.evenMargin", 6)]
    [InlineData("scoring.winnerPoints", 21)]
    [InlineData("scoring.winnerPoints", 10.5)]
    [InlineData("scoring.loserPoints", 10)]
    [InlineData("scoring.knockdownDeduct", 4)]
    [InlineData("scoring.roundFloorPoints", 10)]
    [InlineData("boutEnd.roundSeconds", 29)]
    [InlineData("boutEnd.roundSeconds", 301)]
    [InlineData("boutEnd.roundSeconds", 90.001)]
    public void AValueOutOfRangeOrBreakingACrossRuleThrowsAndNamesTheKey(string path, double value)
    {
        var ex = Assert.Throws<HealthDataException>(() => Parse(root =>
        {
            var parent = Parent(root, path, out var key);
            parent[key] = value;
        }));
        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APowerOrChinFactorOutsideHalfToOneAndAHalfThrowsNamingTheKey()
    {
        var power = Assert.Throws<HealthDataException>(() => Parse(root => { Block(root, "health")["neutralStat"] = 1; Block(root, "health")["powerPerPoint"] = 0.1; }));
        Assert.Contains("health.powerPerPoint", power.Message, StringComparison.Ordinal);
        var chin = Assert.Throws<HealthDataException>(() => Parse(root => { Block(root, "health")["neutralStat"] = 1; Block(root, "health")["chinPerPoint"] = 0.1; }));
        Assert.Contains("health.chinPerPoint", chin.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AllThreeScoringWeightsZeroThrows()
    {
        var ex = Assert.Throws<HealthDataException>(() => Parse(root =>
        {
            foreach (var key in new[] { "jabWeight", "powerWeight", "bodyWeight" })
            {
                Block(root, "scoring")[key] = 0;
            }
        }));
        Assert.Contains("scoring.jabWeight", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARoundLengthThatIsNotAWholeNumberOfTicksThrows()
    {
        var ex = Assert.Throws<HealthDataException>(() => HealthRules.Parse(TestData.FightFeelEdited(root => Block(root, "boutEnd")["roundSeconds"] = 90.5), Roster.StatMax, 1));
        Assert.Contains("boutEnd.roundSeconds", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FactorsFollowTheStatFormulaForEveryStat()
    {
        var h = TestData.Health().Health;
        for (var stat = 1; stat <= Roster.StatMax; stat++)
        {
            Assert.Equal(1 + ((stat - h.NeutralStat) * h.PowerPerPoint), h.PowerFactor(stat), 12);
            Assert.Equal(1 - ((stat - h.NeutralStat) * h.ChinPerPoint), h.ChinFactor(stat), 12);
        }
    }

    [Fact]
    public void WearLowersTheMaxByTheShareOfEveryLossAndStopsAtTheFloor()
    {
        var h = TestData.Health().Health;
        var health = new Health(h);
        var total = 0.0;
        foreach (var loss in new[] { 2.0, 4.5, 7.0, 0.3, 11.0 })
        {
            total += health.Lose(loss);
            Assert.Equal(Math.Max(h.WearFloor, h.Max - (h.WearShare * total)), health.Max, 9);
            Assert.True(health.Current <= health.Max && health.Current >= 0);
        }

        var heavy = new Health(h with { WearShare = 0.3, WearMaxLossShare = 0.1 });
        heavy.Lose(h.Max);
        Assert.Equal(0.9 * h.Max, heavy.Max, 9);
        Assert.Equal(0, heavy.Current);
    }

    [Fact]
    public void WearShareZeroLeavesTheMaxAlone()
    {
        var h = TestData.Health().Health with { WearShare = 0 };
        var health = new Health(h);
        for (var i = 0; i < 10; i++)
        {
            health.Lose(3);
            Assert.Equal(h.Max, health.Max);
        }
    }

    [Fact]
    public void HealthNeverRisesNorGoesBelowZero()
    {
        var health = new Health(TestData.Health().Health);
        health.Lose(1e6);
        Assert.Equal(0, health.Current);
        health.Lose(5);
        Assert.Equal(0, health.Current);
        health.Set(1e6);
        Assert.Equal(health.Max, health.Current);
        health.Set(-5);
        Assert.Equal(0, health.Current);
    }
}
