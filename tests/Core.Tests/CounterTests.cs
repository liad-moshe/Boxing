using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Boxing.Core.Tests.OvercommitKit;

namespace Boxing.Core.Tests;

/// <summary>Slice F4 AC22.1 to AC22.3 (issue #55, docs/specs/overcommit-counters.md R3, R4): what a Counter is and what it does to health and points.</summary>
public class CounterTests
{
    /// <summary>One A-punch thrown so that it reaches B on a chosen tick: its contact tick is its press tick + Startup (a Fresh punch with no flow skip).</summary>
    private static int PressTickFor(FighterState attack, int contactTick) => contactTick - Moves.Get(attack).StartupFrames;

    private sealed record Hit(Strike Strike, FighterState BState, MovePhase BPhase, int BFrame, bool BWhiffing);

    /// <summary>
    /// B does <paramref name="bScript"/> from tick 1; A's <paramref name="attack"/> is timed to make Contact on <paramref name="contactTick"/> (B ticks are numbered from
    /// <see cref="Start"/>). Returns A's strike and what B was doing on that tick, or null when A never made Contact.
    /// </summary>
    private static Hit? Meet(bool aIsPlayer, FighterState attack, bool body, int contactTick, Func<int, FighterInput> bScript, Action<Bout>? setup = null)
    {
        var bout = Bout(NearGap, NoPunish);
        setup?.Invoke(bout);
        var press = PressTickFor(attack, contactTick);
        var tick = 0;
        var a = Thrower(bout, aIsPlayer);
        var b = Target(bout, aIsPlayer);
        while (tick < contactTick)
        {
            Step(bout, ref tick, aIsPlayer, t => t == press ? Sim.Press(attack, body) : default, bScript);
            var strike = aIsPlayer ? bout.PlayerStrike : bout.CpuStrike;
            if (strike is { } s)
            {
                Assert.Equal(contactTick, tick);
                Assert.Equal(a.State, attack);
                return new Hit(s, b.State, b.Phase, b.PhaseFrame, b.InWhiffRecovery);
            }
        }

        return null;
    }

    /// <summary>B's move starts on this tick, late enough that every A punch can be pressed at tick 1 or later.</summary>
    private const int Start = 20;

    private static Func<int, FighterInput> Once(FighterState move, bool body = false) => t => t == Start ? Sim.Press(move, body) : default;

    public static IEnumerable<object[]> Attackers() =>
        from attack in AllPunches from body in new[] { false, true } from aIsPlayer in new[] { true, false } select new object[] { attack, body, aIsPlayer };

    [Theory]
    [MemberData(nameof(Attackers))]
    public void AC22_1_PowerStartupIsOpenFromItsFirstTickToItsLast(FighterState attack, bool body, bool aIsPlayer)
    {
        foreach (var kind in PowerPunches)
        {
            var startup = Moves.Get(kind).StartupFrames;
            foreach (var contact in new[] { Start - 1, Start, Start + startup - 1, Start + startup })
            {
                // B's punch is thrown out of nothing: one tick before its start he is Idle (no Counter), one tick after Startup he is Active (no Counter).
                var hit = Meet(aIsPlayer, attack, body, contact, Once(kind, true))!;
                var open = contact >= Start && contact < Start + startup;
                Assert.True(hit.Strike.Counter == open, $"{kind} struck on tick {contact - Start + 1} of its own start: Counter {hit.Strike.Counter}, {hit.BState} {hit.BPhase} {hit.BFrame}");
                Assert.Equal(HitOutcome.Landed, hit.Strike.Outcome);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Attackers))]
    public void AC22_1_WhiffRecoveryIsOpenOnExactlyItsTicks(FighterState attack, bool body, bool aIsPlayer)
    {
        foreach (var kind in PowerPunches)
        {
            var def = Moves.Get(kind);
            var w = Start + def.StartupFrames + def.ActiveFrames;
            var last = w + def.RecoveryFrames + Overcommit.ExtraRecoveryFrames(kind) - 1;
            foreach (var contact in new[] { w - 1, w, last, last + 1 })
            {
                // B's head punch never reaches (a short head miss), so it is a whiff whatever the gap.
                var hit = Meet(aIsPlayer, attack, body, contact, Once(kind), bout => Target(bout, aIsPlayer).HeadReach = (_, _) => false)!;
                var open = contact >= w && contact <= last;
                Assert.True(hit.Strike.Counter == open, $"{kind} struck on tick {contact - w + 1} of the whiff recovery: Counter {hit.Strike.Counter}, {hit.BState} {hit.BPhase} {hit.BFrame}");
                Assert.Equal(open, hit.BWhiffing);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Attackers))]
    public void AC22_1_NothingElseIsOpen(FighterState attack, bool body, bool aIsPlayer)
    {
        // Every phase of a jab, whiffed or not.
        var jab = Moves.Get(FighterState.Jab);
        foreach (var contact in Enumerable.Range(Start, jab.TotalFrames))
        {
            Assert.False(Meet(aIsPlayer, attack, body, contact, Once(FighterState.Jab), bout => Target(bout, aIsPlayer).HeadReach = (_, _) => false)!.Strike.Counter);
        }

        // Active of every power punch, and the whole Recovery of a Landed one (B hits A's body) and of a Blocked one (A holds guard and B hits the head).
        foreach (var kind in PowerPunches)
        {
            var def = Moves.Get(kind);
            var active = Start + def.StartupFrames;
            foreach (var contact in Enumerable.Range(active, def.ActiveFrames + def.RecoveryFrames))
            {
                Assert.False(Meet(aIsPlayer, attack, body, contact, Once(kind, true))!.Strike.Counter, $"{kind} Landed, contact {contact - active}");
            }
        }

        // Slips (every phase), the guard and Idle.
        var slip = Moves.Get(FighterState.SlipLeft);
        foreach (var contact in Enumerable.Range(Start, slip.TotalFrames + 1))
        {
            Assert.False(Meet(aIsPlayer, attack, body, contact, Once(FighterState.SlipLeft))?.Strike.Counter ?? false);
            Assert.False(Meet(aIsPlayer, attack, body, contact, t => new FighterInput(GuardHeld: true))!.Strike.Counter);
            Assert.False(Meet(aIsPlayer, attack, body, contact, t => default)!.Strike.Counter);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AC22_1_ABlockedPunchLeavesTheThrowerClosedForItsWholeRecovery(bool aIsPlayer)
    {
        // B throws a head cross into A's held guard (Blocked), then A lets go and punches his Recovery.
        foreach (var kind in PowerPunches)
        {
            var def = Moves.Get(kind);
            var active = Start + def.StartupFrames;
            var bout = Bout(NearGap, NoPunish);
            var tick = 0;
            var blocked = false;
            while (tick < active + def.ActiveFrames + def.RecoveryFrames - 1)
            {
                Step(bout, ref tick, aIsPlayer, t => t <= active ? new FighterInput(GuardHeld: true) : t == active + 1 ? Sim.Press(FighterState.Jab, true) : default, Once(kind));
                blocked |= (aIsPlayer ? bout.CpuStrike : bout.PlayerStrike) is { Outcome: HitOutcome.Blocked };
                if ((aIsPlayer ? bout.PlayerStrike : bout.CpuStrike) is { } strike)
                {
                    Assert.False(strike.Counter);
                }
            }

            Assert.True(blocked, $"{kind} was not blocked");
        }
    }

    [Theory]
    [InlineData(FighterState.Cross, 1)]
    [InlineData(FighterState.Cross, 2)]
    [InlineData(FighterState.LeadHook, 1)]
    [InlineData(FighterState.RearUppercut, 2)]
    public void AC22_1_TheWindowOfATiredOrExhaustedPowerStartupIsLonger(FighterState kind, int condition)
    {
        var share = condition == 1 ? (StaminaData.TiredShare + StaminaData.ExhaustedShare) / 2 : StaminaData.ExhaustedShare / 2;
        var extra = condition == 1 ? StaminaData.TiredStartupExtraFrames : StaminaData.ExhaustedStartupExtraFrames;
        var startup = Moves.Get(kind).StartupFrames + extra;
        foreach (var aIsPlayer in new[] { true, false })
        {
            foreach (var contact in new[] { Start, Start + startup - 1, Start + startup })
            {
                var hit = Meet(aIsPlayer, FighterState.Jab, true, contact, Once(kind, true), bout => Target(bout, aIsPlayer).Stamina!.Set(share * StaminaData.MaxFor(5)))!;
                Assert.Equal(contact < Start + startup, hit.Strike.Counter);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AC22_1_AFlowPunchStartsPartWayThroughSoItsWindowIsShorter(bool aIsPlayer)
    {
        // Lead hook (head, out of reach), then the named cross pressed on its first Recovery tick: the cross is a flow punch and reaches Active flowSkipFrames sooner.
        var hook = Moves.Get(FighterState.LeadHook);
        var cancel = Start + hook.StartupFrames + hook.ActiveFrames;
        var startup = Moves.Get(FighterState.Cross).StartupFrames - Moves.FlowSkipFrames;
        Func<int, FighterInput> script = t => t == Start ? Sim.Press(FighterState.LeadHook) : t == cancel ? Sim.Press(FighterState.Cross, true) : default;
        foreach (var contact in new[] { cancel, cancel + startup - 1, cancel + startup })
        {
            var hit = Meet(aIsPlayer, FighterState.Jab, true, contact, script, bout => Target(bout, aIsPlayer).HeadReach = (_, _) => false)!;
            Assert.Equal(FighterState.Cross, hit.BState);
            Assert.Equal(contact < cancel + startup, hit.Strike.Counter);
        }
    }

    public static IEnumerable<object[]> DamageCases() =>
        from body in new[] { false, true } from condition in new[] { 0, 1, 2 } from aIsPlayer in new[] { true, false } select new object[] { body, condition, aIsPlayer };

    [Theory]
    [MemberData(nameof(DamageCases))]
    public void AC22_2_ACounterTakesTheOrdinaryLossTimesDamageMultAndScoresTheBonus(bool body, int condition, bool aIsPlayer)
    {
        foreach (var attack in AllPunches)
        {
            var share = condition switch { 0 => 1.0, 1 => (StaminaData.TiredShare + StaminaData.ExhaustedShare) / 2, _ => StaminaData.ExhaustedShare / 2 };
            var extra = condition switch { 0 => 0, 1 => StaminaData.TiredStartupExtraFrames, _ => StaminaData.ExhaustedStartupExtraFrames };
            var ordinary = Land(attack, body, aIsPlayer, share, extra, counter: false);
            var counter = Land(attack, body, aIsPlayer, share, extra, counter: true);
            Assert.False(ordinary.Counter);
            Assert.True(counter.Counter);
            var mult = condition switch { 0 => 1.0, 1 => StaminaData.TiredDamageMult, _ => StaminaData.ExhaustedDamageMult };
            var expected = HealthData.Health.Damage(ContactKindOf(attack), body ? PunchTarget.Body : PunchTarget.Head, 9, 3, mult);
            Assert.Equal(expected, ordinary.Lost, 9);
            Assert.Equal(ordinary.Lost * Overcommit.DamageMult, counter.Lost, 9);
            Assert.Equal(HealthData.Health.WearShare * ordinary.Lost, ordinary.Wear, 9);
            Assert.Equal(HealthData.Health.WearShare * counter.Lost, counter.Wear, 9);
            var weight = HealthData.Scoring.Weight(ContactKindOf(attack), body ? PunchTarget.Body : PunchTarget.Head);
            Assert.Equal(weight, ordinary.Points, 9);
            Assert.Equal(weight + HealthData.Scoring.CounterBonus, counter.Points, 9);
        }
    }

    private static ContactKind ContactKindOf(FighterState punch) => punch switch
    {
        FighterState.Jab => ContactKind.Jab,
        FighterState.Cross => ContactKind.Cross,
        FighterState.LeadHook => ContactKind.LeadHook,
        FighterState.RearHook => ContactKind.RearHook,
        FighterState.LeadUppercut => ContactKind.LeadUppercut,
        _ => ContactKind.RearUppercut,
    };

    /// <summary>
    /// A (power 9) lands one punch on B (chin 3), thrown in the given stamina condition. For a Counter B is in the Startup of a rear hook; else Idle. Returns the health B lost, the
    /// wear, A's points and the flag.
    /// </summary>
    private static (double Lost, double Wear, double Points, bool Counter) Land(FighterState attack, bool body, bool aIsPlayer, double share, int extraStartup, bool counter)
    {
        var bout = Bout(NearGap, NoPunish, playerPower: 9, playerChin: 3, cpuPower: 9, cpuChin: 3);
        Thrower(bout, aIsPlayer).Stamina!.Set(share * StaminaData.MaxFor(5));
        var contact = Start + 3;
        var press = contact - Moves.Get(attack).StartupFrames - extraStartup;
        var health = aIsPlayer ? bout.CpuHealth! : bout.PlayerHealth!;
        var tick = 0;
        while (tick < contact)
        {
            Step(bout, ref tick, aIsPlayer, t => t == press ? Sim.Press(attack, body) : default, counter ? Once(FighterState.RearHook, true) : _ => default);
        }

        var strike = (aIsPlayer ? bout.PlayerStrike : bout.CpuStrike)!.Value;
        return (HealthData.Health.Max - health.Current, HealthData.Health.Max - health.Max, aIsPlayer ? bout.PlayerPunchPoints : bout.CpuPunchPoints, strike.Counter);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AC22_3_InATradeTheFirstPunchToReachActiveIsTheOnlyCounter(bool aIsPlayer)
    {
        // Both start on the same tick: A's cross (Active on start + 7) beats B's rear hook (start + 8).
        var bout = Bout(NearGap, NoPunish);
        var tick = 0;
        var strikes = new List<(int Tick, bool ByA, bool Counter, HitOutcome Outcome)>();
        while (tick < 60)
        {
            Step(bout, ref tick, aIsPlayer, t => t == 1 ? Sim.Press(FighterState.Cross, true) : default, t => t == 1 ? Sim.Press(FighterState.RearHook, true) : default);
            var a = aIsPlayer ? bout.PlayerStrike : bout.CpuStrike;
            var b = aIsPlayer ? bout.CpuStrike : bout.PlayerStrike;
            if (a is { } x)
            {
                strikes.Add((tick, true, x.Counter, x.Outcome));
            }

            if (b is { } y)
            {
                strikes.Add((tick, false, y.Counter, y.Outcome));
            }
        }

        var cross = 1 + Moves.Get(FighterState.Cross).StartupFrames;
        var hook = 1 + Moves.Get(FighterState.RearHook).StartupFrames;
        Assert.Equal(new[] { (cross, true, true, HitOutcome.Landed), (hook, false, false, HitOutcome.Landed) }, strikes);
    }

    [Fact]
    public void AC22_3_WhenBothMakeContactOnTheSameTickNeitherIsACounter()
    {
        var bout = Bout(NearGap, NoPunish);
        var tick = 0;
        while (tick < 1 + Moves.Get(FighterState.Cross).StartupFrames)
        {
            Step(bout, ref tick, true, t => t == 1 ? Sim.Press(FighterState.Cross, true) : default, t => t == 1 ? Sim.Press(FighterState.LeadHook, true) : default);
        }

        Assert.False(bout.PlayerStrike!.Value.Counter);
        Assert.False(bout.CpuStrike!.Value.Counter);
        Assert.Equal(HitOutcome.Landed, bout.PlayerStrike!.Value.Outcome);
        Assert.Equal(HitOutcome.Landed, bout.CpuStrike!.Value.Outcome);
    }

    [Fact]
    public void TheCounterBannerNamesWhoLandedItAndStaysForTheContactTextTicks()
    {
        var banner = new ContactBanner(Moves.ContactTextFrames);
        banner.ShowCounter(byPlayer: true);
        Assert.Equal("Counter!", banner.Text);
        for (var tick = 1; tick < Moves.ContactTextFrames; tick++)
        {
            banner.Tick();
            Assert.True(banner.IsVisible);
        }

        banner.ShowCounter(byPlayer: false);
        Assert.Equal("CPU Counter!", banner.Text);
        for (var tick = 0; tick < Moves.ContactTextFrames; tick++)
        {
            Assert.True(banner.IsVisible);
            banner.Tick();
        }

        Assert.False(banner.IsVisible);
    }

    [Fact]
    public void WithoutTheSetupNoStrikeIsACounter()
    {
        var bout = Bout(NearGap, null);
        var tick = 0;
        var seen = 0;
        while (tick < 40)
        {
            Step(bout, ref tick, true, t => t == 1 ? Sim.Press(FighterState.Cross, true) : default, t => t == 1 ? Sim.Press(FighterState.RearHook, true) : default);
            foreach (var strike in new[] { bout.PlayerStrike, bout.CpuStrike })
            {
                if (strike is { } s)
                {
                    seen++;
                    Assert.False(s.Counter);
                }
            }
        }

        Assert.Equal(2, seen);
    }
}
