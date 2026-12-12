using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

public class CameraPunchInTests
{
    private static readonly CameraTuning T = RigKit.Tuning;

    // A step that divides attackSeconds (0.1 s), holdSeconds (0.08 s) and returnSeconds (0.3 s) exactly: 10 ticks of ramp, 8 of hold, 30 of fall.
    private const double Fine = 0.01;
    private const double P = -1.5;

    private static double Base => T.Intro.EndDistanceM;

    private static FightCameraRig Settled() => RigKit.Settled(P, RigKit.OpponentX);

    private static double Push(CameraPose pose) => Base - pose.Distance;

    // AC19
    [Theory]
    [InlineData(ContactKind.Jab)]
    [InlineData(ContactKind.Cross)]
    public void A_landed_punch_eases_in_holds_the_peak_then_eases_back_along_a_smoothstep(ContactKind kind)
    {
        var peak = kind == ContactKind.Jab ? T.PunchIn.JabM : T.PunchIn.CrossM;
        var rig = Settled();
        rig.RegisterContact(kind);

        var attackTicks = RigKit.Ticks(T.PunchIn.AttackSeconds, Fine);
        var holdTicks = RigKit.Ticks(T.PunchIn.HoldSeconds, Fine);
        var returnTicks = RigKit.Ticks(T.PunchIn.ReturnSeconds, Fine);
        var previousRise = 0.0;
        for (var k = 1; k <= attackTicks; k++)
        {
            var pose = rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
            var s = (double)k / attackTicks;
            Assert.Equal(peak * s * s * (3 - (2 * s)), Push(pose), 9); // issue #33: smoothstep, so the speed is 0 at both ends
            Assert.True(Push(pose) >= previousRise - 1e-12, "the push-in dropped during the ramp");
            previousRise = Push(pose);
        }

        Assert.Equal(peak, Push(rig.Pose), 9);
        for (var k = 1; k <= holdTicks; k++)
        {
            Assert.Equal(peak, Push(rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide)), 9);
        }

        var previous = peak;
        for (var k = 1; k <= returnTicks; k++)
        {
            var pose = rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
            var u = (double)k / returnTicks;
            Assert.Equal(peak * (1 - (u * u * (3 - (2 * u)))), Push(pose), 9);
            Assert.True(Push(pose) <= previous + 1e-12, "the push-in grew during the return");
            previous = Push(pose);
        }

        Assert.Equal(Base, rig.Pose.Distance);
        Assert.Equal(Base, rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide).Distance);
        Assert.Equal(0.0, rig.PushInM);
    }

    [Fact]
    public void The_half_way_point_of_the_return_is_half_the_peak()
    {
        var rig = Settled();
        rig.RegisterContact(ContactKind.Cross);
        RigKit.Run(rig, T.PunchIn.AttackSeconds + T.PunchIn.HoldSeconds + (T.PunchIn.ReturnSeconds / 2), P, RigKit.OpponentX, dt: Fine);
        Assert.Equal(T.PunchIn.CrossM * 0.5, Push(rig.Pose), 9);
    }

    [Fact]
    public void A_contact_of_kind_None_changes_nothing()
    {
        var with = Settled();
        var without = Settled();
        with.RegisterContact(ContactKind.None);
        for (var k = 0; k < 40; k++)
        {
            Assert.Equal(without.Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide), with.Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide));
        }
    }

    [Fact]
    public void The_push_in_follows_time_not_the_frame_rate()
    {
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
        {
            var at60 = Settled();
            var at30 = Settled();
            at60.RegisterContact(kind);
            at30.RegisterContact(kind);
            foreach (var seconds in new[] { 0.2, 1.0 })
            {
                var a = RigKit.Run(at60, seconds, P, RigKit.OpponentX, dt: 1.0 / 60);
                var b = RigKit.Run(at30, seconds, P, RigKit.OpponentX, dt: 1.0 / 30);
                Assert.True(Math.Abs(a.Distance - b.Distance) < 1e-3, $"{kind}: {a.Distance} vs {b.Distance}");
                RigKit.Run(at60, 0.0, P, RigKit.OpponentX);
            }
        }
    }

    [Fact]
    public void A_contact_is_latched_for_the_next_tick_once_and_never_applied_twice()
    {
        var rig = Settled();
        rig.RegisterContact(ContactKind.Jab);
        Assert.Equal(Base, rig.Pose.Distance); // nothing happens until the render tick consumes it
        RigKit.Run(rig, T.PunchIn.AttackSeconds + T.PunchIn.HoldSeconds + T.PunchIn.ReturnSeconds + 0.05, P, RigKit.OpponentX, dt: Fine);
        var max = 0.0;
        rig.RegisterContact(ContactKind.Jab);
        for (var k = 0; k < 100; k++)
        {
            max = Math.Max(max, Push(rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide)));
        }

        Assert.Equal(T.PunchIn.JabM, max, 9); // a second jab after the first finished is one jab, not two
    }

    // AC20
    [Fact]
    public void A_cross_after_the_jab_ramp_peaks_at_the_capped_sum_and_never_jumps()
    {
        var rig = Settled();
        rig.RegisterContact(ContactKind.Jab);
        var ramp = RigKit.Ticks(T.PunchIn.AttackSeconds, Fine);
        for (var k = 0; k < ramp; k++)
        {
            rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
        }

        Assert.Equal(T.PunchIn.JabM, Push(rig.Pose), 9);
        var before = Push(rig.Pose);
        rig.RegisterContact(ContactKind.Cross);
        var max = 0.0;
        var previous = before;
        for (var k = 0; k < 80; k++)
        {
            var amount = Push(rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide));
            if (k == 0)
            {
                Assert.True(amount >= before - 1e-12, "the push-in dropped on a new contact");
            }

            Assert.True(amount <= T.PunchIn.MaxM + 1e-12);
            Assert.True(previous - amount <= (2 * T.PunchIn.MaxM / T.PunchIn.ReturnSeconds * Fine) + 1e-9, "dropped faster than the fall allows");
            previous = amount;
            max = Math.Max(max, amount);
        }

        Assert.Equal(Math.Min(T.PunchIn.JabM + T.PunchIn.CrossM, T.PunchIn.MaxM), max, 9);
    }

    [Fact]
    public void A_cross_in_the_middle_of_the_ramp_restarts_from_the_current_amount()
    {
        var rig = Settled();
        rig.RegisterContact(ContactKind.Jab);
        rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
        rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
        var now = Push(rig.Pose);
        var s = 2.0 / RigKit.Ticks(T.PunchIn.AttackSeconds, Fine);
        Assert.Equal(T.PunchIn.JabM * s * s * (3 - (2 * s)), now, 9);
        rig.RegisterContact(ContactKind.Cross);
        var max = 0.0;
        for (var k = 0; k < 20; k++)
        {
            var amount = Push(rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide));
            Assert.True(amount >= now - 1e-12 || k > 4);
            max = Math.Max(max, amount);
        }

        Assert.Equal(now + T.PunchIn.CrossM, max, 9);
    }

    [Fact]
    public void Ten_contacts_one_tick_apart_never_exceed_the_cap_or_jump()
    {
        var rig = Settled();
        var previous = 0.0;
        var max = 0.0;
        for (var k = 0; k < 60; k++)
        {
            if (k < 10)
            {
                rig.RegisterContact(k % 2 == 0 ? ContactKind.Jab : ContactKind.Cross);
            }

            var amount = Push(rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide));
            Assert.True(amount <= T.PunchIn.MaxM + 1e-12, $"over the cap at tick {k}");
            if (k < 10)
            {
                Assert.True(amount >= previous - 1e-12, $"the amount dropped on contact tick {k}");
            }

            Assert.True(previous - amount <= (2 * T.PunchIn.MaxM / T.PunchIn.ReturnSeconds * Fine) + 1e-9, $"dropped faster than the fall allows at tick {k}");
            previous = amount;
            max = Math.Max(max, amount);
        }

        Assert.Equal(T.PunchIn.MaxM, max, 9);
    }

    // AC21: with the boxers within cross reach, neither limit binds (at 16:9 the lowest camera X is -0.67 m, and even with the
    // full 0.3 m push-in -0.43 m, while the camera X for a player within reach is at least 0.65 x 0.25 + 0.35 x 1.5 = 0.69 m),
    // so the narrower frame of the push-in cannot move X.
    [Fact]
    public void Only_the_distance_differs_from_a_run_without_contacts()
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var reach = moves.Get(FighterState.Cross).ReachM;
        var inReachFar = o - reach;
        var inReachNear = o - moves.MinSeparationM;
        var with = RigKit.Settled(0.5, o);
        var without = RigKit.Settled(0.5, o);
        var x = 0.5;
        var lastContact = -1;
        var contacts = 0;
        for (var k = 0; k < 400; k++)
        {
            x = RigKit.Step(x, (k / 40) % 2 == 0 ? inReachFar : inReachNear);
            Assert.True(o - x <= reach + 1e-9, "the script left cross reach");
            if (k % 23 == 5 && k < 300)
            {
                with.RegisterContact(k % 2 == 0 ? ContactKind.Jab : ContactKind.Cross);
                lastContact = k;
                contacts++;
            }

            var a = with.Tick(RigKit.Dt, x, o, RigKit.Wide);
            var b = without.Tick(RigKit.Dt, x, o, RigKit.Wide);
            Assert.Equal(b.X, a.X, 12);
            Assert.Equal(b.Height, a.Height, 12);
            Assert.Equal(b.LookHeight, a.LookHeight, 12);
            Assert.Equal(b.FovDeg, a.FovDeg, 12);
            Assert.Equal(b.Phase, a.Phase);
            Assert.Equal(0.0, a.YawDeg);
            Assert.Equal(0.0, a.RollDeg);
            Assert.True(a.Distance <= b.Distance + 1e-12);
            if ((k - lastContact) * RigKit.Dt >= T.PunchIn.AttackSeconds + T.PunchIn.HoldSeconds + T.PunchIn.ReturnSeconds + RigKit.Dt)
            {
                Assert.Equal(b, a);
            }
        }

        Assert.True(contacts > 10, "the script registered too few contacts");
        Assert.Equal(without.Pose, with.Pose);
    }

    // AC22
    private static void AssertFrameRules(CameraPose pose, double player, double opponent, double aspect, string when)
    {
        var half = (RigKit.Width(pose, aspect) / 2) - T.Follow.EdgeMarginM;
        Assert.True(Math.Abs(player - pose.X) <= half + 1e-9, $"player outside the margin {when}");
        Assert.True(Math.Abs(opponent - pose.X) <= half + 1e-9, $"opponent outside the margin {when}");
        Assert.True(Math.Abs(pose.X) <= T.Follow.MaxCameraOffsetM + 1e-12, $"clamp broken {when}");
        Assert.False(RigKit.AllCornersInFrame(pose, aspect, T), $"the whole ring fits {when}");
        Assert.True(pose.Distance >= T.Intro.EndDistanceM - T.PunchIn.MaxM - 1e-12, $"closer than the cap allows {when}");
    }

    [Theory]
    [InlineData(16.0 / 9.0)]
    [InlineData(21.0 / 9.0)]
    public void A_cross_on_every_tick_in_reach_keeps_both_boxers_in_frame(double aspect)
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var reach = moves.Get(FighterState.Cross).ReachM;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var x = RigKit.PlayerStartX;
        var path = new List<double>();
        foreach (var target in new[] { moves.MinX, o - moves.MinSeparationM })
        {
            while (Math.Abs(x - target) > 1e-12)
            {
                x = RigKit.Step(x, target);
                path.Add(x);
            }
        }

        for (var k = 0; k < 120; k++)
        {
            path.Add(x); // stand at the minimum separation and keep landing
        }

        var contacts = 0;
        foreach (var p in path)
        {
            if (o - p <= reach)
            {
                rig.RegisterContact(ContactKind.Cross);
                contacts++;
            }

            AssertFrameRules(rig.Tick(RigKit.Dt, p, o, aspect), p, o, aspect, $"at player X {p}");
        }

        Assert.True(contacts > 100, "the script never landed a cross");
    }

    [Theory]
    [InlineData(16.0 / 9.0)]
    [InlineData(21.0 / 9.0)]
    [InlineData(4.0 / 3.0)]
    public void A_stacked_worst_case_at_the_widest_gap_keeps_the_ring_cut_off(double aspect)
    {
        // The widest gap at which a cross can land: root gap equals the cross reach (a wider gap cannot land a punch, and with
        // the push-in at maxM the 16:9 frame is too narrow for the full 4.3 m gap).
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var p = o - moves.Get(FighterState.Cross).ReachM;
        var rig = RigKit.Settled(p, o, aspect);
        rig.RegisterContact(ContactKind.Jab);
        for (var k = 0; k < RigKit.Ticks(T.PunchIn.AttackSeconds, Fine); k++)
        {
            rig.Tick(Fine, p, o, aspect);
        }

        rig.RegisterContact(ContactKind.Cross);
        var max = 0.0;
        for (var k = 0; k < 60; k++)
        {
            var pose = rig.Tick(Fine, p, o, aspect);
            max = Math.Max(max, Push(pose));
            Assert.False(RigKit.AllCornersInFrame(pose, aspect, T));
            Assert.True(pose.Distance >= T.Intro.EndDistanceM - T.PunchIn.MaxM - 1e-12);
            Assert.True(Math.Abs(pose.X) <= T.Follow.MaxCameraOffsetM + 1e-12);
            AssertFrameRules(pose, p, o, aspect, "worst case");
        }

        Assert.Equal(T.PunchIn.MaxM, max, 9);
    }

    // AC23
    [Fact]
    public void Contacts_during_the_intro_are_ignored_and_leave_no_push_in_when_Follow_begins()
    {
        var with = new FightCameraRig(T);
        var without = new FightCameraRig(T);
        with.RegisterContact(ContactKind.Cross); // before the first tick: IntroHold
        var sawZoom = false;
        for (var k = 0; k < RigKit.Ticks(RigKit.IntroSeconds + 1.0, RigKit.Dt); k++)
        {
            if (k % 3 == 0 && with.Pose.Phase != CameraPhase.Follow)
            {
                with.RegisterContact(k % 2 == 0 ? ContactKind.Jab : ContactKind.Cross);
            }

            var a = with.Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide);
            var b = without.Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide);
            sawZoom |= a.Phase == CameraPhase.IntroZoom;
            Assert.Equal(b, a);
        }

        Assert.True(sawZoom);
        Assert.Equal(without.Pose, with.Pose);
        Assert.Equal(0.0, with.PushInM);
    }

    [Fact]
    public void Reset_clears_an_active_push_in()
    {
        var rig = Settled();
        rig.RegisterContact(ContactKind.Cross);
        rig.Tick(Fine, P, RigKit.OpponentX, RigKit.Wide);
        rig.RegisterContact(ContactKind.Jab); // latched but not yet applied
        Assert.True(rig.PushInM > 0);
        rig.Reset();
        Assert.Equal(0.0, rig.PushInM);
        Assert.Equal(new FightCameraRig(T).Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide), rig.Tick(RigKit.Dt, P, RigKit.OpponentX, RigKit.Wide));
    }
}
