using System;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 2: AC25 (hook reaction), AC27 (camera push-in), the Contact text and AC15 for the hook pairs.</summary>
public class HookReactionTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly ReactionTuning R = TestData.HitReaction().Reaction;
    private static readonly ContactKind[] HookKinds = { ContactKind.LeadHook, ContactKind.RearHook };

    private static (double Pitch, double Yaw, double Torso, double Rock) Peaks(HitReaction r, int ticks)
    {
        double pitch = 0, yaw = 0, torso = 0, rock = 0;
        for (var i = 0; i < ticks; i++)
        {
            var p = r.Step();
            pitch = Math.Max(pitch, p.HeadPitchDeg);
            yaw = Math.Max(yaw, Math.Abs(p.HeadYawDeg));
            torso = Math.Max(torso, p.TorsoPitchDeg);
            rock = Math.Max(rock, p.RockBackH);
        }

        return (pitch, yaw, torso, rock);
    }

    [Theory]
    [InlineData(ContactKind.LeadHook, StruckPart.Head, BodySide.Left)]
    [InlineData(ContactKind.LeadHook, StruckPart.Torso, BodySide.Right)]
    [InlineData(ContactKind.RearHook, StruckPart.Head, BodySide.Right)]
    [InlineData(ContactKind.RearHook, StruckPart.Torso, BodySide.Left)]
    public void A_landed_hook_peaks_with_the_hook_amounts_and_its_head_share_and_ends_exactly_at_zero(ContactKind kind, StruckPart part, BodySide glove)
    {
        var h = R.Hook;
        var r = new HitReaction(R);
        r.Register(kind, part, glove, 1);
        var (pitch, yaw, torso, rock) = Peaks(r, h.AttackFrames + h.HoldFrames);
        var share = part == StruckPart.Torso ? R.BodyHitHeadShare : 1.0;
        Assert.Equal(h.HeadPitchDeg * share, pitch, 9);
        Assert.Equal(h.HeadYawDeg * share, yaw, 9);
        Assert.Equal(h.TorsoPitchDeg, torso, 9);
        Assert.Equal(h.RockBackH, rock, 9);
        for (var i = 0; i < h.ReturnFrames; i++)
        {
            r.Step();
        }

        Assert.False(r.IsActive);
        Assert.Equal(0.0, r.Step().HeadYawDeg);
    }

    [Fact]
    public void The_hook_yaw_sign_follows_the_striking_gloves_side_like_the_straights()
    {
        double YawOf(ContactKind kind, BodySide side, int facing)
        {
            var r = new HitReaction(R);
            r.Register(kind, StruckPart.Head, side, facing);
            var last = 0.0;
            for (var i = 0; i < R.Hook.AttackFrames + 1; i++)
            {
                last = r.Step().HeadYawDeg;
            }

            return last;
        }

        foreach (var side in new[] { BodySide.Left, BodySide.Right })
        {
            Assert.Equal(Math.Sign(YawOf(ContactKind.Cross, side, 1)), Math.Sign(YawOf(ContactKind.LeadHook, side, 1)));
            Assert.Equal(Math.Sign(YawOf(ContactKind.Jab, side, -1)), Math.Sign(YawOf(ContactKind.RearHook, side, -1)));
        }

        Assert.Equal(-Math.Sign(YawOf(ContactKind.LeadHook, BodySide.Left, 1)), Math.Sign(YawOf(ContactKind.LeadHook, BodySide.Right, 1)));
    }

    [Fact]
    public void Stacking_a_hook_with_any_other_kind_keeps_every_channel_within_the_cap_of_the_cross()
    {
        var cross = R.Cross;
        var cap = R.StackCapShare;
        foreach (var other in new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook })
        {
            foreach (var hook in HookKinds)
            {
                var r = new HitReaction(R);
                for (var round = 0; round < 6; round++)
                {
                    r.Register(round % 2 == 0 ? other : hook, round % 3 == 0 ? StruckPart.Torso : StruckPart.Head, BodySide.Left, 1);
                    for (var i = 0; i < 5; i++)
                    {
                        var p = r.Step();
                        Assert.True(p.HeadPitchDeg <= (cap * cross.HeadPitchDeg) + 1e-9);
                        Assert.True(Math.Abs(p.HeadYawDeg) <= (cap * cross.HeadYawDeg) + 1e-9);
                        Assert.True(p.TorsoPitchDeg <= (cap * cross.TorsoPitchDeg) + 1e-9);
                        Assert.True(p.RockBackH <= (cap * cross.RockBackH) + 1e-9);
                    }
                }
            }
        }
    }

    [Fact]
    public void A_lone_hook_ends_within_sixty_ticks()
    {
        var h = R.Hook;
        Assert.True(h.AttackFrames + h.HoldFrames + h.ReturnFrames <= 60);
    }

    // AC27
    [Theory]
    [InlineData(ContactKind.LeadHook)]
    [InlineData(ContactKind.RearHook)]
    public void A_hook_pushes_the_camera_in_by_the_cross_amount_and_a_jab_by_its_own(ContactKind hook)
    {
        var t = RigKit.Tuning;
        double Peak(ContactKind kind)
        {
            var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
            rig.RegisterContact(kind);
            var best = 0.0;
            for (var i = 0; i < 20; i++)
            {
                var pose = rig.Tick(0.01, -1.5, RigKit.OpponentX, RigKit.Wide);
                best = Math.Max(best, t.Intro.EndDistanceM - pose.Distance);
            }

            return best;
        }

        Assert.Equal(Peak(ContactKind.Cross), Peak(hook), 9);
        Assert.Equal(t.PunchIn.CrossM, Peak(hook), 9);
        Assert.True(Peak(ContactKind.Jab) < Peak(hook) || t.PunchIn.JabM == t.PunchIn.CrossM);
    }

    [Fact]
    public void The_contact_text_names_each_hook()
    {
        var banner = new ContactBanner(10);
        banner.Show(ContactKind.LeadHook);
        Assert.Equal("Contact: Lead Hook", banner.Text);
        banner.Show(ContactKind.RearHook);
        Assert.Equal("Contact: Rear Hook", banner.Text);
        banner.Show(ContactKind.Jab);
        Assert.Equal("Contact: Jab", banner.Text);
        banner.Show(ContactKind.Cross);
        Assert.Equal("Contact: Cross", banner.Text);
    }

    // AC15 extended to the hook pairs: the reaction of A is still at least 20 percent of its peak when a named follow-up B lands.
    [Fact]
    public void A_hook_reaction_is_still_clearly_visible_when_a_named_follow_up_lands()
    {
        var kinds = new[] { (FighterState.Jab, ContactKind.Jab), (FighterState.Cross, ContactKind.Cross), (FighterState.LeadHook, ContactKind.LeadHook), (FighterState.RearHook, ContactKind.RearHook) };
        var checkedPairs = 0;
        foreach (var (a, ak) in kinds)
        {
            foreach (var (b, _) in kinds)
            {
                if (!Moves.Get(a).CancelInto.Contains(b) || !(a is FighterState.LeadHook || b is FighterState.LeadHook || a is FighterState.RearHook || b is FighterState.RearHook))
                {
                    continue;
                }

                var da = Moves.Get(a);
                var db = Moves.Get(b);
                var from = da.ActiveFrames + db.StartupFrames - Moves.FlowSkipFrames;
                var to = da.ActiveFrames + da.RecoveryFrames - 1 + db.StartupFrames;
                for (var g = from; g <= to; g++)
                {
                    var r = new HitReaction(R);
                    r.Register(ak, StruckPart.Head, BodySide.Left, 1);
                    var peak = ak == ContactKind.Jab ? R.Jab : ak == ContactKind.Cross ? R.Cross : R.Hook;
                    ReactionPose p = default;
                    for (var i = 0; i < g; i++)
                    {
                        p = r.Step();
                    }

                    Assert.True(
                        p.HeadPitchDeg >= 0.2 * peak.HeadPitchDeg && Math.Abs(p.HeadYawDeg) >= 0.2 * peak.HeadYawDeg && p.TorsoPitchDeg >= 0.2 * peak.TorsoPitchDeg && p.RockBackH >= 0.2 * peak.RockBackH,
                        $"{a} then {b} at gap {g}: the reaction fell under 20 percent of its peak");
                }

                checkedPairs++;
            }
        }

        Assert.True(checkedPairs >= 6);
    }
}
