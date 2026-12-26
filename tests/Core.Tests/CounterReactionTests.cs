using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Boxing.Core.Tests.OvercommitKit;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 AC22.4 (issue #55): the hit reaction of a Counter.</summary>
public class CounterReactionTests
{
    private static readonly ReactionTuning Tuning = TestData.HitReaction().Reaction;

    private static readonly ContactKind[] Kinds =
    {
        ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook, ContactKind.LeadUppercut, ContactKind.RearUppercut,
    };

    private static PunchReaction BlockOf(ContactKind kind) => kind switch
    {
        ContactKind.Jab => Tuning.Jab,
        ContactKind.LeadHook or ContactKind.RearHook => Tuning.Hook,
        ContactKind.LeadUppercut or ContactKind.RearUppercut => Tuning.Uppercut,
        _ => Tuning.Cross,
    };

    private static List<ReactionPose> Run(HitReaction reaction, int ticks) => Enumerable.Range(0, ticks).Select(_ => reaction.Step()).ToList();

    [Theory]
    [InlineData(StruckPart.Head)]
    [InlineData(StruckPart.Torso)]
    public void AC22_4_ACounterFromRestPeaksAtThePeakTimesReactionMultUnderTheStackCap(StruckPart part)
    {
        foreach (var kind in Kinds)
        {
            var block = BlockOf(kind);
            var reaction = new HitReaction(Tuning);
            reaction.Register(kind, part, BodySide.Left, 1, Overcommit.ReactionMult);
            var total = block.AttackFrames + block.HoldFrames + block.ReturnFrames;
            var poses = Run(reaction, total);
            var share = part == StruckPart.Torso ? Tuning.BodyHitHeadShare : 1.0;
            double Expected(double peak, double crossPeak) => Math.Min(peak * Overcommit.ReactionMult, Tuning.StackCapShare * crossPeak);
            Assert.Equal(Expected(block.HeadPitchDeg * share, Tuning.Cross.HeadPitchDeg), poses.Max(p => p.HeadPitchDeg), 9);
            Assert.Equal(Expected(block.HeadYawDeg * share, Tuning.Cross.HeadYawDeg), poses.Max(p => Math.Abs(p.HeadYawDeg)), 9);
            Assert.Equal(Expected(block.TorsoPitchDeg, Tuning.Cross.TorsoPitchDeg), poses.Max(p => p.TorsoPitchDeg), 9);
            Assert.Equal(Expected(block.RockBackH, Tuning.Cross.RockBackH), poses.Max(p => p.RockBackH), 9);

            // Frame counts are unchanged: active for the block's own length, then exactly at rest.
            Assert.False(reaction.IsActive);
            Assert.Equal(0, poses[^1].HeadPitchDeg);
            Assert.True(poses[^2].TorsoPitchDeg > 0);
        }
    }

    [Fact]
    public void AC22_4_NoRunOfStackedCountersPassesTheCap()
    {
        var reaction = new HitReaction(Tuning);
        for (var i = 0; i < 300; i++)
        {
            if (i % 5 == 0)
            {
                reaction.Register(Kinds[i / 5 % Kinds.Length], StruckPart.Head, i % 2 == 0 ? BodySide.Left : BodySide.Right, 1, Overcommit.ReactionMult);
            }

            var pose = reaction.Step();
            Assert.True(pose.HeadPitchDeg <= (Tuning.StackCapShare * Tuning.Cross.HeadPitchDeg) + 1e-9);
            Assert.True(Math.Abs(pose.HeadYawDeg) <= (Tuning.StackCapShare * Tuning.Cross.HeadYawDeg) + 1e-9);
            Assert.True(pose.TorsoPitchDeg <= (Tuning.StackCapShare * Tuning.Cross.TorsoPitchDeg) + 1e-9);
            Assert.True(pose.RockBackH <= (Tuning.StackCapShare * Tuning.Cross.RockBackH) + 1e-9);
        }
    }

    [Fact]
    public void TheBoutGivesTheMultiplierOnlyForACounter()
    {
        var on = Bout(NearGap, Overcommit);
        var counter = new Strike(ContactKind.Jab, PunchTarget.Head, HitOutcome.Landed, true);
        var ordinary = counter with { Counter = false };
        Assert.Equal(Overcommit.ReactionMult, on.ReactionMult(counter));
        Assert.Equal(1.0, on.ReactionMult(ordinary));
        Assert.Equal(1.0, Bout(NearGap, null).ReactionMult(counter));
    }
}
