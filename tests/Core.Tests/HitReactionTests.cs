using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC8, AC9, AC10 and AC17 of docs/specs/punch-contact.md (shipped hit-reaction.json), plus the glove squash envelope.</summary>
public class HitReactionTests
{
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();

    private static double Smooth(double u) => u * u * (3 - (2 * u));

    private static PunchReaction Peaks(ContactKind kind) => kind == ContactKind.Jab ? Tuning.Reaction.Jab : Tuning.Reaction.Cross;

    private static List<ReactionPose> Run(HitReaction r, int steps)
    {
        var list = new List<ReactionPose>();
        for (var i = 0; i < steps; i++)
        {
            list.Add(r.Step());
        }

        return list;
    }

    [Theory]
    [InlineData(ContactKind.Jab)]
    [InlineData(ContactKind.Cross)]
    public void Head_hit_follows_the_smoothstep_envelope_for_every_channel(ContactKind kind)
    {
        var p = Peaks(kind);
        var r = new HitReaction(Tuning.Reaction);
        r.Register(kind, StruckPart.Head, BodySide.Left, 1);
        var total = p.AttackFrames + p.HoldFrames + p.ReturnFrames;
        var poses = Run(r, total + 5);
        var channels = new (Func<ReactionPose, double> Get, double Peak)[]
        {
            (x => x.HeadPitchDeg, p.HeadPitchDeg), (x => Math.Abs(x.HeadYawDeg), p.HeadYawDeg),
            (x => x.TorsoPitchDeg, p.TorsoPitchDeg), (x => x.RockBackH, p.RockBackH),
        };
        foreach (var (get, peak) in channels)
        {
            double previous = 0;
            for (var t = 1; t <= total + 5; t++)
            {
                var v = get(poses[t - 1]);
                double expected;
                if (t <= p.AttackFrames)
                {
                    expected = peak * Smooth((double)t / p.AttackFrames);
                }
                else if (t <= p.AttackFrames + p.HoldFrames)
                {
                    expected = peak;
                }
                else if (t <= total)
                {
                    expected = peak * (1 - Smooth((double)(t - p.AttackFrames - p.HoldFrames) / p.ReturnFrames));
                }
                else
                {
                    expected = 0;
                }

                Assert.True(Math.Abs(v - expected) <= 1e-9, $"{kind} t={t}: {v} vs {expected}");
                Assert.True(v >= 0);
                Assert.True(Math.Abs(v - previous) <= (1.5 * peak / Math.Min(p.AttackFrames, p.ReturnFrames)) + 1e-9);
                previous = v;
            }

            Assert.Equal(0, get(poses[total + 4]));
        }

        Assert.False(r.IsActive);
    }

    [Fact]
    public void Every_cross_peak_is_greater_than_the_jab_peak()
    {
        var j = Tuning.Reaction.Jab;
        var c = Tuning.Reaction.Cross;
        Assert.True(c.HeadPitchDeg > j.HeadPitchDeg && c.HeadYawDeg > j.HeadYawDeg && c.TorsoPitchDeg > j.TorsoPitchDeg && c.RockBackH > j.RockBackH);
    }

    [Theory]
    [InlineData(StruckPart.Torso, ContactKind.Jab)]
    [InlineData(StruckPart.Torso, ContactKind.Cross)]
    [InlineData(StruckPart.Neck, ContactKind.Jab)]
    [InlineData(StruckPart.Neck, ContactKind.Cross)]
    public void Head_channels_scale_by_the_head_share_and_body_channels_do_not(StruckPart part, ContactKind kind)
    {
        var share = part == StruckPart.Torso ? Tuning.Reaction.BodyHitHeadShare : 1.0;
        var headHit = new HitReaction(Tuning.Reaction);
        headHit.Register(kind, StruckPart.Head, BodySide.Left, 1);
        var other = new HitReaction(Tuning.Reaction);
        other.Register(kind, part, BodySide.Left, 1);
        for (var i = 0; i < 40; i++)
        {
            var a = headHit.Step();
            var b = other.Step();
            Assert.Equal(a.HeadPitchDeg * share, b.HeadPitchDeg, 1e-12);
            Assert.Equal(a.HeadYawDeg * share, b.HeadYawDeg, 1e-12);
            Assert.Equal(a.TorsoPitchDeg, b.TorsoPitchDeg, 1e-12);
            Assert.Equal(a.RockBackH, b.RockBackH, 1e-12);
        }
    }

    [Fact]
    public void A_zero_head_share_keeps_the_head_still_on_a_torso_hit()
    {
        var text = TestData.HitReactionEdited(n => n["reaction"]!["bodyHitHeadShare"] = 0);
        var t = HitReactionTuning.Parse(text);
        var r = new HitReaction(t.Reaction);
        r.Register(ContactKind.Cross, StruckPart.Torso, BodySide.Right, 1);
        var peakTorso = 0.0;
        foreach (var p in Run(r, 40))
        {
            Assert.Equal(0, p.HeadPitchDeg);
            Assert.Equal(0, p.HeadYawDeg);
            peakTorso = Math.Max(peakTorso, p.TorsoPitchDeg);
        }

        Assert.Equal(t.Reaction.Cross.TorsoPitchDeg, peakTorso, 1e-12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Reaction_signs_follow_the_attacker_and_the_striking_glove_lane(int attackerFacing)
    {
        // Left glove lane is -Z * facing; the nose goes to the other side of the lane. Orthodox jab = left glove, cross = right; southpaw the reverse.
        foreach (var (side, expectedNoseZ) in new[] { (BodySide.Left, attackerFacing), (BodySide.Right, -attackerFacing) })
        {
            var r = new HitReaction(Tuning.Reaction);
            r.Register(ContactKind.Jab, StruckPart.Head, side, attackerFacing);
            var peak = Run(r, 8).MaxBy(p => p.HeadPitchDeg);
            Assert.True(peak.HeadPitchDeg > 0);
            Assert.True(peak.TorsoPitchDeg > 0 && peak.RockBackH > 0);
            Assert.Equal(attackerFacing, peak.AwayX);
            Assert.Equal(expectedNoseZ, Math.Sign(peak.HeadYawDeg));
        }
    }

    [Fact]
    public void Southpaw_jab_and_orthodox_jab_turn_the_face_opposite_ways_and_the_cross_is_the_other_glove()
    {
        double YawOf(ContactKind kind, Stance stance)
        {
            var r = new HitReaction(Tuning.Reaction);
            r.Register(kind, StruckPart.Head, StanceRules.PunchSide(kind == ContactKind.Jab ? FighterState.Jab : FighterState.Cross, stance), 1);
            return Run(r, 8).Select(p => p.HeadYawDeg).MaxBy(Math.Abs);
        }

        var orthodoxJab = YawOf(ContactKind.Jab, Stance.Orthodox);
        var southpawJab = YawOf(ContactKind.Jab, Stance.Southpaw);
        Assert.True(orthodoxJab > 0, "orthodox jab (left glove, lane -Z): the nose goes to +Z");
        Assert.True(southpawJab < 0);
        Assert.True(YawOf(ContactKind.Cross, Stance.Orthodox) < 0);
        Assert.True(YawOf(ContactKind.Cross, Stance.Southpaw) > 0);
    }

    [Fact]
    public void A_jab_then_a_cross_stack_with_no_jump_and_the_peak_is_capped()
    {
        var jab = Tuning.Reaction.Jab;
        var cross = Tuning.Reaction.Cross;
        for (var a = 1; a <= jab.AttackFrames + jab.HoldFrames; a++)
        {
            var r = new HitReaction(Tuning.Reaction);
            r.Register(ContactKind.Jab, StruckPart.Head, BodySide.Left, 1);
            var before = Run(r, a).Last();
            r.Register(ContactKind.Cross, StruckPart.Head, BodySide.Left, 1);
            var after = r.Step();
            Assert.True(after.HeadPitchDeg >= before.HeadPitchDeg - 1e-12);
            Assert.True(after.TorsoPitchDeg >= before.TorsoPitchDeg - 1e-12);

            var expectedPitchPeak = Math.Min(before.HeadPitchDeg + cross.HeadPitchDeg, Tuning.Reaction.StackCapShare * cross.HeadPitchDeg);
            var expectedRockPeak = Math.Min(before.RockBackH + cross.RockBackH, Tuning.Reaction.StackCapShare * cross.RockBackH);
            var rest = Run(r, cross.AttackFrames + cross.HoldFrames);
            Assert.Equal(expectedPitchPeak, rest.Max(p => p.HeadPitchDeg), 1e-9);
            Assert.Equal(expectedRockPeak, rest.Max(p => p.RockBackH), 1e-9);
        }
    }

    [Theory]
    [InlineData(StruckPart.Head, StruckPart.Head)]
    [InlineData(StruckPart.Torso, StruckPart.Torso)]
    [InlineData(StruckPart.Head, StruckPart.Torso)]
    public void Ten_contacts_one_tick_apart_never_jump_or_pass_the_cap_and_end_at_exactly_zero(StruckPart first, StruckPart second)
    {
        var cap = Tuning.Reaction.StackCapShare;
        var c = Tuning.Reaction.Cross;
        var r = new HitReaction(Tuning.Reaction);
        var previous = default(ReactionPose);
        for (var i = 0; i < 10; i++)
        {
            r.Register(i % 2 == 0 ? ContactKind.Jab : ContactKind.Cross, i % 3 == 0 ? first : second, i % 2 == 0 ? BodySide.Left : BodySide.Right, 1);
            var now = r.Step();
            Assert.True(now.HeadPitchDeg >= previous.HeadPitchDeg - 1e-12);
            Assert.True(now.TorsoPitchDeg >= previous.TorsoPitchDeg - 1e-12);
            Assert.True(now.RockBackH >= previous.RockBackH - 1e-12);
            Assert.True(Math.Abs(now.HeadYawDeg) <= (cap * c.HeadYawDeg) + 1e-9);
            Assert.True(now.HeadPitchDeg <= (cap * c.HeadPitchDeg) + 1e-9);
            Assert.True(now.TorsoPitchDeg <= (cap * c.TorsoPitchDeg) + 1e-9);
            Assert.True(now.RockBackH <= (cap * c.RockBackH) + 1e-9);
            previous = now;
        }

        var total = c.AttackFrames + c.HoldFrames + c.ReturnFrames;
        for (var i = 0; i < total; i++)
        {
            var now = r.Step();
            Assert.True(now.HeadPitchDeg <= (cap * c.HeadPitchDeg) + 1e-9);
        }

        var end = r.Step();
        Assert.Equal(new ReactionPose(0, 0, 0, 0, end.AwayX), end);
        Assert.False(r.IsActive);
    }

    [Fact]
    public void Idle_state_reports_nothing()
    {
        var r = new HitReaction(Tuning.Reaction);
        Assert.False(r.IsActive);
        Assert.Equal(new ReactionPose(0, 0, 0, 0, 0), r.Step());
    }

    private static double[] Channels(ReactionPose p) => new[] { p.HeadPitchDeg, Math.Abs(p.HeadYawDeg), p.TorsoPitchDeg, p.RockBackH };

    private static double[] PeakChannels(PunchReaction p) => new[] { p.HeadPitchDeg, p.HeadYawDeg, p.TorsoPitchDeg, p.RockBackH };

    /// <summary>AC18 (playtest fix, PR #23): at normal combo pace the next punch lands while the first reaction is still clearly visible.</summary>
    [Theory]
    [InlineData(ContactKind.Jab, BodySide.Left)]
    [InlineData(ContactKind.Jab, BodySide.Right)]
    [InlineData(ContactKind.Cross, BodySide.Left)]
    [InlineData(ContactKind.Cross, BodySide.Right)]
    public void The_first_reaction_is_still_at_least_20_percent_when_the_next_punch_of_a_combo_lands(ContactKind first, BodySide side)
    {
        var moves = TestData.Moves();
        var jab = moves.Get(FighterState.Jab);
        var cross = moves.Get(FighterState.Cross);
        var gaps = new List<int>();
        if (first == ContactKind.Jab)
        {
            for (var d = 0; d <= 9; d++)
            {
                gaps.Add(jab.ActiveFrames + cross.StartupFrames + d);
            }
        }
        else
        {
            for (var d = 0; d <= 18; d++)
            {
                gaps.Add(cross.TotalFrames + jab.StartupFrames - cross.StartupFrames + d);
            }
        }

        Assert.Equal(first == ContactKind.Jab ? (11, 20) : (24, 42), (gaps[0], gaps[^1]));
        var peaks = PeakChannels(Peaks(first));
        foreach (var g in gaps)
        {
            var r = new HitReaction(Tuning.Reaction);
            r.Register(first, StruckPart.Head, side, 1);
            ReactionPose before = default;
            for (var t = 0; t < g; t++)
            {
                before = r.Step();
            }

            var now = Channels(before);
            for (var i = 0; i < 4; i++)
            {
                Assert.True(now[i] >= 0.2 * peaks[i], $"{first} then a contact {g} ticks later: channel {i} is {now[i]} of peak {peaks[i]}");
            }
        }
    }

    [Theory]
    [InlineData(ContactKind.Jab, 36)]
    [InlineData(ContactKind.Cross, 60)]
    public void A_lone_hit_ends_within_the_settle_ceiling(ContactKind kind, int ceiling)
    {
        var r = new HitReaction(Tuning.Reaction);
        r.Register(kind, StruckPart.Head, BodySide.Left, 1);
        var poses = Run(r, ceiling);
        Assert.Equal(new ReactionPose(0, 0, 0, 0, 1), poses[^1]);
        Assert.False(r.IsActive);
    }

    [Fact]
    public void Glove_squash_ramps_in_holds_and_returns_to_exactly_the_built_scale()
    {
        var c = Tuning.Contact;
        Assert.Equal(1.0, GloveSquash.Scale(c, -1));
        var scales = Enumerable.Range(0, 12).Select(k => GloveSquash.Scale(c, k)).ToArray();
        Assert.Equal(1.0, scales[^1]);
        Assert.Equal(1.0, scales[c.SquashAttackFrames + c.SquashHoldFrames + c.SquashReturnFrames]);
        Assert.Equal(c.SquashShare, scales[c.SquashAttackFrames - 1], 1e-12);
        Assert.Equal(c.SquashShare, scales[c.SquashAttackFrames], 1e-12);
        Assert.All(scales, s => Assert.InRange(s, c.SquashShare - 1e-12, 1.0));
        Assert.True(scales[0] < 1.0, "the squash starts on the contact tick");
    }
}
