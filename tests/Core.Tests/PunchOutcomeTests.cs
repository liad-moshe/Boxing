using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC12 of docs/specs/ai-opponent.md: the outcome table, for every punch and defender state.</summary>
public class PunchOutcomeTests
{
    private const int DefenderPressTick = 10;

    private static FighterInput Press(FighterState punch, bool body) => punch switch
    {
        FighterState.Jab => new FighterInput(JabPressed: true, BodyHeld: body),
        FighterState.Cross => new FighterInput(CrossPressed: true, BodyHeld: body),
        FighterState.LeadHook => new FighterInput(LeadHookPressed: true, BodyHeld: body),
        FighterState.RearHook => new FighterInput(RearHookPressed: true, BodyHeld: body),
        FighterState.LeadUppercut => new FighterInput(LeadUppercutPressed: true, BodyHeld: body),
        _ => new FighterInput(RearUppercutPressed: true, BodyHeld: body),
    };

    /// <summary>Runs both fighters in lockstep to the attacker's first Active tick; the defender's input comes from <paramref name="defender"/> (tick number to input).</summary>
    private static (PunchOutcome Outcome, PlayerFighter Attacker, PlayerFighter Defender) Run(MoveSet m, FighterState punch, bool body, double gap, int firstActiveTick, Func<int, FighterInput> defender, bool headShortMiss = false)
    {
        var attacker = new PlayerFighter(m, 0.0, gap);
        if (headShortMiss)
        {
            attacker.HeadReach = (_, _) => false;
        }

        var other = new PlayerFighter(m, gap, gap + 5);
        var press = firstActiveTick - m.Get(punch).StartupFrames;
        for (var t = 1; t <= firstActiveTick; t++)
        {
            attacker.Tick(t == press ? Press(punch, body) : default);
            other.Tick(defender(t));
        }

        Assert.True(PunchOutcomes.IsFirstActiveTick(attacker));
        return (PunchOutcomes.Resolve(attacker, other), attacker, other);
    }

    public static TheoryData<FighterState> Punches() => new()
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    [Theory]
    [MemberData(nameof(Punches))]
    public void TableForEveryPunchTargetAndDefender(FighterState punch)
    {
        var m = TestData.Moves();
        var a = DefenderPressTick + 12;
        var gap = m.Get(punch).ReachM - 0.05;
        var straight = punch is FighterState.Jab or FighterState.Cross;
        foreach (var body in new[] { false, true })
        {
            var slipHead = straight && !body;

            // Idle: Landed.
            Assert.Equal(PunchOutcome.Landed, Run(m, punch, body, gap, a, _ => default).Outcome);

            // Guarding blocks; GuardRaising (guard pressed on the very tick) blocks nothing.
            var guarding = Run(m, punch, body, gap, a, _ => new FighterInput(GuardHeld: true));
            Assert.True(guarding.Defender.IsBlocking);
            Assert.Equal(PunchOutcome.Blocked, guarding.Outcome);
            var raising = Run(m, punch, body, gap, a, t => new FighterInput(GuardHeld: t >= a));
            Assert.Equal(FighterState.GuardRaising, raising.Defender.State);
            Assert.Equal(PunchOutcome.Landed, raising.Outcome);

            // A slip: only Active evades (Startup and Recovery do not), and only a straight to the head is Slipped.
            foreach (var (k, evading) in new[] { (0, false), (10, true), (25, false) })
            {
                var slipTick = a - k;
                var slip = Run(m, punch, body, gap, a, t => t == slipTick ? new FighterInput(SlipLeftPressed: true) : default);
                Assert.Equal(evading, slip.Defender.IsEvading);
                Assert.Equal(evading && slipHead ? PunchOutcome.Slipped : PunchOutcome.Landed, slip.Outcome);
            }

            // The defender in its own punch, thrown out of guard: not blocking, so Landed.
            var counter = Run(m, punch, body, gap, a, t => t == a - 2 ? new FighterInput(JabPressed: true) : new FighterInput(GuardHeld: true));
            Assert.Equal(FighterState.Jab, counter.Defender.State);
            Assert.Equal(PunchOutcome.Landed, counter.Outcome);

            // Out of reach: Missed whatever the defender does; a short head miss is Missed, the same punch to the body is not.
            Assert.Equal(PunchOutcome.Missed, Run(m, punch, body, m.Get(punch).ReachM + 0.05, a, _ => new FighterInput(GuardHeld: true)).Outcome);
            var shortMiss = Run(m, punch, body, gap, a, _ => default, headShortMiss: true);
            Assert.Equal(body ? PunchOutcome.Landed : PunchOutcome.Missed, shortMiss.Outcome);
        }
    }

    [Fact]
    public void ReadsOnlyFlagsSoEitherFighterCanAttack()
    {
        // The table reads only the two fighters' flags, so the CPU (a fighter in negated coordinates) gets the same answer (the Bout tests run it both ways).
        var m = TestData.Moves();
        var attacker = new PlayerFighter(m, -1.0, 0.0);
        var defender = new PlayerFighter(m, 0.0, 5.0);
        for (var t = 1; t <= m.Get(FighterState.Jab).StartupFrames + 1; t++)
        {
            attacker.Tick(t == 1 ? new FighterInput(JabPressed: true) : default);
            defender.Tick(new FighterInput(GuardHeld: true));
        }

        Assert.Equal(PunchOutcome.Blocked, PunchOutcomes.Resolve(attacker, defender));
    }
}
