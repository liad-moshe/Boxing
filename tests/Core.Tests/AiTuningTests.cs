using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 1a, AC1: parsing and validating data/balance/ai-opponent.json.</summary>
public class AiTuningTests
{
    private static readonly MoveSet Moves = TestData.Moves();

    [Fact]
    public void TheShippedFileYieldsEveryKeyWithItsShippedNumber()
    {
        var file = JsonNode.Parse(TestData.AiText())!;
        var t = TestData.Ai();
        Assert.Equal((int)file["randomSeed"]!, t.RandomSeed);
        Assert.Equal((int)file["start"]!["delayFrames"]!, t.StartDelayFrames);
        Assert.Equal((double)file["approach"]!["engageGapM"]!, t.EngageGapM);
        Assert.Equal((double)file["approach"]!["reengageMarginM"]!, t.ReengageMarginM);
        Assert.Equal((int)file["stalk"]!["thinkIntervalFrames"]!, t.ThinkIntervalFrames);
        Assert.Equal((double)file["stalk"]!["attackChance"]!, t.AttackChance);
        Assert.Equal((int)file["attack"]!["tellFrames"]!, t.TellFrames);
        Assert.Equal((int)file["attack"]!["followUpDelayFrames"]!, t.FollowUpDelayFrames);
        Assert.Equal(file["attack"]!["plans"]!.AsArray().Select(p => (string)p!["name"]!), t.Plans.Select(p => p.Name));
        Assert.Equal(file["attack"]!["plans"]!.AsArray().Select(p => (double)p!["weight"]!), t.Plans.Select(p => p.Weight));
        Assert.Equal(file["attack"]!["plans"]!.AsArray().Select(p => p!["punches"]!.AsArray().Count), t.Plans.Select(p => p.Punches.Count));
        Assert.Equal((int)file["recover"]!["backOffFrames"]!, t.BackOffFrames);
        Assert.Equal((int)file["recover"]!["cooldownFrames"]!, t.CooldownFrames);
        Assert.Equal((int)file["defence"]!["reactDelayFrames"]!, t.ReactDelayFrames);
        Assert.Equal((double)file["defence"]!["guardChance"]!, t.GuardChance);
        Assert.Equal((double)file["defence"]!["slipChance"]!, t.SlipChance);
        Assert.Equal((int)file["defence"]!["guardHoldFrames"]!, t.GuardHoldFrames);
        Assert.Equal((double)file["defence"]!["counterChance"]!, t.CounterChance);
        Assert.Equal(FighterState.Cross, t.CounterPunch);
        Assert.Equal((int)file["defence"]!["cooldownFrames"]!, t.DefenceCooldownFrames);
        Assert.Equal((double)file["checks"]!["coreBudgetMs"]!, t.CoreBudgetMs);
        Assert.Equal((double)file["checks"]!["maxTickMs"]!, t.MaxTickMs);
        Assert.Equal(new[] { PunchTarget.Body, PunchTarget.Head }, t.Plans.Last().Punches.Select(p => p.Target));
    }

    private static JsonArray Plans(JsonNode root) => root["attack"]!["plans"]!.AsArray();

    private static JsonNode Plan(string name, double weight, params string[] punches) => new JsonObject
    {
        ["name"] = name,
        ["weight"] = weight,
        ["punches"] = new JsonArray(punches.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray()),
    };

    private static void SetPlans(JsonNode root, params JsonNode[] plans) => root["attack"]!["plans"] = new JsonArray(plans);

    [Fact]
    public void AnInvalidCopyThrowsAndNamesTheBadKeyOrPlan()
    {
        var bad = new (string Fragment, Action<JsonNode> Edit)[]
        {
            ("delayFrames", r => r["start"]!.AsObject().Remove("delayFrames")),
            ("delayFrames", r => r["start"]!["delayFrames"] = 60.5),
            ("delayFrames", r => r["start"]!["delayFrames"] = 181),
            ("thinkIntervalFrames", r => r["stalk"]!["thinkIntervalFrames"] = 4),
            ("tellFrames", r => r["attack"]!["tellFrames"] = 5),
            ("followUpDelayFrames", r => r["attack"]!["followUpDelayFrames"] = 7),
            ("backOffFrames", r => r["recover"]!["backOffFrames"] = 61),
            ("cooldownFrames", r => r["recover"]!["cooldownFrames"] = 19),
            ("reengageMarginM", r => r["approach"]!["reengageMarginM"] = 0.5),
            ("engageGapM", r => r["approach"]!["engageGapM"] = Moves.MinSeparationM),
            ("engageGapM", r => r["approach"]!["engageGapM"] = Moves.Get(FighterState.Jab).ReachM + 0.01),
            ("attackChance", r => r["stalk"]!["attackChance"] = 1.5),
            ("counterChance", r => r["defence"]!["counterChance"] = -0.1),
            ("guardChance", r => { r["defence"]!["guardChance"] = 0.6; r["defence"]!["slipChance"] = 0.6; }),
            ("plans", r => SetPlans(r)),
            ("Zero", r => SetPlans(r, Plan("Zero", 1))),
            ("Three", r => SetPlans(r, Plan("Three", 1, "jab", "cross", "jab"))),
            ("Hook", r => SetPlans(r, Plan("Hook", 1, "leadHook"))),
            ("Legs", r => SetPlans(r, Plan("Legs", 1, "jab:legs"))),
            ("Heavy", r => SetPlans(r, Plan("Heavy", 0, "jab"))),
            ("Twin", r => SetPlans(r, Plan("Twin", 1, "jab"), Plan("Twin", 1, "cross"))),
            ("CrossJab", r => SetPlans(r, Plan("CrossJab", 1, "cross", "jab"))),
            ("counterPunch", r => r["defence"]!["counterPunch"] = "leadHook"),
            ("maxTickMs", r => r["checks"]!["maxTickMs"] = 0),
        };
        foreach (var (fragment, edit) in bad)
        {
            var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(TestData.AiEdited(edit), Moves));
            Assert.Contains(fragment, ex.Message);
        }
    }

    [Fact]
    public void ABodyJabThenCrossIsAcceptedBecauseItStartsANamedCombo()
    {
        var text = TestData.AiEdited(r => SetPlans(r, Plan("Body", 1, "jab:body", "cross:head"), Plan("Solo", 2, "cross:body")));
        Assert.Equal(new[] { "Body", "Solo" }, AiTuning.Parse(text, Moves).Plans.Select(p => p.Name));
    }
}
