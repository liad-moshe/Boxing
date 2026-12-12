using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 3, AC31: the uppercut moves, the uppercut visual keys, reaction.uppercut and aim.uppercutHeadHeightShare (shipped values and validation). The cancel matrix of C1 for all six punches is HookDataTests.</summary>
public class UppercutDataTests
{
    private static readonly FighterState[] Uppercuts = { FighterState.LeadUppercut, FighterState.RearUppercut };

    [Fact]
    public void The_uppercuts_exist_with_whole_frames_a_positive_reach_in_range_and_totals_between_the_cross_and_twice_the_jab()
    {
        var m = TestData.Moves();
        var cross = m.Get(FighterState.Cross).TotalFrames;
        var jab = m.Get(FighterState.Jab).TotalFrames;
        foreach (var uppercut in Uppercuts)
        {
            var def = m.Get(uppercut);
            Assert.True(def.StartupFrames >= 1 && def.ActiveFrames >= 1 && def.RecoveryFrames >= 1);
            Assert.True(def.TotalFrames >= cross, $"{uppercut} total {def.TotalFrames} is below the cross total {cross}");
            Assert.True(def.TotalFrames <= 2 * jab, $"{uppercut} total {def.TotalFrames} is above twice the jab total {2 * jab}");
        }

        // The tuning ranges named in the data comments.
        Assert.InRange(m.Get(FighterState.LeadUppercut).ReachM, 0.82, 0.95);
        Assert.InRange(m.Get(FighterState.RearUppercut).ReachM, 0.85, 1.00);
        Assert.InRange(m.Get(FighterState.LeadUppercut).StartupFrames, 6, 8);
        Assert.InRange(m.Get(FighterState.RearUppercut).StartupFrames, 7, 9);
    }

    [Fact]
    public void The_reach_order_of_each_hand_is_straight_then_hook_then_uppercut()
    {
        var m = TestData.Moves();
        double Reach(FighterState s) => m.Get(s).ReachM;
        Assert.True(Reach(FighterState.Jab) > Reach(FighterState.LeadHook) && Reach(FighterState.LeadHook) > Reach(FighterState.LeadUppercut));
        Assert.True(Reach(FighterState.Cross) > Reach(FighterState.RearHook) && Reach(FighterState.RearHook) > Reach(FighterState.RearUppercut));
    }

    [Fact]
    public void The_uppercut_visual_keys_are_inside_their_ranges_and_do_not_widen_the_full_scale_turn()
    {
        var v = TestData.Moves().Visual;
        Assert.InRange(v.LeadUppercutTorsoTurnDeg, 5, 35);
        Assert.InRange(v.RearUppercutTorsoTurnDeg, 5, 35);
        Assert.InRange(v.UppercutDipH, 0.03, 0.08);
        Assert.InRange(v.UppercutDipShare, 0.3, 0.5);
        Assert.InRange(v.BentArmMinElbowDeg, 25, 50);

        // The uppercut turns are smaller than the hook turns, so the largest turn one way plus the other way is still the hooks' 50 degrees.
        Assert.True(v.RearUppercutTorsoTurnDeg <= v.RearHookTorsoTurnDeg && v.LeadUppercutTorsoTurnDeg <= v.LeadHookTorsoTurnDeg);
        Assert.Equal(50.0, v.UpperYawRangeDeg, 1e-12);
        Assert.Equal(50.0, v.PunchTurnRangeDeg, 1e-12);
    }

    public static IEnumerable<object[]> BadCopies()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        foreach (var (key, low, high) in new[]
        {
            ("leadUppercutTorsoTurnDeg", 4.0, 36.0), ("rearUppercutTorsoTurnDeg", 4.0, 36.0), ("uppercutDipH", 0.02, 0.09), ("uppercutDipShare", 0.2, 0.6),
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

        foreach (var uppercut in new[] { "leadUppercut", "rearUppercut" })
        {
            var name = uppercut;
            yield return Case(name, r => r["moves"]!.AsObject().Remove(name));
            yield return Case("reachM", r => r["moves"]![name]!["reachM"] = 0);
            yield return Case("startupFrames", r => r["moves"]![name]!["startupFrames"] = 0);
            yield return Case("recoveryFrames", r => r["moves"]![name]!["recoveryFrames"] = 2.5);
        }
    }

    [Theory]
    [MemberData(nameof(BadCopies))]
    public void A_bad_uppercut_copy_throws_and_the_message_names_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<MoveDataException>(() => TestData.MovesEdited(edit));
        Assert.Contains(key, ex.Message);
    }

    [Fact]
    public void Reaction_uppercut_parses_with_amounts_at_most_the_crosses_and_mostly_tips_the_head_back()
    {
        var t = TestData.HitReaction().Reaction;
        Assert.True(t.Uppercut.HeadPitchDeg <= t.Cross.HeadPitchDeg && t.Uppercut.HeadYawDeg <= t.Cross.HeadYawDeg);
        Assert.True(t.Uppercut.TorsoPitchDeg <= t.Cross.TorsoPitchDeg && t.Uppercut.RockBackH <= t.Cross.RockBackH);
        Assert.True(t.Uppercut.AttackFrames >= 1 && t.Uppercut.ReturnFrames >= 1 && t.Uppercut.HoldFrames >= 0);

        // An uppercut mostly tips the head back: its pitch is as large as the cross's, its yaw small (Design R).
        Assert.Equal(t.Cross.HeadPitchDeg, t.Uppercut.HeadPitchDeg);
        Assert.True(t.Uppercut.HeadYawDeg < t.Cross.HeadYawDeg / 2);
    }

    public static IEnumerable<object[]> BadReactionCopies()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        yield return Case("uppercut", r => r["reaction"]!.AsObject().Remove("uppercut"));
        foreach (var key in new[] { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH", "attackFrames", "holdFrames", "returnFrames" })
        {
            var k = key;
            yield return Case(k, r => r["reaction"]!["uppercut"]!.AsObject().Remove(k));
        }

        foreach (var key in new[] { "headPitchDeg", "headYawDeg", "torsoPitchDeg", "rockBackH" })
        {
            var k = key;
            yield return Case(k, r => r["reaction"]!["uppercut"]![k] = -1);
            yield return Case(k, r => r["reaction"]!["uppercut"]![k] = r["reaction"]!["cross"]![k]!.GetValue<double>() + 0.5);
        }

        yield return Case("attackFrames", r => r["reaction"]!["uppercut"]!["attackFrames"] = 0);
        yield return Case("returnFrames", r => r["reaction"]!["uppercut"]!["returnFrames"] = 0);
        yield return Case("holdFrames", r => r["reaction"]!["uppercut"]!["holdFrames"] = -1);
        yield return Case("attackFrames", r => r["reaction"]!["uppercut"]!["attackFrames"] = 2.5);
    }

    [Theory]
    [MemberData(nameof(BadReactionCopies))]
    public void A_bad_reaction_uppercut_copy_throws_and_the_message_names_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse(TestData.HitReactionEdited(edit)));
        Assert.Contains(key, ex.Message);
        Assert.Contains("uppercut", ex.Message);
    }

    [Fact]
    public void The_uppercut_head_aim_share_is_strictly_between_zero_and_one_in_its_range_and_lower_than_the_straights()
    {
        var aim = TestData.HitReaction().Aim;
        Assert.True(aim.UppercutHeadHeightShare > 0 && aim.UppercutHeadHeightShare < 1);
        Assert.InRange(aim.UppercutHeadHeightShare, 0.05, 0.3);
        Assert.True(aim.UppercutHeadHeightShare < aim.HeadHeightShare);

        // Only a Head uppercut aims lower; the body share is the same for every punch.
        Assert.Equal(aim.HeadHeightShare, aim.Share(PunchTarget.Head));
        Assert.Equal(aim.UppercutHeadHeightShare, aim.Share(PunchTarget.Head, uppercut: true));
        Assert.Equal(aim.BodyHeightShare, aim.Share(PunchTarget.Body, uppercut: true));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("zero")]
    [InlineData("one")]
    [InlineData("text")]
    public void A_bad_uppercut_aim_share_throws_and_names_the_key(string kind)
    {
        var ex = Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse(TestData.HitReactionEdited(r =>
        {
            var aim = r["aim"]!;
            switch (kind)
            {
                case "missing": aim.AsObject().Remove("uppercutHeadHeightShare"); break;
                case "zero": aim["uppercutHeadHeightShare"] = 0; break;
                case "one": aim["uppercutHeadHeightShare"] = 1; break;
                default: aim["uppercutHeadHeightShare"] = "x"; break;
            }
        })));
        Assert.Contains("uppercutHeadHeightShare", ex.Message);
    }
}
