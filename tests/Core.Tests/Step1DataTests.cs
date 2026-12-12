using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 1: AC1 (the new keys and their validation) and AC2 (the pace numbers).</summary>
public class Step1DataTests
{
    private readonly ITestOutputHelper _output;

    public Step1DataTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static MoveSet Parse(string text)
    {
        var roster = TestData.Roster();
        return MoveSet.Parse(text, roster.PlayerX, roster.OpponentX);
    }

    [Fact]
    public void Shipped_file_yields_every_new_key_with_the_shipped_values()
    {
        var m = TestData.Moves();

        Assert.Equal(8, m.InputBufferFrames);
        Assert.Equal(4, m.MaxChainLength);
        Assert.Equal(1, m.FlowSkipFrames);
        Assert.Equal(60, m.ComboLabelFrames);
        Assert.True(m.PunchFromGuard);
        Assert.Equal(7, m.Get(FighterState.SlipLeft).PunchCancelFromActiveFrame);
        Assert.Equal(7, m.Get(FighterState.SlipRight).PunchCancelFromActiveFrame);
        Assert.Equal(0, m.Get(FighterState.Jab).PunchCancelFromActiveFrame);
    }

    [Fact]
    public void Shipped_combo_list_holds_all_entries_and_every_one_of_them_can_be_thrown()
    {
        var entries = TestData.Moves().Combos.Entries;

        Assert.Equal(15, entries.Count);
        Assert.Equal(
            new[] { "One-Two", "Double Jab", "Double Jab, Cross", "Body Jab, Cross to the Head", "One-Two-Jab", "Jab to the Head, Jab to the Body", "Jab to the Body, Jab to the Head", "Jab, Cross to the Body, Jab" },
            entries.Take(8).Select(e => e.Name));

        // Every entry names punches this build can throw (steps 2 and 3 are live), so each can match.
        Assert.All(entries, e => Assert.All(e.Steps, s => Assert.NotNull(s.State)));
    }

    [Fact]
    public void Shipped_cancel_lists_hold_the_built_punches_of_the_matrix()
    {
        // The step 3 matrix: the lists are checked in full by HookDataTests / UppercutDataTests (AC20, AC31); here only that the step-1 moves are still in them.
        var m = TestData.Moves();

        Assert.Equal(new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.RearUppercut, FighterState.SlipLeft, FighterState.SlipRight }, m.Get(FighterState.Jab).CancelInto);
        Assert.Equal(new[] { FighterState.Jab, FighterState.LeadHook, FighterState.LeadUppercut, FighterState.SlipLeft, FighterState.SlipRight }, m.Get(FighterState.Cross).CancelInto);
        Assert.Equal(new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut }, m.Get(FighterState.SlipLeft).CancelInto);
        Assert.Equal(new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut }, m.Get(FighterState.SlipRight).CancelInto);
    }

    public static IEnumerable<object[]> BadCopies()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };

        yield return Case("input", r => r.AsObject().Remove("input"));
        yield return Case("bufferFrames", r => r["input"]!.AsObject().Remove("bufferFrames"));
        yield return Case("bufferFrames", r => r["input"]!["bufferFrames"] = 0);
        yield return Case("bufferFrames", r => r["input"]!["bufferFrames"] = 2.5);
        yield return Case("combo", r => r.AsObject().Remove("combo"));
        yield return Case("maxChainLength", r => r["combo"]!.AsObject().Remove("maxChainLength"));
        yield return Case("maxChainLength", r => r["combo"]!["maxChainLength"] = 1);
        yield return Case("flowSkipFrames", r => r["combo"]!.AsObject().Remove("flowSkipFrames"));
        yield return Case("flowSkipFrames", r => r["combo"]!["flowSkipFrames"] = -1);
        yield return Case("flowSkipFrames", r => r["combo"]!["flowSkipFrames"] = 5); // the jab startup
        yield return Case("labelFrames", r => r["combo"]!.AsObject().Remove("labelFrames"));
        yield return Case("labelFrames", r => r["combo"]!["labelFrames"] = 0);
        yield return Case("punchFromGuard", r => r["guard"]!.AsObject().Remove("punchFromGuard"));
        yield return Case("punchFromGuard", r => r["guard"]!["punchFromGuard"] = "yes");
        yield return Case("punchFromGuard", r => r["guard"]!["punchFromGuard"] = 1);
        yield return Case("punchCancelFromActiveFrame", r => r["moves"]!["slipLeft"]!.AsObject().Remove("punchCancelFromActiveFrame"));
        yield return Case("punchCancelFromActiveFrame", r => r["moves"]!["slipLeft"]!["punchCancelFromActiveFrame"] = 0);
        yield return Case("punchCancelFromActiveFrame", r => r["moves"]!["slipRight"]!["punchCancelFromActiveFrame"] = 13); // active is 12
        yield return Case("combos", r => r.AsObject().Remove("combos"));
        yield return Case("list", r => r["combos"]!.AsObject().Remove("list"));
    }

    [Theory]
    [MemberData(nameof(BadCopies))]
    public void A_bad_copy_throws_naming_the_key(string key, Action<JsonNode> edit)
    {
        var text = TestData.Edited(edit);

        var ex = Assert.Throws<MoveDataException>(() => Parse(text));

        Assert.Contains(key, ex.Message);
    }

    private static JsonObject Entry(string name, params string[] punches) =>
        new() { ["name"] = name, ["punches"] = new JsonArray(punches.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray()) };

    public static IEnumerable<object[]> BadEntries()
    {
        static object[] Case(string expected, JsonObject entry) => new object[] { expected, entry };

        yield return Case("Bad Name", Entry("Bad Name", "jab", "uppercut")); // unknown punch name
        yield return Case("Bad Suffix", Entry("Bad Suffix", "jab:high", "cross")); // unknown suffix
        yield return Case("Too Short", Entry("Too Short", "jab"));
        yield return Case("Too Long", Entry("Too Long", "jab", "cross", "jab", "cross", "jab")); // 5 > maxChainLength
        yield return Case("One-Two", Entry("One-Two", "jab:body", "cross")); // duplicate name of an existing entry
        yield return Case("Same Punches", Entry("Same Punches", "jab", "cross")); // same punch list as One-Two
        yield return Case("Empty Suffix", Entry("Empty Suffix", "jab:", "cross"));
    }

    [Theory]
    [MemberData(nameof(BadEntries))]
    public void An_invalid_combo_entry_throws_naming_the_entry(string expected, JsonObject entry)
    {
        var text = TestData.Edited(r => r["combos"]!["list"]!.AsArray().Add(entry.DeepClone()));

        var ex = Assert.Throws<MoveDataException>(() => Parse(text));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void A_combo_entry_without_punches_or_name_throws()
    {
        var noName = TestData.Edited(r => r["combos"]!["list"]!.AsArray().Add(new JsonObject { ["punches"] = new JsonArray("jab", "cross:head") }));
        var noPunches = TestData.Edited(r => r["combos"]!["list"]!.AsArray().Add(new JsonObject { ["name"] = "No Punches" }));

        Assert.Contains("name", Assert.Throws<MoveDataException>(() => Parse(noName)).Message);
        Assert.Contains("punches", Assert.Throws<MoveDataException>(() => Parse(noPunches)).Message);
    }

    [Fact]
    public void The_same_punch_list_with_different_suffixes_is_not_a_duplicate()
    {
        var text = TestData.Edited(r => r["combos"]!["list"]!.AsArray().Add(Entry("Body One-Two", "jab", "cross:body")));

        var entries = Parse(text).Combos.Entries;

        Assert.Equal(16, entries.Count);
    }

    [Fact]
    public void Pace_numbers_are_the_issue_27_values()
    {
        var m = TestData.Moves();
        var jab = m.Get(FighterState.Jab);
        var cross = m.Get(FighterState.Cross);
        var slip = m.Get(FighterState.SlipLeft);

        Assert.Equal((5, 2, 7), (jab.StartupFrames, jab.ActiveFrames, jab.RecoveryFrames));
        Assert.Equal((7, 3, 10), (cross.StartupFrames, cross.ActiveFrames, cross.RecoveryFrames));
        Assert.Equal((3, 12, 9), (slip.StartupFrames, slip.ActiveFrames, slip.RecoveryFrames));
        Assert.Equal((3, 12, 9), (m.Get(FighterState.SlipRight).StartupFrames, m.Get(FighterState.SlipRight).ActiveFrames, m.Get(FighterState.SlipRight).RecoveryFrames));
        Assert.Equal(2.0, m.WalkSpeedMps);
        Assert.Equal(3, m.GuardRaiseFrames);
        Assert.True(jab.TotalFrames < cross.TotalFrames);
        Assert.True(cross.TotalFrames <= 1.5 * jab.TotalFrames);

        _output.WriteLine($"jab total 18 -> {jab.TotalFrames} ticks, cross 26 -> {cross.TotalFrames}, slip 30 -> {slip.TotalFrames}, walk 1.6 -> {m.WalkSpeedMps} m/s, guard raise 4 -> {m.GuardRaiseFrames}");
    }

    [Fact]
    public void The_upper_body_smoothing_fits_the_shortest_flow_punch_startup()
    {
        var m = TestData.Moves();
        var smallestStartup = Math.Min(m.Get(FighterState.Jab).StartupFrames, m.Get(FighterState.Cross).StartupFrames);

        Assert.True(TestData.Footwork().Smoothing.UpperBodyFrames <= smallestStartup - m.FlowSkipFrames);
    }
}
