using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// Issue #35 step 2: hit outcome for both boxers (docs/specs/ai-opponent.md Part H, AC23 to AC25). Every number comes from the shipped data files; the expected
/// outcomes are written from the spec text (H1 to H3), not from <see cref="HitRules"/>.
/// </summary>
public class DefenceRulesTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.AiNoDefence();
    private static readonly FighterRoster Roster = TestData.Roster();

    private static readonly (ContactKind Kind, FighterState State)[] Punches =
    [
        (ContactKind.Jab, FighterState.Jab),
        (ContactKind.Cross, FighterState.Cross),
        (ContactKind.LeadHook, FighterState.LeadHook),
        (ContactKind.RearHook, FighterState.RearHook),
        (ContactKind.LeadUppercut, FighterState.LeadUppercut),
        (ContactKind.RearUppercut, FighterState.RearUppercut),
    ];

    /// <summary>A gap inside every punch's reach (and above the minimum separation), so every attacker's punch reaches.</summary>
    private static readonly double Gap = Punches.Min(p => Moves.Get(p.State).ReachM) - 0.01;

    private const int AttackTick = 30;

    private static FighterInput PressOf(ContactKind kind, bool body) => new(
        JabPressed: kind == ContactKind.Jab,
        CrossPressed: kind == ContactKind.Cross,
        LeadHookPressed: kind == ContactKind.LeadHook,
        RearHookPressed: kind == ContactKind.RearHook,
        LeadUppercutPressed: kind == ContactKind.LeadUppercut,
        RearUppercutPressed: kind == ContactKind.RearUppercut,
        BodyHeld: body);

    private static Bout NewBout(AiTuning? ai = null, double? gap = null)
    {
        var g = gap ?? Gap;
        return new Bout(Moves, ai ?? Ai with { AttackChance = 0 }, -g / 2, g / 2);
    }

    // ---------------------------------------------------------------- AC23: the table

    /// <summary>One defender state at the contact tick and how to get a fighter there (a press or a hold starting on tick p).</summary>
    private sealed record Defender(string Name, FighterState State, MovePhase Phase, Func<int, int, FighterInput> Script)
    {
        public override string ToString() => Name;
    }

    private static readonly Defender[] Defenders =
    [
        new("Idle", FighterState.Idle, MovePhase.None, (_, _) => default),
        new("GuardRaising", FighterState.GuardRaising, MovePhase.None, (t, p) => new FighterInput(GuardHeld: t >= p)),
        new("Guarding", FighterState.Guarding, MovePhase.None, (t, p) => new FighterInput(GuardHeld: t >= p)),
        new("SlipLeft Startup", FighterState.SlipLeft, MovePhase.Startup, (t, p) => new FighterInput(SlipLeftPressed: t == p)),
        new("SlipLeft Active", FighterState.SlipLeft, MovePhase.Active, (t, p) => new FighterInput(SlipLeftPressed: t == p)),
        new("SlipLeft Recovery", FighterState.SlipLeft, MovePhase.Recovery, (t, p) => new FighterInput(SlipLeftPressed: t == p)),
        new("SlipRight Startup", FighterState.SlipRight, MovePhase.Startup, (t, p) => new FighterInput(SlipRightPressed: t == p)),
        new("SlipRight Active", FighterState.SlipRight, MovePhase.Active, (t, p) => new FighterInput(SlipRightPressed: t == p)),
        new("SlipRight Recovery", FighterState.SlipRight, MovePhase.Recovery, (t, p) => new FighterInput(SlipRightPressed: t == p)),
        new("Jab Startup (a punch)", FighterState.Jab, MovePhase.Startup, (t, p) => new FighterInput(JabPressed: t == p)),
        new("Cross Active (a punch)", FighterState.Cross, MovePhase.Active, (t, p) => new FighterInput(CrossPressed: t == p)),
    ];

    public static IEnumerable<object[]> DefenderRows => Defenders.Select(d => new object[] { d.Name });

    /// <summary>The input source that puts a lone fighter in the wanted state on tick <paramref name="contactTick"/> (the press or hold starts on the tick found by a dry run).</summary>
    private static Func<int, FighterInput> Reach(Defender defender, int contactTick)
    {
        if (defender.State == FighterState.Idle)
        {
            return _ => default;
        }

        for (var p = 1; p <= contactTick; p++)
        {
            var lone = new PlayerFighter(Moves, 0, 5);
            for (var t = 1; t <= contactTick; t++)
            {
                lone.Tick(defender.Script(t, p));
            }

            if (lone.State == defender.State && lone.Phase == defender.Phase)
            {
                return t => defender.Script(t, p);
            }
        }

        throw new InvalidOperationException($"cannot reach {defender.Name} on tick {contactTick}");
    }

    /// <summary>The outcome of the one punch the attacker throws on <see cref="AttackTick"/> against the defender, and the tick it made contact.</summary>
    private static (Strike Strike, int Tick) Resolve(bool playerAttacks, ContactKind kind, bool body, Defender defender)
    {
        var state = Punches.First(p => p.Kind == kind).State;
        var contactTick = AttackTick + Moves.Get(state).StartupFrames;
        var defence = Reach(defender, contactTick);
        FighterInput Attack(int t) => t == AttackTick ? PressOf(kind, body) : default;

        var bout = NewBout();
        bout.CpuInputOverride = view => playerAttacks ? defence(view.Tick) : Attack(view.Tick);
        Strike? found = null;
        var foundTick = 0;
        for (var t = 1; t <= contactTick + 10; t++)
        {
            bout.Tick(playerAttacks ? Attack(t) : defence(t));
            if ((playerAttacks ? bout.PlayerStrike : bout.CpuStrike) is { } strike)
            {
                Assert.Null(found);
                found = strike;
                foundTick = t;
            }
        }

        Assert.NotNull(found);
        Assert.Equal(contactTick, foundTick);
        return (found.Value, foundTick);
    }

    private static HitOutcome Expected(ContactKind kind, bool body, Defender defender)
    {
        var head = !body;
        if (defender.State == FighterState.Guarding && head)
        {
            return HitOutcome.Blocked;
        }

        var slipActive = defender.State is FighterState.SlipLeft or FighterState.SlipRight && defender.Phase == MovePhase.Active;
        return slipActive && kind is ContactKind.Jab or ContactKind.Cross && head ? HitOutcome.Slipped : HitOutcome.Landed;
    }

    [Theory]
    [MemberData(nameof(DefenderRows))]
    public void AC23_EveryKindAndTargetAgainstEveryDefenderStateGivesTheOutcomeOfH1ToH3ForBothAttackers(string defenderName)
    {
        var defender = Defenders.First(d => d.Name == defenderName);
        var cases = 0;
        foreach (var playerAttacks in new[] { true, false })
        {
            foreach (var (kind, _) in Punches)
            {
                foreach (var body in new[] { false, true })
                {
                    var (strike, _) = Resolve(playerAttacks, kind, body, defender);
                    var who = playerAttacks ? "player" : "CPU";
                    Assert.True(
                        strike.Kind == kind && strike.Target == (body ? PunchTarget.Body : PunchTarget.Head),
                        $"{who} {kind} body={body}: the strike carried {strike.Kind} {strike.Target}");
                    Assert.True(
                        Expected(kind, body, defender) == strike.Outcome,
                        $"{who} {kind} body={body} vs {defender.Name}: expected {Expected(kind, body, defender)}, got {strike.Outcome}");
                    cases++;
                }
            }
        }

        Assert.Equal(2 * Punches.Length * 2, cases);
    }

    [Fact]
    public void AC23_TheTableCoversEveryOutcomeAtLeastOnce()
    {
        var seen = new HashSet<HitOutcome>();
        foreach (var defender in Defenders)
        {
            foreach (var (kind, _) in Punches)
            {
                seen.Add(Expected(kind, false, defender));
                seen.Add(Expected(kind, true, defender));
            }
        }

        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void HitRulesDecideH1ToH3OnTheDefendersFlags()
    {
        foreach (var (kind, _) in Punches)
        {
            foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
            {
                Assert.Equal(target == PunchTarget.Head ? HitOutcome.Blocked : HitOutcome.Landed, HitRules.Decide(kind, target, blocking: true, evading: false));
                var evaded = target == PunchTarget.Head && kind is ContactKind.Jab or ContactKind.Cross;
                Assert.Equal(evaded ? HitOutcome.Slipped : HitOutcome.Landed, HitRules.Decide(kind, target, blocking: false, evading: true));
                Assert.Equal(HitOutcome.Landed, HitRules.Decide(kind, target, blocking: false, evading: false));
            }
        }
    }

    // ---------------------------------------------------------------- AC24: the CPU's One-Two, slips, a body jab

    private static Bout CpuThrows(string plan) => NewBout(Ai with { AttackChance = 1, Plans = Ai.Plans.Where(p => p.Name == plan).ToList() }, Ai.EngageGapM);

    /// <summary>Runs a bout (the real brain) with the player's input per tick until the brain is in Recover after a plan; returns the CPU strikes in order, with their ticks.</summary>
    private static List<(Strike Strike, int Tick)> CpuStrikes(Bout bout, Func<int, FighterInput> player)
    {
        var strikes = new List<(Strike, int)>();
        var attacked = false;
        for (var t = 1; t < 1200 && !(attacked && bout.Brain.State == AiState.Recover); t++)
        {
            bout.Tick(player(t));
            attacked |= bout.Brain.State == AiState.Attack;
            if (bout.CpuStrike is { } strike)
            {
                strikes.Add((strike, t));
            }
        }

        Assert.True(attacked);
        return strikes;
    }

    [Fact]
    public void AC24_ACpuOneTwoToTheHeadAgainstAHeldGuardIsBlockedTwiceAndNeverLands()
    {
        var bout = CpuThrows("One-Two");
        var landed = 0;
        var strikes = new List<(Strike Strike, int Tick)>();
        var attacked = false;
        for (var t = 1; t < 1200 && !(attacked && bout.Brain.State == AiState.Recover); t++)
        {
            bout.Tick(new FighterInput(GuardHeld: true));
            attacked |= bout.Brain.State == AiState.Attack;
            landed += bout.CpuHit is null ? 0 : 1;
            if (bout.CpuStrike is { } strike)
            {
                strikes.Add((strike, t));
                Assert.Equal(FighterState.Guarding, bout.Player.State);
            }
        }

        Assert.Equal(0, landed);
        Assert.Equal(
            [new Strike(ContactKind.Jab, PunchTarget.Head, HitOutcome.Blocked), new Strike(ContactKind.Cross, PunchTarget.Head, HitOutcome.Blocked)],
            strikes.Select(s => s.Strike).ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AC24_ASlipWhoseActiveWindowCoversTheCpuJabContactTickIsSlippedAndOneTickOutsideItLands(bool left)
    {
        // The CPU's tick sequence does not depend on a player who only slips, so a first run finds the jab's contact tick.
        var probe = CpuStrikes(CpuThrows("Jab"), _ => default).Single();
        var contact = probe.Tick;
        var slip = Moves.Get(left ? FighterState.SlipLeft : FighterState.SlipRight);
        Assert.Equal(HitOutcome.Landed, probe.Strike.Outcome);

        // Pressing on tick p puts the slip's Active frame 1 on tick p + startupFrames and its last Active frame on p + startupFrames + activeFrames - 1.
        var firstActive = contact - slip.StartupFrames;
        var lastActive = contact - slip.StartupFrames - slip.ActiveFrames + 1;
        foreach (var (press, expected) in new[]
        {
            (firstActive, HitOutcome.Slipped),
            (lastActive, HitOutcome.Slipped),
            (firstActive + 1, HitOutcome.Landed),
            (lastActive - 1, HitOutcome.Landed),
        })
        {
            var strike = CpuStrikes(CpuThrows("Jab"), t => t == press ? new FighterInput(SlipLeftPressed: left, SlipRightPressed: !left) : default).Single();
            Assert.Equal(contact, strike.Tick);
            Assert.True(expected == strike.Strike.Outcome, $"slip pressed on tick {press} (contact {contact}): expected {expected}, got {strike.Strike.Outcome}");
        }
    }

    [Fact]
    public void AC24_ACpuBodyJabAgainstAHeldGuardLands()
    {
        var bout = CpuThrows("Body Jab");
        var strikes = CpuStrikes(bout, _ => new FighterInput(GuardHeld: true));
        var strike = Assert.Single(strikes).Strike;
        Assert.Equal(new Strike(ContactKind.Jab, PunchTarget.Body, HitOutcome.Landed), strike);
    }

    [Fact]
    public void AC24_AScriptedGuardingCpuBlocksThePlayersHeadJab()
    {
        var bout = NewBout();
        bout.CpuInputOverride = _ => new FighterInput(GuardHeld: true);
        var strikes = new List<Strike>();
        for (var t = 1; t < 80; t++)
        {
            bout.Tick(t == AttackTick ? new FighterInput(JabPressed: true) : default);
            if (bout.PlayerStrike is { } strike)
            {
                strikes.Add(strike);
                Assert.Equal(FighterState.Guarding, bout.Cpu.State);
                Assert.Null(bout.CpuStrike);
            }
        }

        Assert.Equal([new Strike(ContactKind.Jab, PunchTarget.Head, HitOutcome.Blocked)], strikes);
    }

    // ---------------------------------------------------------------- A3 / A5: only a Landed punch counts as "landed on the CPU"

    private static Bout Stalking(bool guard)
    {
        var bout = NewBout(Ai with { AttackChance = 0 }, Ai.EngageGapM);
        if (guard)
        {
            bout.CpuInputOverride = _ => new FighterInput(GuardHeld: true);
        }

        for (var t = 1; t < Ai.StartDelayFrames + 200 && bout.Brain.State != AiState.Stalk; t++)
        {
            bout.Tick(default);
        }

        Assert.Equal(AiState.Stalk, bout.Brain.State);
        for (var i = 0; i < 12; i++)
        {
            bout.Tick(default);
        }

        return bout;
    }

    [Theory]
    [InlineData(true, AiState.Stalk)]
    [InlineData(false, AiState.Recover)]
    public void A3A5_OnlyALandedPlayerPunchSendsAStalkingBrainToRecover(bool cpuGuards, AiState expectedAfter)
    {
        var bout = Stalking(cpuGuards);
        bout.Tick(new FighterInput(JabPressed: true));
        var contactTick = 0;
        for (var i = 0; i < 20 && bout.PlayerStrike is null; i++)
        {
            bout.Tick(default);
            contactTick++;
        }

        Assert.NotNull(bout.PlayerStrike);
        Assert.Equal(cpuGuards ? HitOutcome.Blocked : HitOutcome.Landed, bout.PlayerStrike.Value.Outcome);
        bout.Tick(default);
        Assert.Equal(expectedAfter, bout.Brain.State);
        Assert.True(contactTick > 0);
    }

    // ---------------------------------------------------------------- AC25: a CPU that never defends

    [Fact]
    public void AC25_WithACpuThatNeverGuardsOrSlipsEveryPlayerContactIsLandedAndACpuHitIsEveryCpuStrikeTheDefenderDidNotStop()
    {
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX);
        var seed = 12345u;
        var current = default(FighterInput);
        var playerContacts = 0;
        var cpuStrikes = 0;
        var blockedOrSlipped = 0;
        for (var t = 1; t <= 10800; t++)
        {
            if (t % 15 == 1)
            {
                seed = (seed * 1664525u) + 1013904223u;
                var pick = (int)((seed >> 16) % 11);
                current = pick switch
                {
                    0 => new FighterInput(MoveAxis: 1),
                    1 => new FighterInput(MoveAxis: -1),
                    2 => new FighterInput(JabPressed: true),
                    3 => new FighterInput(CrossPressed: true),
                    4 => new FighterInput(LeadHookPressed: true, BodyHeld: true),
                    5 => new FighterInput(RearUppercutPressed: true),
                    6 => new FighterInput(GuardHeld: true),
                    7 => new FighterInput(SlipLeftPressed: true),
                    8 => new FighterInput(SlipRightPressed: true),
                    9 => new FighterInput(JabPressed: true, BodyHeld: true),
                    _ => default,
                };
            }

            // A press is one tick, a hold lasts the segment.
            var input = t % 15 == 1 ? current : current with { JabPressed = false, CrossPressed = false, LeadHookPressed = false, RearHookPressed = false, LeadUppercutPressed = false, RearUppercutPressed = false, SlipLeftPressed = false, SlipRightPressed = false };
            bout.Tick(input);
            Assert.Equal(bout.Player.Contact != ContactKind.None, bout.PlayerStrike is not null);
            if (bout.PlayerStrike is { } player)
            {
                playerContacts++;
                Assert.Equal(HitOutcome.Landed, player.Outcome);
            }

            Assert.Equal(bout.Cpu.Contact != ContactKind.None, bout.CpuStrike is not null);
            if (bout.CpuStrike is { } cpu)
            {
                cpuStrikes++;
                blockedOrSlipped += cpu.Outcome == HitOutcome.Landed ? 0 : 1;
                Assert.Equal(cpu.Outcome == HitOutcome.Landed, bout.CpuHit is not null);
            }
            else
            {
                Assert.Null(bout.CpuHit);
            }
        }

        Assert.True(playerContacts > 0, "the script never landed a punch");
        Assert.True(cpuStrikes > 0, "the CPU never threw a punch that reached");
        Assert.True(blockedOrSlipped > 0, "the script never defended a CPU punch");
    }

    // ---------------------------------------------------------------- texts

    [Fact]
    public void TheBannerTextsFollowTheOutcome()
    {
        var contact = new ContactBanner(Moves.ContactTextFrames);
        contact.Show(ContactKind.Jab, HitOutcome.Blocked);
        Assert.Equal("Blocked: Jab", contact.Text);
        contact.Show(ContactKind.Cross, HitOutcome.Slipped);
        Assert.Equal("Slipped: Cross", contact.Text);
        contact.Show(ContactKind.LeadHook, HitOutcome.Landed);
        Assert.Equal("Contact: Lead Hook", contact.Text);
        contact.Show(ContactKind.Jab);
        Assert.Equal("Contact: Jab", contact.Text);

        var taken = new ContactBanner(Moves.ContactTextFrames);
        taken.ShowHitTaken(ContactKind.Jab, HitOutcome.Blocked);
        Assert.Equal("You blocked: Jab", taken.Text);
        taken.ShowHitTaken(ContactKind.Cross, HitOutcome.Slipped);
        Assert.Equal("You slipped: Cross", taken.Text);
        taken.ShowHitTaken(ContactKind.Cross, HitOutcome.Landed);
        Assert.Equal("Hit by CPU: Cross", taken.Text);
        taken.ShowHitTaken(ContactKind.Jab);
        Assert.Equal("Hit by CPU: Jab", taken.Text);

        for (var i = 0; i < Moves.ContactTextFrames - 1; i++)
        {
            taken.Tick();
            Assert.True(taken.IsVisible);
        }

        taken.Tick();
        Assert.False(taken.IsVisible);
    }
}
