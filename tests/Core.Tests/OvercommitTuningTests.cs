using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 AC1 (issue #55): the overcommit and counter blocks of fight-feel.json.</summary>
public class OvercommitTuningTests
{
    private static double N(JsonNode node) => node.GetValue<double>();

    [Fact]
    public void AC1_EveryKeyIsReadWithItsShippedValue()
    {
        var root = JsonNode.Parse(TestData.FightFeelText())!;
        var t = TestData.Overcommit();
        var overcommit = root["overcommit"]!;
        var extra = overcommit["extraRecoveryFrames"]!;
        var counter = root["counter"]!;
        Assert.Equal(0, N(extra["jab"]!));
        Assert.Equal(N(extra["cross"]!), t.CrossExtraFrames);
        Assert.Equal(N(extra["hook"]!), t.HookExtraFrames);
        Assert.Equal(N(extra["uppercut"]!), t.UppercutExtraFrames);
        Assert.Equal(N(overcommit["lurchDeg"]!), t.LurchDeg);
        Assert.Equal(N(counter["damageMult"]!), t.DamageMult);
        Assert.Equal(N(counter["reactionMult"]!), t.ReactionMult);
        Assert.Equal(N(counter["aiPunishChance"]!), t.AiPunishChance);
        Assert.Equal(N(counter["aiPunishDelayFrames"]!), t.AiPunishDelayFrames);
    }

    [Theory]
    [InlineData(FighterState.Jab, 0)]
    [InlineData(FighterState.Cross, 1)]
    [InlineData(FighterState.LeadHook, 2)]
    [InlineData(FighterState.RearHook, 2)]
    [InlineData(FighterState.LeadUppercut, 3)]
    [InlineData(FighterState.RearUppercut, 3)]
    public void TheExtraFramesKeyMapping(FighterState move, int key)
    {
        var t = TestData.Overcommit();
        var expected = new[] { 0, t.CrossExtraFrames, t.HookExtraFrames, t.UppercutExtraFrames }[key];
        Assert.Equal(expected, t.ExtraRecoveryFrames(move));
    }

    [Theory]
    [InlineData("overcommit", "lurchDeg")]
    [InlineData("overcommit", "extraRecoveryFrames")]
    [InlineData("overcommit.extraRecoveryFrames", "jab")]
    [InlineData("overcommit.extraRecoveryFrames", "cross")]
    [InlineData("overcommit.extraRecoveryFrames", "hook")]
    [InlineData("overcommit.extraRecoveryFrames", "uppercut")]
    [InlineData("counter", "damageMult")]
    [InlineData("counter", "reactionMult")]
    [InlineData("counter", "aiPunishChance")]
    [InlineData("counter", "aiPunishDelayFrames")]
    public void AC1_AMissingOrWrongTypeKeyThrowsNamingIt(string block, string key)
    {
        var path = block + "." + key;
        foreach (var damage in new[] { "remove", "string" })
        {
            var text = TestData.FightFeelEdited(root =>
            {
                JsonNode node = root;
                foreach (var part in block.Split('.'))
                {
                    node = node[part]!;
                }

                node.AsObject().Remove(key);
                if (damage == "string")
                {
                    node[key] = "x";
                }
            });
            var ex = Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse(text));
            Assert.Contains(path, ex.Message);
        }
    }

    [Theory]
    [InlineData("overcommit.extraRecoveryFrames.jab", 1)]
    [InlineData("overcommit.extraRecoveryFrames.cross", 9)]
    [InlineData("overcommit.extraRecoveryFrames.cross", -1)]
    [InlineData("overcommit.extraRecoveryFrames.hook", 2.5)]
    [InlineData("overcommit.extraRecoveryFrames.uppercut", 9)]
    [InlineData("overcommit.lurchDeg", 11)]
    [InlineData("overcommit.lurchDeg", -1)]
    [InlineData("counter.damageMult", 0.9)]
    [InlineData("counter.damageMult", 2.1)]
    [InlineData("counter.reactionMult", 0.9)]
    [InlineData("counter.reactionMult", 1.6)]
    [InlineData("counter.aiPunishChance", -0.1)]
    [InlineData("counter.aiPunishChance", 1.1)]
    [InlineData("counter.aiPunishDelayFrames", 11)]
    [InlineData("counter.aiPunishDelayFrames", 1.5)]
    public void AC1_AnOutOfRangeValueThrowsNamingTheKey(string path, double value)
    {
        var text = TestData.FightFeelEdited(root =>
        {
            var parts = path.Split('.');
            JsonNode node = root;
            foreach (var part in parts[..^1])
            {
                node = node[part]!;
            }

            node[parts[^1]] = value;
        });
        var ex = Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse(text));
        Assert.Contains(path, ex.Message);
    }

    [Fact]
    public void AMissingBlockAndBadJsonThrow()
    {
        Assert.Contains("counter", Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse(TestData.FightFeelEdited(r => r.AsObject().Remove("counter")))).Message);
        Assert.Throws<OvercommitDataException>(() => OvercommitTuning.Parse("{"));
    }
}
