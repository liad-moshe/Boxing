using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC1 to AC4 of docs/specs/head-body-punches.md: the aim data, and the target the player latches when a punch starts.</summary>
public class HeadBodyTargetTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();

    // AC1
    [Fact]
    public void Shipped_file_yields_the_aim_keys_with_the_shipped_numbers_and_the_old_keys_unchanged()
    {
        var t = TestData.HitReaction();
        Assert.Equal(new AimTuning(0.45, 0.45, 0.02, 0.15, 0.05, 0.12), t.Aim);
        Assert.Equal(0.01, t.Contact.TouchToleranceM);
        Assert.Equal(new PunchReaction(12, 4.5, 4, 0.012, 4, 2, 26), t.Reaction.Jab);
        Assert.Equal(new PunchReaction(20, 8, 8, 0.025, 6, 6, 44), t.Reaction.Cross);
        Assert.Equal(0.25, t.Reaction.BodyHitHeadShare);
    }

    public static IEnumerable<object[]> BadAim()
    {
        static object[] Case(string key, Action<JsonNode> edit) => new object[] { key, edit };
        foreach (var key in new[] { "headHeightShare", "bodyHeightShare", "heightToleranceM", "minHeadBodyGapM", "maxShortfallM", "missMaxOffsetH" })
        {
            yield return Case("aim." + key, n => n["aim"]!.AsObject().Remove(key));
            yield return Case("aim." + key, n => n["aim"]![key] = "x");
            yield return Case("aim." + key, n => n["aim"]![key] = 0);
            yield return Case("aim." + key, n => n["aim"]![key] = -0.1);
        }

        foreach (var key in new[] { "headHeightShare", "bodyHeightShare" })
        {
            yield return Case("aim." + key, n => n["aim"]![key] = 1);
            yield return Case("aim." + key, n => n["aim"]![key] = 1.5);
        }

        yield return Case("aim", n => n.AsObject().Remove("aim"));
    }

    [Theory]
    [MemberData(nameof(BadAim))]
    public void A_bad_aim_copy_throws_and_names_the_key(string key, Action<JsonNode> edit)
    {
        var ex = Assert.Throws<HitReactionDataException>(() => HitReactionTuning.Parse(TestData.HitReactionEdited(edit)));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
    }

    private static PlayerFighter Idle() => new(Moves, Roster.PlayerX, Roster.OpponentX);

    private static FighterInput Press(FighterState move, bool body) =>
        move == FighterState.Jab ? new FighterInput(JabPressed: true, BodyHeld: body) : new FighterInput(CrossPressed: true, BodyHeld: body);

    // AC2
    [Theory]
    [InlineData(FighterState.Jab, false)]
    [InlineData(FighterState.Jab, true)]
    [InlineData(FighterState.Cross, false)]
    [InlineData(FighterState.Cross, true)]
    public void The_target_is_latched_on_the_press_tick_and_kept_for_the_whole_punch(FighterState move, bool body)
    {
        var expected = body ? PunchTarget.Body : PunchTarget.Head;
        foreach (var flipAt in new[] { 1, 2, 5, 9, 20 })
        {
            var f = Idle();
            Assert.Null(f.Target);
            var total = Moves.Get(move).TotalFrames;
            for (var i = 0; i < total; i++)
            {
                f.Tick(i == 0 ? Press(move, body) : new FighterInput(BodyHeld: i >= flipAt ? !body : body));
                Assert.Equal(move, f.State);
                Assert.Equal(expected, f.Target);
            }

            f.Tick(default);
            Assert.Equal(FighterState.Idle, f.State);
            Assert.Null(f.Target);
        }
    }

    [Fact]
    public void The_target_is_null_whenever_the_state_is_not_a_punch()
    {
        var f = Idle();
        f.Tick(new FighterInput(BodyHeld: true));
        Assert.Null(f.Target);
        f.Tick(new FighterInput(GuardHeld: true, BodyHeld: true));
        Assert.Null(f.Target);
        while (f.State != FighterState.Guarding)
        {
            f.Tick(new FighterInput(GuardHeld: true, BodyHeld: true));
            Assert.Null(f.Target);
        }

        // Punches are ignored while guarding; L does nothing then.
        f.Tick(new FighterInput(GuardHeld: true, JabPressed: true, BodyHeld: true));
        Assert.Equal(FighterState.Guarding, f.State);
        Assert.Null(f.Target);

        f.Tick(default);
        foreach (var slip in new[] { new FighterInput(SlipLeftPressed: true, BodyHeld: true), new FighterInput(SlipRightPressed: true, BodyHeld: true) })
        {
            var s = Idle();
            s.Tick(slip);
            Assert.True(s.State is FighterState.SlipLeft or FighterState.SlipRight);
            while (s.State is FighterState.SlipLeft or FighterState.SlipRight)
            {
                Assert.Null(s.Target);
                s.Tick(new FighterInput(BodyHeld: true));
            }
        }
    }

    // AC3
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_cross_cancelled_from_a_jab_latches_the_target_of_the_cancel_tick(bool jabBody, bool crossBody)
    {
        var f = Idle();
        f.Tick(Press(FighterState.Jab, jabBody));
        Assert.Equal(jabBody ? PunchTarget.Body : PunchTarget.Head, f.Target);
        while (f.Phase != MovePhase.Recovery)
        {
            f.Tick(new FighterInput(BodyHeld: jabBody));
        }

        f.Tick(Press(FighterState.Cross, crossBody));
        Assert.Equal(FighterState.Cross, f.State);
        Assert.Equal(crossBody ? PunchTarget.Body : PunchTarget.Head, f.Target);
    }

    [Theory]
    [InlineData(FighterState.Jab, true)]
    [InlineData(FighterState.Jab, false)]
    [InlineData(FighterState.Cross, true)]
    [InlineData(FighterState.Cross, false)]
    public void A_punch_cancelled_out_of_a_slip_latches_the_target_of_the_cancel_tick(FighterState punch, bool body)
    {
        foreach (var slip in new[] { new FighterInput(SlipLeftPressed: true), new FighterInput(SlipRightPressed: true) })
        {
            var f = Idle();
            f.Tick(slip with { BodyHeld = !body });
            while (f.Phase != MovePhase.Recovery)
            {
                f.Tick(new FighterInput(BodyHeld: !body));
            }

            f.Tick(Press(punch, body));
            Assert.Equal(punch, f.State);
            Assert.Equal(body ? PunchTarget.Body : PunchTarget.Head, f.Target);
        }
    }

    // AC4
    [Fact]
    public void The_target_changes_no_rule_for_any_scripted_sequence()
    {
        var rng = new Random(24);
        for (var run = 0; run < 60; run++)
        {
            var withBody = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
            var without = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
            for (var tick = 0; tick < 900; tick++)
            {
                var input = new FighterInput(
                    MoveAxis: rng.Next(10) < 4 ? rng.Next(3) - 1 : 0,
                    GuardHeld: rng.Next(100) < 6,
                    JabPressed: rng.Next(100) < 9,
                    CrossPressed: rng.Next(100) < 7,
                    SlipLeftPressed: rng.Next(100) < 3,
                    SlipRightPressed: rng.Next(100) < 3,
                    BodyHeld: rng.Next(100) < 50);
                withBody.Tick(input);
                without.Tick(input with { BodyHeld = false });
                Assert.Equal(without.X, withBody.X);
                Assert.Equal(without.State, withBody.State);
                Assert.Equal(without.Phase, withBody.Phase);
                Assert.Equal(without.PhaseFrame, withBody.PhaseFrame);
                Assert.Equal(without.Contact, withBody.Contact);
                Assert.Equal(without.PunchWillLand, withBody.PunchWillLand);
                Assert.Equal(without.IsBlocking, withBody.IsBlocking);
                Assert.Equal(without.IsEvading, withBody.IsEvading);
            }
        }
    }

    [Fact]
    public void An_input_built_without_BodyHeld_means_head()
    {
        Assert.False(new FighterInput().BodyHeld);
        var f = Idle();
        f.Tick(new FighterInput(JabPressed: true));
        Assert.Equal(PunchTarget.Head, f.Target);
    }
}
