using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #14 round 2 (AC26 to AC31): the upper-body lean eases between slips and punches instead of snapping.</summary>
public class UpperBodyLeanTests
{
    private const double Eps = 1e-9;

    private static readonly FootworkTuning T = TestData.Footwork();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly VisualTuning V = Moves.Visual;
    private static readonly int Frames = T.Smoothing.UpperBodyFrames;
    private static readonly double YawLimit = V.UpperYawRangeDeg / Frames;
    private static readonly double RollLimit = 2 * V.SlipLeanDeg / Frames;
    private static readonly double DipLimit = (V.SlipHeadDropH - T.Slip.HipDropH) / Frames;

    public static IEnumerable<object[]> Cases()
    {
        foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
        {
            foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
            {
                foreach (var punch in new[] { FighterState.Jab, FighterState.Cross })
                {
                    yield return new object[] { stance, slip, punch };
                }
            }
        }
    }

    private static UpperBodyLean Make() => new(T, V);

    private static PoseBlend Slip(double a, EvadeSide side) => new(0, 0, 0, 0, a, side);

    private static void AssertStepAndNoOvershoot(UpperBodyPose before, UpperBodyPose after, UpperBodyPose raw)
    {
        Assert.True(Math.Abs(after.YawDeg - before.YawDeg) <= YawLimit + Eps, $"yaw jumped {after.YawDeg - before.YawDeg}");
        Assert.True(Math.Abs(after.RollDeg - before.RollDeg) <= RollLimit + Eps, $"roll jumped {after.RollDeg - before.RollDeg}");
        Assert.True(Math.Abs(after.DipH - before.DipH) <= DipLimit + Eps, $"dip jumped {after.DipH - before.DipH}");
        AssertBetween(before.YawDeg, after.YawDeg, raw.YawDeg);
        AssertBetween(before.RollDeg, after.RollDeg, raw.RollDeg);
        AssertBetween(before.DipH, after.DipH, raw.DipH);
    }

    /// <summary>The new value lies between the old value and the target: it moved toward the target and did not pass it.</summary>
    private static void AssertBetween(double before, double after, double target)
    {
        Assert.InRange(after, Math.Min(before, target) - Eps, Math.Max(before, target) + Eps);
    }

    private static void AssertSame(UpperBodyPose expected, UpperBodyPose actual)
    {
        Assert.Equal(expected.YawDeg, actual.YawDeg, 9);
        Assert.Equal(expected.RollDeg, actual.RollDeg, 9);
        Assert.Equal(expected.DipH, actual.DipH, 9);
    }

    /// <summary>Runs the real state machine: slip, then the punch pressed on the first recovery tick. Returns every tick's blend.</summary>
    private static List<(PoseBlend Blend, FighterState State, MovePhase Phase)> SlipCancelledIntoPunch(Stance stance, FighterState slip, FighterState punch, bool onFirstCounterTick = false)
    {
        var roster = TestData.Roster();
        var f = new PlayerFighter(Moves, roster.PlayerX, roster.OpponentX);
        var run = new List<(PoseBlend, FighterState, MovePhase)>();
        f.Tick(new FighterInput(SlipLeftPressed: slip == FighterState.SlipLeft, SlipRightPressed: slip == FighterState.SlipRight));
        run.Add((PoseBlend.From(f, Moves, stance), f.State, f.Phase));
        var pressed = false;
        for (var i = 0; i < 80; i++)
        {
            // Issue #27: a punch may also cancel the slip from its Active frame punchCancelFromActiveFrame on; the press tick is the one after the state seen here.
            var press = !pressed && f.State == slip && (onFirstCounterTick
                ? f.Phase == MovePhase.Active && f.PhaseFrame == Moves.Get(slip).PunchCancelFromActiveFrame - 1
                : f.Phase == MovePhase.Recovery);
            pressed |= press;
            f.Tick(new FighterInput(JabPressed: press && punch == FighterState.Jab, CrossPressed: press && punch == FighterState.Cross));
            run.Add((PoseBlend.From(f, Moves, stance), f.State, f.Phase));
        }

        Assert.True(pressed, "the slip never reached recovery");
        return run;
    }

    // ---- AC27, AC29: slip cancelled into a punch ----

    [Theory]
    [MemberData(nameof(Cases))]
    public void Slip_cancelled_into_a_punch_never_jumps_and_reaches_the_punch_pose_by_contact(Stance stance, FighterState slip, FighterState punch)
    {
        var lean = Make();
        var before = default(UpperBodyPose);
        var sawPunchContact = false;
        foreach (var (blend, state, phase) in SlipCancelledIntoPunch(stance, slip, punch))
        {
            var after = lean.Step(blend);
            AssertStepAndNoOvershoot(before, after, UpperBodyLean.Raw(blend, V, T.Slip.HipDropH));
            if (state == punch && phase == MovePhase.Active && !sawPunchContact)
            {
                sawPunchContact = true;
                AssertSame(UpperBodyLean.Raw(blend, V, T.Slip.HipDropH), after);
            }

            before = after;
        }

        Assert.True(sawPunchContact, "the punch never became active");
        AssertSame(default, before);
    }

    // ---- AC14 (issue #27): the same on the slip's first counter tick, and for a flow punch ----

    [Theory]
    [MemberData(nameof(Cases))]
    public void Slip_cancelled_into_a_punch_on_its_first_counter_tick_never_jumps_and_reaches_the_punch_pose_by_contact(Stance stance, FighterState slip, FighterState punch)
    {
        var lean = Make();
        var before = default(UpperBodyPose);
        var sawPunchContact = false;
        var run = SlipCancelledIntoPunch(stance, slip, punch, onFirstCounterTick: true);
        var firstPunchTick = run.FindIndex(r => r.State == punch);
        Assert.Equal(Moves.Get(slip).StartupFrames + Moves.Get(slip).PunchCancelFromActiveFrame, firstPunchTick + 1); // the counter tick (tick 10 of the slip)
        foreach (var (blend, state, phase) in run)
        {
            var after = lean.Step(blend);
            AssertStepAndNoOvershoot(before, after, UpperBodyLean.Raw(blend, V, T.Slip.HipDropH));
            if (state == punch && phase == MovePhase.Active && !sawPunchContact)
            {
                sawPunchContact = true;
                AssertSame(UpperBodyLean.Raw(blend, V, T.Slip.HipDropH), after);
            }

            before = after;
        }

        Assert.True(sawPunchContact, "the punch never became active");
        AssertSame(default, before);
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void A_flow_punch_with_its_shortened_startup_reaches_its_lean_by_its_first_active_tick(Stance stance)
    {
        foreach (var chain in new[] { new[] { FighterState.Jab, FighterState.Cross }, new[] { FighterState.Jab, FighterState.Jab }, new[] { FighterState.Jab, FighterState.Cross, FighterState.Jab } })
        {
            var sim = new Sim(Moves);
            var lean = Make();
            var before = default(UpperBodyPose);
            var index = 0;
            var press = Sim.Press(chain[0]);
            var checkedContact = 0;
            for (var tick = 0; tick < 200 && !(index + 1 >= chain.Length && sim.Fighter.State == FighterState.Idle && tick > 1); tick++)
            {
                sim.Step(press);
                press = default;
                var f = sim.Fighter;
                var blend = PoseBlend.From(f, Moves, stance);
                var raw = UpperBodyLean.Raw(blend, V, T.Slip.HipDropH);
                var after = lean.Step(blend);
                AssertStepAndNoOvershoot(before, after, raw);
                if (Sim.IsPunch(f.State) && f.Phase == MovePhase.Active && f.PhaseFrame == 1)
                {
                    AssertSame(raw, after);
                    checkedContact++;
                }

                before = after;
                if (index + 1 < chain.Length && f.State == chain[index] && f.Phase == MovePhase.Active && f.PhaseFrame == Moves.Get(f.State).ActiveFrames)
                {
                    index++;
                    press = Sim.Press(chain[index]);
                }
            }

            Assert.Equal(chain.Length, checkedContact);
        }
    }

    // ---- AC26: steady state ----

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void Held_input_settles_on_the_raw_values(Stance stance)
    {
        var lead = StanceRules.LeadSide(stance);
        var rear = StanceRules.RearSide(stance);
        var blends = new[]
        {
            Slip(1, EvadeSide.Left),
            Slip(1, EvadeSide.Right),
            new PoseBlend(rear == BodySide.Left ? 1 : 0, rear == BodySide.Right ? 1 : 0, StanceRules.MirrorSign(stance), 0, 0, EvadeSide.None),
            new PoseBlend(lead == BodySide.Left ? 1 : 0, lead == BodySide.Right ? 1 : 0, 0, 0, 0, EvadeSide.None),
        };
        foreach (var blend in blends)
        {
            var lean = Make();
            var last = default(UpperBodyPose);
            for (var i = 0; i < 2 * Frames; i++)
            {
                last = lean.Step(blend);
            }

            AssertSame(UpperBodyLean.Raw(blend, V, T.Slip.HipDropH), last);
        }
    }

    // ---- AC28: flips and finishing into idle ----

    [Theory]
    [InlineData(EvadeSide.Left, EvadeSide.Right)]
    [InlineData(EvadeSide.Right, EvadeSide.Left)]
    public void Slip_flip_reaches_the_other_side_within_the_upper_body_frames(EvadeSide from, EvadeSide to)
    {
        var lean = Make();
        var before = default(UpperBodyPose);
        for (var i = 0; i < 2 * Frames; i++)
        {
            before = lean.Step(Slip(1, from));
        }

        var target = UpperBodyLean.Raw(Slip(1, to), V, T.Slip.HipDropH);
        for (var i = 1; i <= Frames; i++)
        {
            var after = lean.Step(Slip(1, to));
            AssertStepAndNoOvershoot(before, after, target);
            before = after;
        }

        AssertSame(target, before);
    }

    [Fact]
    public void Slip_finishing_into_idle_eases_to_zero_without_a_drop()
    {
        var lean = Make();
        var before = default(UpperBodyPose);
        for (var i = 0; i < 2 * Frames; i++)
        {
            before = lean.Step(Slip(12.0 / 13.0, EvadeSide.Left));
        }

        for (var i = 0; i < Frames; i++)
        {
            var after = lean.Step(default);
            AssertStepAndNoOvershoot(before, after, default);
            before = after;
        }

        AssertSame(default, before);
    }

    // ---- AC30: head height ----

    [Theory]
    [MemberData(nameof(Cases))]
    public void Head_never_dips_deeper_than_the_slip_pose_plus_bounce_and_settles_on_the_data_value(Stance stance, FighterState slip, FighterState punch)
    {
        var lean = Make();
        var footwork = new Footwork(T, stance, V.CrossTorsoTurnDeg, V.PunchTurnRangeDeg);
        var peakTick = T.Idle.BouncePeriodFrames / 2;
        var deepest = 0.0;
        foreach (var (blend, _, _) in SlipCancelledIntoPunch(stance, slip, punch))
        {
            var drop = footwork.Step(0, blend, peakTick).HipDrop + lean.Step(blend).DipH;
            deepest = Math.Max(deepest, drop);
            Assert.True(drop <= V.SlipHeadDropH + T.Idle.BounceH + Eps, $"head dropped {drop}");
        }

        Assert.True(deepest > 0.5 * V.SlipHeadDropH, "the slip never dipped");
        var settled = Make();
        var fw = new Footwork(T, stance, V.CrossTorsoTurnDeg, V.PunchTurnRangeDeg);
        var last = 0.0;
        for (var i = 0; i < 2 * T.Smoothing.TransitionFrames; i++)
        {
            last = fw.Step(0, Slip(1, EvadeSide.Left), 0).HipDrop + settled.Step(Slip(1, EvadeSide.Left)).DipH;
        }

        Assert.Equal(V.SlipHeadDropH, last, 9);
    }

    // ---- AC31: the lean must finish before contact ----

    [Fact]
    public void Upper_body_frames_do_not_exceed_the_shortest_punch_startup()
    {
        Assert.True(Frames <= Math.Min(Moves.Get(FighterState.Jab).StartupFrames, Moves.Get(FighterState.Cross).StartupFrames) - Moves.FlowSkipFrames); // issue #27: boxer-footwork AC31 became AC14
    }
}
