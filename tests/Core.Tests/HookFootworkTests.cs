using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #27 step 2, AC24 (footwork part): hooks map to the jab or cross footwork, the pelvis follows the signed torso turn, the smoothing uses the 50 degree full scale.</summary>
public class HookFootworkTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FootworkTuning T = TestData.Footwork();

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void A_lead_hook_shifts_weight_like_the_jab_with_no_rear_foot_pivot_and_a_rear_hook_pivots_like_the_cross(Stance stance)
    {
        FootworkPose Run(FighterState hook, out PoseBlend atActive)
        {
            var sim = new Sim(Moves);
            var fw = new Footwork(T, stance, Moves.Visual.CrossTorsoTurnDeg, Moves.Visual.PunchTurnRangeDeg);
            var pose = default(FootworkPose);
            atActive = default;
            for (var tick = 1; tick <= 60; tick++)
            {
                sim.Step(tick == 1 ? Sim.Press(hook) : default);
                var blend = PoseBlend.From(sim.Fighter, Moves, stance);
                if (sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 1)
                {
                    atActive = blend;
                }

                pose = fw.Step(0, blend, tick);
                if (sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 2)
                {
                    return pose;
                }
            }

            throw new InvalidOperationException("no active tick");
        }

        var lead = Run(FighterState.LeadHook, out var leadBlend);
        var rear = Run(FighterState.RearHook, out var rearBlend);
        var rearFootOfLead = StanceRules.RearSide(stance) == BodySide.Left ? lead.Left : lead.Right;
        var rearFootOfRear = StanceRules.RearSide(stance) == BodySide.Left ? rear.Left : rear.Right;

        Assert.Equal(0.0, rearFootOfLead.YawDeg);
        Assert.Equal(0.0, rearFootOfLead.HeelLiftDeg);
        Assert.NotEqual(0.0, rearFootOfRear.YawDeg);
        Assert.True(rearFootOfRear.HeelLiftDeg > 0);

        // The pelvis turn is hipTurnShare x the signed torso turn (reached once the smoothing has settled; both signs mirrored by stance).
        var share = T.Cross.HipTurnShare;
        var settle = share * Moves.Visual.PunchTurnRangeDeg / T.Smoothing.TransitionFrames;
        Assert.InRange(Math.Abs(lead.PelvisYawDeg - (share * leadBlend.HookTurnDeg)), 0, settle * 3);
        Assert.InRange(Math.Abs(rear.PelvisYawDeg - (share * rearBlend.HookTurnDeg)), 0, settle * 3);
        Assert.True(Math.Sign(lead.PelvisYawDeg) == -Math.Sign(rear.PelvisYawDeg));
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void A_lead_hook_out_of_a_one_two_reaches_its_raw_lean_within_the_upper_body_frames_and_never_steps_above_the_limit(Stance stance)
    {
        var sim = new Sim(Moves);
        var lean = new UpperBodyLean(T, Moves.Visual);
        var fw = new Footwork(T, stance, Moves.Visual.CrossTorsoTurnDeg, Moves.Visual.PunchTurnRangeDeg);
        var yawLimit = Moves.Visual.UpperYawRangeDeg / T.Smoothing.UpperBodyFrames;
        var pelvisLimit = T.Cross.HipTurnShare * Moves.Visual.PunchTurnRangeDeg / T.Smoothing.TransitionFrames;
        var previousYaw = 0.0;
        var previousPelvis = 0.0;
        var checkedHook = false;
        for (var tick = 1; tick <= 120; tick++)
        {
            var f = sim.Fighter;
            var press = default(FighterInput);
            if (tick == 1)
            {
                press = Sim.Press(FighterState.Jab);
            }
            else if (f.State == FighterState.Jab && f.Phase == MovePhase.Active && f.PhaseFrame == Moves.Get(FighterState.Jab).ActiveFrames)
            {
                press = Sim.Press(FighterState.Cross);
            }
            else if (f.State == FighterState.Cross && f.Phase == MovePhase.Active && f.PhaseFrame == Moves.Get(FighterState.Cross).ActiveFrames)
            {
                press = Sim.Press(FighterState.LeadHook);
            }

            sim.Step(press);
            var blend = PoseBlend.From(sim.Fighter, Moves, stance);
            var smoothed = lean.Step(blend);
            var pelvis = fw.Step(0, blend, tick).PelvisYawDeg;
            Assert.True(Math.Abs(smoothed.YawDeg - previousYaw) <= yawLimit + 1e-9, $"tick {tick}: upper yaw step {Math.Abs(smoothed.YawDeg - previousYaw):0.000} over {yawLimit:0.000}");
            Assert.True(Math.Abs(pelvis - previousPelvis) <= pelvisLimit + 1e-9, $"tick {tick}: pelvis step over the limit");
            (previousYaw, previousPelvis) = (smoothed.YawDeg, pelvis);
            if (sim.Fighter.State == FighterState.LeadHook && sim.Fighter.Phase == MovePhase.Active && sim.Fighter.PhaseFrame == 1)
            {
                Assert.Equal(UpperBodyLean.Raw(blend, Moves.Visual, 0).YawDeg, smoothed.YawDeg, 1e-9);
                checkedHook = true;
            }
        }

        Assert.True(checkedHook);
    }
}
