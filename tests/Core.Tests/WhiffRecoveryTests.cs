using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Boxing.Core.Tests.OvercommitKit;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 AC21 (issue #55, docs/specs/overcommit-counters.md R1, R2): what a whiff is, the longer Recovery and its cost.</summary>
public class WhiffRecoveryTests
{
    public enum Miss
    {
        OutOfReach,
        ShortHead,
        Slipped,
    }

    private sealed record Run(int Startup, int Active, int Recovery, List<(int Frame, bool Whiffing)> RecoveryTicks, bool WhiffingOutsideRecovery, double StaminaAfter);

    /// <summary>One punch pressed on tick 1 by one boxer, against the other's <paramref name="other"/> script; counts its ticks per phase.</summary>
    private static Run Throw(Bout bout, bool playerThrows, FighterState kind, bool body, Func<int, FighterInput>? other = null)
    {
        var tick = 0;
        var counts = new Dictionary<MovePhase, int> { [MovePhase.Startup] = 0, [MovePhase.Active] = 0, [MovePhase.Recovery] = 0 };
        var recovery = new List<(int, bool)>();
        var outside = false;
        var stamina = double.NaN;
        var thrower = Thrower(bout, playerThrows);
        for (var i = 0; i < 90; i++)
        {
            Step(bout, ref tick, playerThrows, t => t == 1 ? Sim.Press(kind, body) : default, other ?? (_ => default));
            if (thrower.State != kind)
            {
                outside |= thrower.InWhiffRecovery;
                if (i > 0)
                {
                    break;
                }

                continue;
            }

            counts[thrower.Phase]++;
            stamina = thrower.Stamina!.Current;
            if (thrower.Phase == MovePhase.Recovery)
            {
                recovery.Add((thrower.PhaseFrame, thrower.InWhiffRecovery));
            }
            else
            {
                outside |= thrower.InWhiffRecovery;
            }
        }

        return new Run(counts[MovePhase.Startup], counts[MovePhase.Active], counts[MovePhase.Recovery], recovery, outside, stamina);
    }

    public static IEnumerable<object[]> WhiffCases() =>
        from kind in PowerPunches
        from body in new[] { false, true }
        from player in new[] { true, false }
        from miss in new[] { Miss.OutOfReach, Miss.ShortHead, Miss.Slipped }
        where miss == Miss.OutOfReach || (!body && (miss == Miss.ShortHead || kind == FighterState.Cross))
        select new object[] { kind, body, player, miss };

    [Theory]
    [MemberData(nameof(WhiffCases))]
    public void AC21_1_AWhiffedPowerPunchHasTheLongerRecoveryAndIsInWhiffRecoveryOnExactlyThoseTicks(FighterState kind, bool body, bool playerThrows, Miss miss)
    {
        var bout = Bout(miss == Miss.OutOfReach ? FarGap : NearGap, NoPunish);
        var thrower = Thrower(bout, playerThrows);
        if (miss == Miss.ShortHead)
        {
            thrower.HeadReach = (_, _) => false;
        }

        Func<int, FighterInput> other = miss == Miss.Slipped ? t => t == 1 ? Sim.Press(FighterState.SlipLeft) : default : _ => default;
        var def = Moves.Get(kind);
        var run = Throw(bout, playerThrows, kind, body, other);
        var extended = def.RecoveryFrames + Overcommit.ExtraRecoveryFrames(kind);
        Assert.Equal(def.StartupFrames, run.Startup);
        Assert.Equal(def.ActiveFrames, run.Active);
        Assert.Equal(extended, run.Recovery);
        Assert.Equal(Enumerable.Range(1, extended).Select(f => (f, true)), run.RecoveryTicks);
        Assert.False(run.WhiffingOutsideRecovery);
        Assert.Equal(StaminaData.MaxFor(5) - StaminaData.Costs.Of(kind) - StaminaData.Costs.WhiffExtra, run.StaminaAfter, 9);
    }

    public static IEnumerable<object[]> ExemptCases() =>
        from kind in AllPunches
        from player in new[] { true, false }
        from how in new[] { "landed-head", "landed-body", "blocked", "out-of-reach" }
        where how != "out-of-reach" || kind == FighterState.Jab
        select new object[] { kind, player, how };

    [Theory]
    [MemberData(nameof(ExemptCases))]
    public void AC21_2_AJabWhateverItsResultAndALandedOrBlockedPunchAreNeverExtended(FighterState kind, bool playerThrows, string how)
    {
        // A jab that is Slipped is the last jab case (only jab and cross to the head can be slipped).
        var bout = Bout(how == "out-of-reach" ? FarGap : NearGap, NoPunish);
        var blocked = how == "blocked";
        var tick = 0;
        for (var i = 0; blocked && i < 10; i++)
        {
            Step(bout, ref tick, playerThrows, _ => default, _ => new FighterInput(GuardHeld: true));
        }

        var thrower = Thrower(bout, playerThrows);
        var def = Moves.Get(kind);
        var frames = 0;
        var recovery = 0;
        var outcome = (HitOutcome?)null;
        for (var i = 0; i < 90; i++)
        {
            bout.CpuInputOverride = _ => playerThrows ? (blocked ? new FighterInput(GuardHeld: true) : default) : (i == 0 ? Sim.Press(kind, how == "landed-body") : default);
            bout.Tick(playerThrows ? (i == 0 ? Sim.Press(kind, how == "landed-body") : default) : (blocked ? new FighterInput(GuardHeld: true) : default));
            outcome ??= (playerThrows ? bout.PlayerStrike : bout.CpuStrike)?.Outcome;
            Assert.False(thrower.InWhiffRecovery);
            if (thrower.State == kind)
            {
                frames++;
                recovery += thrower.Phase == MovePhase.Recovery ? 1 : 0;
                Assert.Equal(StaminaData.MaxFor(5) - StaminaData.Costs.Of(kind), thrower.Stamina!.Current, 9);
            }
        }

        Assert.Equal(how switch { "blocked" => HitOutcome.Blocked, "out-of-reach" => (HitOutcome?)null, _ => HitOutcome.Landed }, outcome);
        Assert.Equal(def.TotalFrames, frames);
        Assert.Equal(def.RecoveryFrames, recovery);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AC21_2_ASlippedJabIsNotExtended(bool playerThrows)
    {
        var bout = Bout(NearGap, NoPunish);
        var run = Throw(bout, playerThrows, FighterState.Jab, false, t => t == 1 ? Sim.Press(FighterState.SlipRight) : default);
        Assert.Equal(Moves.Get(FighterState.Jab).RecoveryFrames, run.Recovery);
        Assert.All(run.RecoveryTicks, r => Assert.False(r.Whiffing));
        Assert.Equal(StaminaData.MaxFor(5) - StaminaData.Costs.Of(FighterState.Jab), run.StaminaAfter, 9);
    }

    [Theory]
    [InlineData(FighterState.Cross)]
    [InlineData(FighterState.RearHook)]
    public void AC21_3_TheExtraCostIsPaidOnceOnTheFirstRecoveryTickAndRestartsTheRegenDelay(FighterState kind)
    {
        var bout = Bout(FarGap, NoPunish);
        var def = Moves.Get(kind);
        var w = def.StartupFrames + def.ActiveFrames + 1;
        var paid = StaminaData.MaxFor(5) - StaminaData.Costs.Of(kind);
        for (var tick = 1; tick <= w + StaminaData.RegenDelayFrames; tick++)
        {
            bout.Tick(tick == 1 ? Sim.Press(kind) : default);
            var current = bout.Player.Stamina!.Current;
            if (tick < w)
            {
                Assert.Equal(paid, current, 9);
            }
            else if (tick < w + StaminaData.RegenDelayFrames)
            {
                Assert.Equal(paid - StaminaData.Costs.WhiffExtra, current, 9);
            }
            else
            {
                Assert.True(current > paid - StaminaData.Costs.WhiffExtra, "no regen after the delay from the whiff");
            }
        }
    }

    public static IEnumerable<object[]> SlipCancels() => from kind in PowerPunches from player in new[] { true, false } select new object[] { kind, player };

    [Theory]
    [MemberData(nameof(SlipCancels))]
    public void AC21_3_ASlipStillCancelsOnEveryRecoveryTickAndTheCostStaysPaidOnce(FighterState kind, bool playerThrows)
    {
        var def = Moves.Get(kind);
        var w = def.StartupFrames + def.ActiveFrames + 1;
        for (var k = 0; k < def.RecoveryFrames + Overcommit.ExtraRecoveryFrames(kind); k++)
        {
            var bout = Bout(FarGap, NoPunish);
            var thrower = Thrower(bout, playerThrows);
            var tick = 0;
            while (tick < w + k)
            {
                Step(bout, ref tick, playerThrows, t => t == 1 ? Sim.Press(kind) : t == w + k ? Sim.Press(FighterState.SlipLeft) : default, _ => default);
            }

            Assert.Equal(FighterState.SlipLeft, thrower.State);
            Assert.Equal(1, thrower.PhaseFrame);
            Assert.False(thrower.InWhiffRecovery);
            Assert.Equal(StaminaData.MaxFor(5) - StaminaData.Costs.Of(kind) - StaminaData.Costs.WhiffExtra - StaminaData.Costs.Slip, thrower.Stamina!.Current, 9);
        }
    }

    [Theory]
    [InlineData(FighterState.LeadHook, false, FighterState.Cross, false)]
    [InlineData(FighterState.RearUppercut, true, FighterState.LeadHook, false)]
    [InlineData(FighterState.LeadHook, true, FighterState.LeadHook, false)]
    public void AC21_3_ANamedFollowUpStillCancelsOnEveryRecoveryTickAndTheCostStaysPaidOnce(FighterState first, bool firstBody, FighterState next, bool nextBody)
    {
        var def = Moves.Get(first);
        var w = def.StartupFrames + def.ActiveFrames + 1;
        for (var k = 0; k < def.RecoveryFrames + Overcommit.ExtraRecoveryFrames(first); k++)
        {
            var bout = Bout(FarGap, NoPunish);
            for (var tick = 1; tick <= w + k; tick++)
            {
                bout.Tick(tick == 1 ? Sim.Press(first, firstBody) : tick == w + k ? Sim.Press(next, nextBody) : default);
                Assert.True(tick != w + k - 1 || bout.Player.State == first);
            }

            Assert.Equal(next, bout.Player.State);
            Assert.Equal(2, bout.Player.ChainLength);
            Assert.False(bout.Player.InWhiffRecovery);
            Assert.Equal(StaminaData.MaxFor(5) - StaminaData.Costs.Of(first) - StaminaData.Costs.WhiffExtra - StaminaData.Costs.Of(next), bout.Player.Stamina!.Current, 9);
        }
    }

    [Theory]
    [InlineData(FighterState.Cross)]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearUppercut)]
    public void AC21_4_TheResetStartsAfterTheLongerRecovery(FighterState kind)
    {
        var def = Moves.Get(kind);
        var last = def.TotalFrames + Overcommit.ExtraRecoveryFrames(kind); // the punch's last tick
        var pressed = last + 3; // inside the reset, and young enough in the buffer to start when the reset ends
        var bout = Bout(FarGap, NoPunish);
        var started = 0;
        for (var tick = 1; tick <= last + Moves.UnnamedResetFrames + 3 && started == 0; tick++)
        {
            bout.Tick(tick == 1 ? Sim.Press(kind) : tick == pressed ? Sim.Press(FighterState.Jab) : default);
            started = bout.Player.State == FighterState.Jab ? tick : 0;
            Assert.True(tick > last || bout.Player.State == kind);
        }

        Assert.Equal(last + 1 + Moves.UnnamedResetFrames, started);
    }

    [Theory]
    [MemberData(nameof(SlipCancels))]
    public void AC21_4_ThePoseFallsOnEveryRecoveryTickWithoutASnap(FighterState kind, bool playerThrows)
    {
        var bout = Bout(FarGap, NoPunish);
        var thrower = Thrower(bout, playerThrows);
        var limit = 1.0 / (Moves.Get(kind).RecoveryFrames + 1); // the largest step of the normal Recovery
        var tick = 0;
        var previous = double.NaN;
        var seen = 0;
        for (var i = 0; i < 60; i++)
        {
            Step(bout, ref tick, playerThrows, t => t == 1 ? Sim.Press(kind) : default, _ => default);
            var blend = PoseBlend.From(thrower, Moves, Stance.Orthodox);
            var amount = Math.Max(blend.LeftExtend, blend.RightExtend);
            if (thrower.State == kind && thrower.Phase == MovePhase.Recovery)
            {
                Assert.InRange(amount, 0, 1);
                Assert.True(amount < previous, $"the pose did not fall on recovery frame {thrower.PhaseFrame}");
                Assert.True(previous - amount <= limit + 1e-9, $"the pose jumped by {previous - amount} on recovery frame {thrower.PhaseFrame}");
                seen++;
            }

            previous = amount;
        }

        Assert.Equal(Moves.Get(kind).RecoveryFrames + Overcommit.ExtraRecoveryFrames(kind), seen);
    }
}
