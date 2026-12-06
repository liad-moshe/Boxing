using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for docs/specs/guard-open-impact-puff.md (issue #22), written independently of the developer's tests. They close two gaps the
/// developer's reduced smoke leaves: the premise that lets the AC6 sweep run the orthodox attacker only (southpaw is the exact Z-mirror), and the
/// one-two driven by PlayerFighter for the target pairings the smoke does not run (body-head), checked at the Core level (AC3, AC8 first and third bullets).
/// </summary>
public class QaGuardOpenAcceptanceTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly GuardOpenTuning Tuning = TestData.HitReaction().GuardOpen;

    [Fact]
    public void Southpaw_premise_the_left_and_right_punching_arms_are_exact_z_mirrors_for_every_fighter()
    {
        foreach (var fighter in Roster.Fighters)
        {
            var (left, leftPivot) = PunchContactTests.Rest(fighter, BodySide.Left);
            var (right, rightPivot) = PunchContactTests.Rest(fighter, BodySide.Right);
            static Vec3 M(Vec3 v) => new(v.X, v.Y, -v.Z);
            Assert.True((M(left.Shoulder) - right.Shoulder).Length < 1e-9, $"{fighter.Id}: shoulder");
            Assert.True((M(left.Elbow) - right.Elbow).Length < 1e-9, $"{fighter.Id}: elbow");
            Assert.True((M(left.Wrist) - right.Wrist).Length < 1e-9, $"{fighter.Id}: wrist");
            Assert.Equal(left.GloveRadius, right.GloveRadius, 12);
            Assert.Equal(left.GloveOffset, right.GloveOffset, 12);
            Assert.Equal(left.UpperLength, right.UpperLength, 12);
            Assert.Equal(left.ForeLength, right.ForeLength, 12);
            Assert.Equal(leftPivot, rightPivot, 12);
        }
    }

    private static (double Head, double Body) Amounts(GuardOpen g, bool landing) => g.Step(landing);

    /// <summary>
    /// A PlayerFighter-driven one-two (jab, then the cross cancelled out of the jab's recovery) with the three target pairings head-head, head-body and
    /// body-head at the closest head-landing gap and at a middle gap, stepping the guard exactly as FightController does (Open and first Step on startup tick 1).
    /// </summary>
    [Theory]
    [InlineData(false, false, 0.78)]
    [InlineData(false, true, 0.78)]
    [InlineData(true, false, 0.78)]
    [InlineData(false, false, 0.95)]
    [InlineData(false, true, 0.95)]
    [InlineData(true, false, 0.95)]
    [InlineData(true, true, 0.95)]
    public void One_two_keeps_the_guard_open_between_the_hits_never_exceeds_one_and_closes_once(bool jabBody, bool crossBody, double gap)
    {
        var guard = new GuardOpen(Tuning);
        var fighter = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var opens = 0;
        var crossStarted = false;
        var crossStartTick = -1;
        var jabFullTick = -1;
        var contactTicks = new List<int>();
        var zeroAfterEnd = -1;
        var endTick = -1;
        var openedBetween = true;

        for (var tick = 1; tick <= 200; tick++)
        {
            var cancel = !crossStarted && fighter.State == FighterState.Jab && fighter.Phase == MovePhase.Recovery && fighter.PhaseFrame == 2;
            FighterInput input = tick == 1
                ? new FighterInput(JabPressed: true, BodyHeld: jabBody)
                : cancel ? new FighterInput(CrossPressed: true, BodyHeld: crossBody) : new FighterInput(BodyHeld: false);
            fighter.Tick(input);
            if (cancel)
            {
                crossStarted = true;
                crossStartTick = tick;
            }

            var punch = fighter.State is FighterState.Jab or FighterState.Cross;
            var landing = punch && fighter.PunchWillLand;
            if (landing && fighter.Phase == MovePhase.Startup && fighter.PhaseFrame == 1)
            {
                guard.Open(fighter.State == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, fighter.Target!.Value.Part());
                opens++;
            }

            var (head, body) = Amounts(guard, landing);
            Assert.InRange(head, 0, 1);
            Assert.InRange(body, 0, 1);
            Assert.True(head + body <= 1 + 1e-9, $"tick {tick}: sum {head + body}");
            if (fighter.Contact != ContactKind.None)
            {
                contactTicks.Add(tick);
                // The struck part's channel is fully open on the contact tick of every landing punch.
                var expectBody = fighter.State == FighterState.Jab ? jabBody : crossBody;
                Assert.Equal(1.0, expectBody ? body : head, 9);
            }

            if (jabFullTick < 0 && fighter.State == FighterState.Jab && Math.Max(head, body) >= 1 - 1e-9)
            {
                jabFullTick = tick;
            }

            // Equal targets: between the jab's fully open tick and the cross's contact tick the open amount never drops.
            if (jabBody == crossBody && jabFullTick > 0 && contactTicks.Count < 2 && tick >= jabFullTick && punch)
            {
                openedBetween &= (jabBody ? body : head) >= 1 - 1e-9;
            }

            if (endTick < 0 && crossStarted && fighter.State == FighterState.Idle)
            {
                endTick = tick;
            }

            if (endTick > 0 && zeroAfterEnd < 0 && head == 0 && body == 0)
            {
                zeroAfterEnd = tick;
            }
        }

        Assert.Equal(2, opens);
        Assert.Equal(2, contactTicks.Count);
        Assert.True(crossStartTick > 0);
        Assert.True(openedBetween, "the guard closed between the two hits");
        Assert.True(endTick > 0 && zeroAfterEnd > endTick, "the guard did not close after the punch");

        // It closes once: after the first return to 0 it never opens again.
        Assert.Equal(0.0, guard.HeadOpen);
        Assert.Equal(0.0, guard.BodyOpen);
        Assert.True(zeroAfterEnd - endTick <= Tuning.Cross.HoldFrames + Tuning.Cross.ReturnFrames + 1, "the guard took longer to close than hold + return after the last punch");
    }
}
