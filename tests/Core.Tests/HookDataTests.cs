using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 2, AC20: the hook moves, the cancel matrix, the hook visual keys and reaction.hook (shipped values and validation).</summary>
public class HookDataTests
{
    private static readonly FighterState[] Hooks = { FighterState.LeadHook, FighterState.RearHook };

    private static MoveSet Parse(string text)
    {
        var roster = TestData.Roster();
        return MoveSet.Parse(text, roster.PlayerX, roster.OpponentX);
    }

    [Fact]
    public void The_hooks_exist_with_whole_frames_a_positive_reach_in_range_and_totals_between_the_cross_and_twice_the_jab()
    {
        var m = TestData.Moves();
        var cross = m.Get(FighterState.Cross).TotalFrames;
        var jab = m.Get(FighterState.Jab).TotalFrames;
        foreach (var hook in Hooks)
        {
            var def = m.Get(hook);
            Assert.True(def.StartupFrames >= 1 && def.ActiveFrames >= 1 && def.RecoveryFrames >= 1);
            Assert.InRange(def.ReachM, 0.85, 1.00);
            Assert.True(def.TotalFrames >= cross, $"{hook} total {def.TotalFrames} is below the cross total {cross}");
            Assert.True(def.TotalFrames <= 2 * jab, $"{hook} total {def.TotalFrames} is above twice the jab total {2 * jab}");
        }

        Assert.InRange(m.Get(FighterState.LeadHook).StartupFrames, 6, 8);
        Assert.InRange(m.Get(FighterState.RearHook).StartupFrames, 7, 9);
    }

    /// <summary>The cancel matrix of C1 for the punches this build throws (step 3, all six): lead hand (jab, lead hook, lead uppercut) and rear hand (cross, rear hook, rear uppercut).</summary>
    [Fact]
    public void Every_cancel_list_equals_the_matrix_of_c1_for_the_built_punches()
    {
        var m = TestData.Moves();
        var lead = new[] { FighterState.Jab, FighterState.LeadHook, FighterState.LeadUppercut };
        var rear = new[] { FighterState.Cross, FighterState.RearHook, FighterState.RearUppercut };
        var slips = new[] { FighterState.SlipLeft, FighterState.SlipRight };

        foreach (var from in lead)
        {
            // The lead hand may also double (jab, lead hook), but never an uppercut with the same hand.
            Assert.Equal(rear.Concat(new[] { FighterState.Jab, FighterState.LeadHook }).Concat(slips).OrderBy(s => s), m.Get(from).CancelInto.OrderBy(s => s));
        }

        foreach (var from in rear)
        {
            Assert.Equal(lead.Concat(slips).OrderBy(s => s), m.Get(from).CancelInto.OrderBy(s => s));
        }

        foreach (var from in slips)
        {
            Assert.Equal(lead.Concat(rear).OrderBy(s => s), m.Get(from).CancelInto.OrderBy(s => s));
        }
    }

    [Fact]
    public void A_cancel_list_may_name_an_uppercut_and_a_typo_still_throws()
    {
        var withUppercuts = TestData.MovesEdited(r => r["moves"]!["jab"]!["cancelInto"] = new JsonArray("jab", "rearUppercut", "leadUppercut"));
        Assert.Equal(new[] { FighterState.Jab, FighterState.RearUppercut, FighterState.LeadUppercut }, withUppercuts.Get(FighterState.Jab).CancelInto);

        var ex = Assert.Throws<MoveDataException>(() => TestData.MovesEdited(r => r["moves"]!["jab"]!["cancelInto"] = new JsonArray("jab", "rearUppercutt")));
        Assert.Contains("rearUppercutt", ex.Message);
    }

    [Fact]
    public void The_hook_visual_keys_are_inside_their_ranges_and_give_the_full_scale_turn_of_fifty_degrees()
    {
        var v = TestData.Moves().Visual;
        Assert.InRange(v.LeadHookTorsoTurnDeg, 5, 35);
        Assert.InRange(v.RearHookTorsoTurnDeg, 5, 35);
        Assert.InRange(v.HookArcW, 0.2, 0.5);
        Assert.InRange(v.HookElbowLiftH, 0.05, 0.15);
        Assert.InRange(v.BentArmMinElbowDeg, 25, 50);

        // The largest turn one way plus the largest the other way, over every punch and slip turn (rear hook 30 + lead hook 20 with the shipped values).
        Assert.Equal(Math.Max(v.CrossTorsoTurnDeg, v.RearHookTorsoTurnDeg) + v.LeadHookTorsoTurnDeg, v.PunchTurnRangeDeg, 1e-12);
        Assert.Equal(v.RearHookTorsoTurnDeg + v.LeadHookTorsoTurnDeg, v.UpperYawRangeDeg, 1e-12);
        Assert.Equal(50.0, v.UpperYawRangeDeg, 1e-12);
    }

    public static IEnumerable<object[]> BadCopies()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        foreach (var (key, low, high) in new[]
        {
            ("leadHookTorsoTurnDeg", 4.0, 36.0), ("rearHookTorsoTurnDeg", 4.0, 36.0), ("hookArcW", 0.1, 0.6), ("hookElbowLiftH", 0.01, 0.2), ("bentArmMinElbowDeg", 20.0, 55.0),
        })
        {
            var k = key;
            var l = low;
            var h = high;
            yield return Case(k, r => r["visual"]!.AsObject().Remove(k));
            yield return Case(k, r => r["visual"]![k] = l);
            yield return Case(k, r => r["visual"]![k] = h);
            yield return Case(k, r => r["visual"]![k] = "x");
        }

        foreach (var hook in new[] { "leadHook", "rearHook" })
        {
            var name = hook;
            yield return Case(name, r => r["moves"]!.AsObject().Remove(name));
            yield return Case("reachM", r => r["moves"]![name]!["reachM"] = 0);
            yield return Case("startupFrames", r => r["moves"]![name]!["startupFrames"] = 0);
            yield return Case("recoveryFrames", r => r["moves"]![name]!["recoveryFrames"] = 2.5);
        }
    }

    [Theory]
    [MemberData(nameof(BadCopies))]
    public void A_bad_hook_copy_throws_and_the_message_names_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<MoveDataException>(() => TestData.MovesEdited(edit));
        Assert.Contains(key, ex.Message);
    }

    [Fact]
    public void Reaction_hook_parses_with_amounts_at_most_the_crosses_and_whole_frame_counts()
    {
        var t = TestData.HitReaction().Reaction;
        Assert.True(t.Hook.HeadPitchDeg <= t.Cross.HeadPitchDeg && t.Hook.HeadYawDeg <= t.Cross.HeadYawDeg);
        Assert.True(t.Hook.TorsoPitchDeg <= t.Cross.TorsoPitchDeg && t.Hook.RockBackH <= t.Cross.RockBackH);
        Assert.True(t.Hook.AttackFrames >= 1 && t.Hook.ReturnFrames >= 1 && t.Hook.HoldFrames >= 0);

        // A hook mostly turns the head: its yaw is as large as the cross's and its pitch is smaller (Design R).
        Assert.Equal(t.Cross.HeadYawDeg, t.Hook.HeadYawDeg);
        Assert.True(t.Hook.HeadPitchDeg < t.Cross.HeadPitchDeg);
    }

    public static IEnumerable<object[]> BadReactionCopies()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        yield return Case("hook", r => r["reaction"]!.AsObject().Remove("hook"));
        foreach (var key in new[] { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH", "attackFrames", "holdFrames", "returnFrames" })
        {
            var k = key;
            yield return Case(k, r => r["reaction"]!["hook"]!.AsObject().Remove(k));
        }

        foreach (var key in new[] { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH" })
        {
            var k = key;
            yield return Case(k, r => r["reaction"]!["hook"]![k] = -1);
            yield return Case(k, r => r["reaction"]!["hook"]![k] = r["reaction"]!["cross"]![k]!.GetValue<double>() + 0.5);
        }

        yield return Case("attackFrames", r => r["reaction"]!["hook"]!["attackFrames"] = 0);
        yield return Case("returnFrames", r => r["reaction"]!["hook"]!["returnFrames"] = 0);
        yield return Case("holdFrames", r => r["reaction"]!["hook"]!["holdFrames"] = -1);
        yield return Case("attackFrames", r => r["reaction"]!["hook"]!["attackFrames"] = 2.5);
    }

    [Theory]
    [MemberData(nameof(BadReactionCopies))]
    public void A_bad_reaction_hook_copy_throws_and_the_message_names_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse(TestData.HitReactionEdited(edit)));
        Assert.Contains(key, ex.Message);
    }

    [Fact]
    public void The_whole_shipped_file_still_parses_after_the_hook_keys_are_read()
    {
        var m = Parse(TestData.MovesText());
        Assert.True(m.Combos.Entries.Count >= 13);
    }
}
