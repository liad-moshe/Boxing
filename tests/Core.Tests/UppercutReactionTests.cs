using System;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 3: AC35 (reaction.uppercut, footwork and smoothing), the camera push-in, the Contact text and AC15 for the uppercut pairs.</summary>
public class UppercutReactionTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FootworkTuning T = TestData.Footwork();
    private static readonly ReactionTuning R = TestData.HitReaction().Reaction;
    private static readonly ContactKind[] UppercutKinds = { ContactKind.LeadUppercut, ContactKind.RearUppercut };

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
    [InlineData(ContactKind.LeadUppercut, StruckPart.Head, BodySide.Left)]
    [InlineData(ContactKind.LeadUppercut, StruckPart.Torso, BodySide.Right)]
    [InlineData(ContactKind.RearUppercut, StruckPart.Head, BodySide.Right)]
    [InlineData(ContactKind.RearUppercut, StruckPart.Torso, BodySide.Left)]
    public void A_landed_uppercut_peaks_with_the_uppercut_amounts_and_its_head_share_and_ends_exactly_at_zero(ContactKind kind, StruckPart part, BodySide glove)
    {
        var u = R.Uppercut;
        var r = new HitReaction(R);
        r.Register(kind, part, glove, 1);
        var (pitch, yaw, torso, rock) = Peaks(r, u.AttackFrames + u.HoldFrames);
        var share = part == StruckPart.Torso ? R.BodyHitHeadShare : 1.0;
        Assert.Equal(u.HeadPitchDeg * share, pitch, 9);
        Assert.Equal(u.HeadYawDeg * share, yaw, 9);
        Assert.Equal(u.TorsoPitchDeg, torso, 9);
        Assert.Equal(u.RockBackH, rock, 9);
        for (var i = 0; i < u.ReturnFrames; i++)
        {
            r.Step();
        }

        Assert.False(r.IsActive);
        Assert.Equal(0.0, r.Step().HeadYawDeg);
    }

    [Fact]
    public void The_uppercut_yaw_sign_follows_the_striking_gloves_side_like_the_straights()
    {
        double YawOf(ContactKind kind, BodySide side, int facing)
        {
            var r = new HitReaction(R);
            r.Register(kind, StruckPart.Head, side, facing);
            var last = 0.0;
            for (var i = 0; i < R.Uppercut.AttackFrames + 1; i++)
            {
                last = r.Step().HeadYawDeg;
            }

            return last;
        }

        foreach (var side in new[] { BodySide.Left, BodySide.Right })
        {
            Assert.Equal(Math.Sign(YawOf(ContactKind.Cross, side, 1)), Math.Sign(YawOf(ContactKind.LeadUppercut, side, 1)));
            Assert.Equal(Math.Sign(YawOf(ContactKind.Jab, side, -1)), Math.Sign(YawOf(ContactKind.RearUppercut, side, -1)));
        }
    }

    [Fact]
    public void Stacking_an_uppercut_with_any_other_kind_keeps_every_channel_within_the_cap_and_a_lone_hit_ends_within_sixty_ticks()
    {
        var cross = R.Cross;
        var cap = R.StackCapShare;
        foreach (var other in new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook, ContactKind.LeadUppercut, ContactKind.RearUppercut })
        {
            foreach (var uppercut in UppercutKinds)
            {
                var r = new HitReaction(R);
                for (var round = 0; round < 6; round++)
                {
                    r.Register(round % 2 == 0 ? other : uppercut, round % 3 == 0 ? StruckPart.Torso : StruckPart.Head, BodySide.Left, 1);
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

        Assert.True(R.Uppercut.AttackFrames + R.Uppercut.HoldFrames + R.Uppercut.ReturnFrames <= 60);
    }

    [Theory]
    [InlineData(ContactKind.LeadUppercut)]
    [InlineData(ContactKind.RearUppercut)]
    public void An_uppercut_pushes_the_camera_in_by_the_cross_amount(ContactKind uppercut)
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

        Assert.Equal(Peak(ContactKind.Cross), Peak(uppercut), 9);
        Assert.Equal(t.PunchIn.CrossM, Peak(uppercut), 9);
    }

    [Fact]
    public void The_contact_text_names_each_uppercut()
    {
        var banner = new ContactBanner(10);
        banner.Show(ContactKind.LeadUppercut);
        Assert.Equal("Contact: Lead Uppercut", banner.Text);
        banner.Show(ContactKind.RearUppercut);
        Assert.Equal("Contact: Rear Uppercut", banner.Text);
        banner.Show(ContactKind.RearHook);
        Assert.Equal("Contact: Rear Hook", banner.Text);
    }

    // AC15 extended to every pair with an uppercut that cancels from A's Recovery
    [Fact]
    public void An_uppercut_reaction_is_still_clearly_visible_when_a_follow_up_lands()
    {
        var kinds = new[]
        {
            (FighterState.Jab, ContactKind.Jab), (FighterState.Cross, ContactKind.Cross), (FighterState.LeadHook, ContactKind.LeadHook), (FighterState.RearHook, ContactKind.RearHook),
            (FighterState.LeadUppercut, ContactKind.LeadUppercut), (FighterState.RearUppercut, ContactKind.RearUppercut),
        };
        var checkedPairs = 0;
        foreach (var (a, ak) in kinds)
        {
            foreach (var (b, _) in kinds)
            {
                var upper = a is FighterState.LeadUppercut or FighterState.RearUppercut || b is FighterState.LeadUppercut or FighterState.RearUppercut;
                if (!upper || !Moves.Get(a).CancelInto.Contains(b))
                {
                    continue;
                }

                var da = Moves.Get(a);
                var db = Moves.Get(b);
                var from = da.ActiveFrames + db.StartupFrames - Moves.FlowSkipFrames;
                var to = da.ActiveFrames + da.RecoveryFrames - 1 + db.StartupFrames;
                var peak = ak == ContactKind.Jab ? R.Jab : ak == ContactKind.Cross ? R.Cross : ak is ContactKind.LeadHook or ContactKind.RearHook ? R.Hook : R.Uppercut;
                for (var g = from; g <= to; g++)
                {
                    var r = new HitReaction(R);
                    r.Register(ak, StruckPart.Head, BodySide.Left, 1);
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

        Assert.True(checkedPairs >= 10);
    }

    // AC35 footwork
    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void A_lead_uppercut_shifts_weight_like_the_jab_with_no_rear_foot_pivot_and_a_rear_uppercut_pivots_like_the_cross(Stance stance)
    {
        FootworkPose Run(FighterState uppercut, out PoseBlend atActive)
        {
            var sim = new Sim(Moves);
            var fw = new Footwork(T, stance, Moves.Visual.CrossTorsoTurnDeg, Moves.Visual.PunchTurnRangeDeg);
            atActive = default;
            for (var tick = 1; tick <= 60; tick++)
            {
                sim.Step(tick == 1 ? Sim.Press(uppercut) : default);
                var blend = PoseBlend.From(sim.Fighter, Moves, stance);
                if (sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 1)
                {
                    atActive = blend;
                }

                var pose = fw.Step(0, blend, tick);
                if (sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 2)
                {
                    return pose;
                }
            }

            throw new InvalidOperationException("no active tick");
        }

        var lead = Run(FighterState.LeadUppercut, out var leadBlend);
        var rear = Run(FighterState.RearUppercut, out var rearBlend);
        var rearFootOfLead = StanceRules.RearSide(stance) == BodySide.Left ? lead.Left : lead.Right;
        var rearFootOfRear = StanceRules.RearSide(stance) == BodySide.Left ? rear.Left : rear.Right;
        Assert.Equal(0.0, rearFootOfLead.YawDeg);
        Assert.Equal(0.0, rearFootOfLead.HeelLiftDeg);
        Assert.NotEqual(0.0, rearFootOfRear.YawDeg);
        Assert.True(rearFootOfRear.HeelLiftDeg > 0);

        var share = T.Cross.HipTurnShare;
        var settle = share * Moves.Visual.PunchTurnRangeDeg / T.Smoothing.TransitionFrames;
        Assert.InRange(Math.Abs(lead.PelvisYawDeg - (share * leadBlend.HookTurnDeg)), 0, settle * 3);
        Assert.InRange(Math.Abs(rear.PelvisYawDeg - (share * rearBlend.HookTurnDeg)), 0, settle * 3);
        Assert.True(Math.Sign(lead.PelvisYawDeg) == -Math.Sign(rear.PelvisYawDeg));
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void A_hook_out_of_a_body_uppercut_and_an_uppercut_out_of_a_slip_reach_their_raw_lean_within_the_upper_body_frames_and_never_step_above_the_limit(Stance stance)
    {
        // Body uppercut (rear, turn one way) then a lead hook to the head (the other way): the largest turn change between two named neighbours; and a slip's first counter tick.
        foreach (var script in new[] { "uppercut-hook", "slip-uppercut" })
        {
            var sim = new Sim(Moves);
            var lean = new UpperBodyLean(T, Moves.Visual);
            var fw = new Footwork(T, stance, Moves.Visual.CrossTorsoTurnDeg, Moves.Visual.PunchTurnRangeDeg);
            var yawLimit = Moves.Visual.UpperYawRangeDeg / T.Smoothing.UpperBodyFrames;
            var pelvisLimit = T.Cross.HipTurnShare * Moves.Visual.PunchTurnRangeDeg / T.Smoothing.TransitionFrames;
            var counter = Moves.Get(FighterState.SlipLeft).StartupFrames + Moves.Get(FighterState.SlipLeft).PunchCancelFromActiveFrame;
            double previousYaw = 0, previousPelvis = 0;
            var checkedPunch = false;
            for (var tick = 1; tick <= 120; tick++)
            {
                var f = sim.Fighter;
                var press = default(FighterInput);
                if (script == "uppercut-hook")
                {
                    if (tick == 1)
                    {
                        press = Sim.Press(FighterState.RearUppercut, body: true);
                    }
                    else if (f.State == FighterState.RearUppercut && f.Phase == MovePhase.Active && f.PhaseFrame == Moves.Get(FighterState.RearUppercut).ActiveFrames)
                    {
                        press = Sim.Press(FighterState.LeadHook);
                    }
                }
                else if (tick == 1)
                {
                    press = Sim.Press(FighterState.SlipLeft);
                }
                else if (tick == counter)
                {
                    press = Sim.Press(FighterState.RearUppercut);
                }

                sim.Step(press);
                var blend = PoseBlend.From(sim.Fighter, Moves, stance);
                var smoothed = lean.Step(blend);
                var pelvis = fw.Step(0, blend, tick).PelvisYawDeg;
                Assert.True(Math.Abs(smoothed.YawDeg - previousYaw) <= yawLimit + 1e-9, $"{script} tick {tick}: upper yaw step over the limit");
                Assert.True(Math.Abs(pelvis - previousPelvis) <= pelvisLimit + 1e-9, $"{script} tick {tick}: pelvis step over the limit");
                (previousYaw, previousPelvis) = (smoothed.YawDeg, pelvis);
                var isTarget = script == "uppercut-hook" ? sim.Fighter.State == FighterState.LeadHook : sim.Fighter.State == FighterState.RearUppercut;
                if (isTarget && sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 1)
                {
                    Assert.Equal(UpperBodyLean.Raw(blend, Moves.Visual, 0).YawDeg, smoothed.YawDeg, 1e-9);
                    checkedPunch = true;
                }
            }

            Assert.True(checkedPunch, script);
        }
    }
}
