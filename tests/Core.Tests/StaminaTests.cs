using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Slice F1 (issue #48): the stamina meter alone (R1, R3, R4; AC33.3, AC33.4, AC33.6, AC34). Expected numbers come from the shipped data file.</summary>
public class StaminaTests
{
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly int TickRate = TestData.Moves().TickRate;

    private static Stamina Neutral() => new(T, T.NeutralStat, TickRate);

    private static void Ticks(Stamina s, int count, bool guarding = false)
    {
        for (var i = 0; i < count; i++)
        {
            s.Settle(guarding);
        }
    }

    [Fact]
    public void AMeterStartsAtMaxFreshFromTheStatStaminaStat()
    {
        for (var stat = 1; stat <= TestData.Roster().StatMax; stat++)
        {
            var s = new Stamina(T, stat, TickRate);
            Assert.Equal(T.BaseMax * (1 + (stat - T.NeutralStat) * T.PerStatPointShare), s.Max, 9);
            Assert.Equal(s.Max, s.Current);
            Assert.Equal(1.0, s.Share);
            Assert.Equal(StaminaCondition.Fresh, s.Condition);
        }
    }

    [Fact]
    public void ANeutralStatGivesBaseMaxAndAHigherStatAMoreRoomySameRateMeter()
    {
        Assert.Equal(T.BaseMax, Neutral().Max);
        var low = new Stamina(T, 3, TickRate);
        var high = new Stamina(T, 8, TickRate);
        Assert.True(high.Max > low.Max);
        low.Set(low.Max / 2);
        high.Set(high.Max / 2);
        low.Spend(T.Costs.Cross);
        high.Spend(T.Costs.Cross);
        var lowBefore = low.Current;
        var highBefore = high.Current;
        Ticks(low, T.RegenDelayFrames + TickRate);
        Ticks(high, T.RegenDelayFrames + TickRate);
        Assert.Equal(lowBefore + T.RegenPerSecond, low.Current, 6);
        Assert.Equal(highBefore + T.RegenPerSecond, high.Current, 6);
    }

    [Fact]
    public void SpendingLowersByTheCostAndNeverBelowZero()
    {
        var s = Neutral();
        s.Spend(T.Costs.Cross);
        Assert.Equal(T.BaseMax - T.Costs.Cross, s.Current, 9);
        s.Spend(10_000);
        Assert.Equal(0, s.Current);
        s.Spend(T.Costs.Jab);
        Assert.Equal(0, s.Current);
    }

    [Fact]
    public void RegenWaitsTheDelayThenAddsRegenPerSecondOverTickRateEveryTick()
    {
        var s = Neutral();
        Ticks(s, 3);
        s.Spend(T.Costs.Cross); // the cost of tick 4
        var after = s.Current;
        s.Settle(false); // tick 4 itself (delay > 0)
        for (var i = 1; i < T.RegenDelayFrames; i++)
        {
            s.Settle(false); // ticks c+1 .. c+delay-1
            Assert.Equal(after, s.Current);
        }

        s.Settle(false); // tick c + delay
        Assert.Equal(after + T.RegenPerSecond / TickRate, s.Current, 9);
        s.Settle(false);
        Assert.Equal(after + 2 * T.RegenPerSecond / TickRate, s.Current, 9);
    }

    [Fact]
    public void ANewCostRestartsTheDelayEvenWhenItIsClamped()
    {
        var s = Neutral();
        s.Spend(10_000);
        Ticks(s, T.RegenDelayFrames - 1);
        Assert.Equal(0, s.Current);
        s.Spend(T.Costs.Jab); // clamped at 0 but still a cost: the delay restarts on this tick
        Ticks(s, T.RegenDelayFrames);
        Assert.Equal(0, s.Current);
        Ticks(s, 1);
        Assert.Equal(T.RegenPerSecond / TickRate, s.Current, 9);
    }

    [Fact]
    public void RegenNeverRaisesStaminaAboveMax()
    {
        var s = Neutral();
        s.Spend(0.01);
        Ticks(s, T.RegenDelayFrames + 10 * TickRate);
        Assert.Equal(s.Max, s.Current);
    }

    [Fact]
    public void BeforeTheFirstCostTheDelayIsOver()
    {
        var s = Neutral();
        s.Set(s.Max / 2);
        Ticks(s, 1);
        Assert.Equal(s.Max / 2 + T.RegenPerSecond / TickRate, s.Current, 9);
    }

    [Fact]
    public void AGuardingTickRegensAtGuardRegenMultAndAnyOtherTickAtFullRate()
    {
        var s = Neutral();
        s.Set(s.Max / 2);
        var start = s.Current;
        Ticks(s, 1, guarding: true);
        Assert.Equal(start + T.RegenPerSecond * T.GuardRegenMult / TickRate, s.Current, 9);
        var mid = s.Current;
        Ticks(s, 1, guarding: false);
        Assert.Equal(mid + T.RegenPerSecond / TickRate, s.Current, 9);
    }

    /// <summary>The shares of the AC33.6 script; the meter is neutral so share x max is the stamina.</summary>
    [Fact]
    public void TheConditionScriptOfAc336GivesFreshTiredTiredFreshFreshTiredExhaustedExhaustedTiredTired()
    {
        double tired = T.TiredShare, exhausted = T.ExhaustedShare, h = T.ConditionHysteresis;
        var shares = new[] { 1, tired - 0.001, tired + h - 0.001, tired + h, tired + h - 0.001, tired - 0.001, exhausted - 0.001, exhausted + h - 0.001, exhausted + h, tired + h - 0.001 };
        var expected = new[]
        {
            StaminaCondition.Fresh, StaminaCondition.Tired, StaminaCondition.Tired, StaminaCondition.Fresh, StaminaCondition.Fresh, StaminaCondition.Tired,
            StaminaCondition.Exhausted, StaminaCondition.Exhausted, StaminaCondition.Tired, StaminaCondition.Tired,
        };
        var s = Neutral();
        for (var i = 0; i < shares.Length; i++)
        {
            s.Set(shares[i] * s.Max);
            Assert.Equal(expected[i], s.Condition);
        }
    }

    [Fact]
    public void AOneTickDropFromFreshBelowExhaustedIsExhaustedAndAOneTickRiseToFullIsFresh()
    {
        var s = Neutral();
        s.Set((T.ExhaustedShare - 0.001) * s.Max);
        Assert.Equal(StaminaCondition.Exhausted, s.Condition);
        s.Set(s.Max);
        Assert.Equal(StaminaCondition.Fresh, s.Condition);
    }

    [Fact]
    public void ABoundaryIsExactAsWrittenWithinOneEMinusNine()
    {
        var s = Neutral();
        s.Set(T.TiredShare * s.Max); // share == tiredShare is not below it
        Assert.Equal(StaminaCondition.Fresh, s.Condition);
        s.Set((T.TiredShare - 1e-6) * s.Max);
        Assert.Equal(StaminaCondition.Tired, s.Condition);
        s.Set((T.TiredShare + T.ConditionHysteresis) * s.Max); // exactly the exit threshold leaves Tired
        Assert.Equal(StaminaCondition.Fresh, s.Condition);
    }

    [Fact]
    public void TheConditionIsUpdatedAfterTheCostsAndTheRegenOfTheTick()
    {
        var s = Neutral();
        s.Set(T.TiredShare * s.Max + 0.5 * T.Costs.Jab); // just above Tired
        s.Spend(T.Costs.Jab); // share falls below the threshold
        Assert.Equal(StaminaCondition.Fresh, s.Condition); // not yet: the condition updates at the end of the tick
        s.Settle(false);
        Assert.Equal(StaminaCondition.Tired, s.Condition);
    }

    [Fact]
    public void TheCarriedMultiplierAndExtraStartupFollowTheCondition()
    {
        var s = Neutral();
        Assert.Equal((1.0, 0), (s.DamageMult, s.StartupExtraFrames));
        s.Set(0.5 * T.TiredShare * s.Max + 0.5 * T.ExhaustedShare * s.Max);
        Assert.Equal((T.TiredDamageMult, T.TiredStartupExtraFrames), (s.DamageMult, s.StartupExtraFrames));
        s.Set(0);
        Assert.Equal((T.ExhaustedDamageMult, T.ExhaustedStartupExtraFrames), (s.DamageMult, s.StartupExtraFrames));
        Assert.Equal(0, s.Share);
    }

    [Fact]
    public void ConditionNeverFlickersOnASlowDrainAndRegen()
    {
        var s = Neutral();
        var changes = new List<StaminaCondition> { s.Condition };
        for (var i = 0; i < 60; i++)
        {
            s.Spend(T.Costs.Jab);
            Ticks(s, 1);
            if (s.Condition != changes[^1])
            {
                changes.Add(s.Condition);
            }
        }

        Assert.Equal(new[] { StaminaCondition.Fresh, StaminaCondition.Tired, StaminaCondition.Exhausted }, changes);
    }
}
