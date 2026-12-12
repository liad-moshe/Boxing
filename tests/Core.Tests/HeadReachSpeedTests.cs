using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 playtest fix (stutter): the head-reach limit is cheap enough to ask every tick, and the CPU brain does not ask when it does not need to.</summary>
public class HeadReachSpeedTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();

    /// <summary>The original definition: scan from minSeparation upward in 0.01 m steps to the first capped Head plan.</summary>
    private static double Scan(PunchContact contact, ArmRest arm, StruckPose struck, UpperState upper, double minSeparationM, double reachM)
    {
        var last = minSeparationM - 0.01;
        for (var cm = (int)Math.Round(minSeparationM * 100); cm <= (int)Math.Round(reachM * 100); cm++)
        {
            var gap = cm / 100.0;
            if (contact.Plan(arm, gap, struck, upper, PunchTarget.Head).Capped)
            {
                return last;
            }

            last = gap;
        }

        return reachM;
    }

    private static List<StruckPose> Poses()
    {
        var reaction = new HitReaction(Tuning.Reaction);
        var poses = new List<StruckPose> { default };
        foreach (var kind in new[] { ContactKind.Jab, ContactKind.Cross })
        {
            reaction.Register(kind, StruckPart.Head, BodySide.Left, 1);
            for (var i = 0; i < 12; i++)
            {
                var r = reaction.Step();
                poses.Add(new StruckPose(-r.RockBackH * Roster.BaseHeight, 0, r.TorsoPitchDeg, r.HeadPitchDeg));
            }
        }

        foreach (var dx in new[] { -0.05 })
        {
            foreach (var dy in new[] { -0.02, 0.0, 0.02 })
            {
                poses.Add(new StruckPose(dx, dy, 0, 0));
            }
        }

        return poses;
    }

    [Fact]
    public void BisectedLimitEqualsTheScanForEveryPairPoseAndStance()
    {
        var checkedCases = 0;
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                foreach (var state in new[] { FighterState.Jab, FighterState.Cross })
                {
                    foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                    {
                        var (arm, pivot) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(state, stance));
                        var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
                        var upper = new UpperState(state == FighterState.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);
                        var reach = Moves.Get(state).ReachM;
                        foreach (var pose in Poses())
                        {
                            var expected = Scan(contact, arm, pose, upper, Moves.MinSeparationM, reach);
                            Assert.Equal(expected, contact.HeadReachLimit(arm, pose, upper, Moves.MinSeparationM, reach));

                            // A hint (right, a little off, or silly) never changes the answer.
                            foreach (var hint in new[] { expected, expected + 0.01, 9.0 })
                            {
                                Assert.Equal(expected, contact.HeadReachLimit(arm, pose, upper, Moves.MinSeparationM, reach, null, hint));
                            }

                            checkedCases++;
                        }
                    }
                }
            }
        }

        Assert.True(checkedCases > 100);
    }

    [Fact]
    public void ALimitConfirmedByLastTicksAnswerIsAtLeastThreeTimesFasterThanTheScan()
    {
        var attacker = Roster.Fighters[0];
        var struck = Roster.Fighters[^1];
        var (arm, pivot) = PunchContactTests.Rest(attacker, StanceRules.PunchSide(FighterState.Jab, Stance.Orthodox));
        var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
        var upper = new UpperState(0, default);
        var reach = Moves.Get(FighterState.Jab).ReachM;
        contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, reach);
        Scan(contact, arm, default, upper, Moves.MinSeparationM, reach);

        var near = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, reach);
        var fast = Stopwatch.StartNew();
        for (var i = 0; i < 20; i++)
        {
            near = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, reach, null, near);
        }

        fast.Stop();
        var slow = Stopwatch.StartNew();
        for (var i = 0; i < 20; i++)
        {
            Scan(contact, arm, default, upper, Moves.MinSeparationM, reach);
        }

        slow.Stop();
        Assert.True(fast.Elapsed * 3 < slow.Elapsed, $"limit {fast.Elapsed.TotalMilliseconds:0.0} ms vs scan {slow.Elapsed.TotalMilliseconds:0.0} ms");
    }

    [Fact]
    public void TheBrainAsksTheHeadReachQueryAtMostOncePerTickAndNeverWhileFarOutOfReach()
    {
        var calls = 0;
        var moves = TestData.Moves();
        var farOnly = true;
        var bout = AiRig.NewBout(new ScriptedRandom(AiRig.Cross, AiRig.Head, AiRig.Low, AiRig.Low, AiRig.Low), limit: (move, _) => { calls++; return moves.Get(move).ReachM; });
        var ai = TestData.Ai();
        var farGap = moves.Get(FighterState.Cross).ReachM - ai.InsideReachM + ai.RangeSlackM + 0.001;
        for (var t = 1; t <= 400; t++)
        {
            var before = calls;
            var gapBefore = bout.OpponentWorldX - bout.Player.X;
            bout.Tick(default);
            Assert.True(calls - before <= 1, $"tick {t}: {calls - before} head-reach queries");
            if (gapBefore > farGap + 0.2 && calls > before)
            {
                farOnly = false;
            }
        }

        Assert.True(farOnly, "the brain asked the head-reach query while the gap was far beyond reach");
        Assert.True(calls > 0, "the brain never asked the head-reach query");
    }
}
