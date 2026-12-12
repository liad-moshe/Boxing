using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>QA, issue #35 stutter fix: independent checks that the faster head-reach query and the quieter brain change no answer.</summary>
public class QaStutterFixTests
{
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();

    private static double Reference(PunchContact c, ArmRest arm, StruckPose s, UpperState u, double min, double reach)
    {
        var last = min - 0.01;
        for (var cm = (int)Math.Round(min * 100); cm <= (int)Math.Round(reach * 100); cm++)
        {
            var g = cm / 100.0;
            if (c.Plan(arm, g, s, u, PunchTarget.Head).Capped)
            {
                return last;
            }

            last = g;
        }

        return reach;
    }

    private static IEnumerable<StruckPose> Poses()
    {
        yield return default;
        foreach (var dx in new[] { -0.1, 0.05 })
        {
            foreach (var dy in new[] { -0.05, 0.05 })
            {
                foreach (var tp in new[] { 0.0, 12.0 })
                {
                    yield return new StruckPose(dx, dy, tp, tp / 2);
                }
            }
        }
    }

    [Fact]
    public void HintedAndUnhintedLimitEqualTheScanForAnyHintAndTheCappedPlanIsMonotone()
    {
        var cases = 0;
        var nonDefaultLimits = new HashSet<double>();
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
                        var min = Moves.MinSeparationM;
                        var reach = Moves.Get(state).ReachM;
                        var lo = (int)Math.Round(min * 100);
                        var hi = (int)Math.Round(reach * 100);
                        foreach (var pose in Poses())
                        {
                            // Monotone: once capped, every larger gap is capped (the bisection's precondition).
                            var seenCapped = false;
                            for (var cm = lo; cm <= hi; cm++)
                            {
                                var capped = contact.Plan(arm, cm / 100.0, pose, upper, PunchTarget.Head).Capped;
                                Assert.False(seenCapped && !capped, $"non-monotone at {cm} cm");
                                seenCapped |= capped;
                            }

                            var expected = Reference(contact, arm, pose, upper, min, reach);
                            nonDefaultLimits.Add(expected);
                            Assert.Equal(expected, contact.HeadReachLimit(arm, pose, upper, min, reach));
                            var hints = new List<double> { 0, -1, 9, double.MaxValue, min, reach, reach + 0.01, min - 0.01, min - 0.02 };
                            for (var d = -3; d <= 3; d++)
                            {
                                hints.Add(expected + d * 0.01);
                            }

                            foreach (var h in hints)
                            {
                                Assert.Equal(expected, contact.HeadReachLimit(arm, pose, upper, min, reach, null, h));
                            }

                            cases++;
                        }
                    }
                }
            }
        }

        Assert.True(cases > 100, $"cases {cases}");
        Assert.True(nonDefaultLimits.Count > 1, "the cases should cover several distinct limits");
    }

    [Fact]
    public void ReachBelowMinimumSeparationAndEmptyRangesMatchTheScan()
    {
        var f = Roster.Fighters[0];
        var (arm, pivot) = PunchContactTests.Rest(f, BodySide.Left);
        var surface = BodySurface.Build(Roster.Body, f.Look, Roster.BaseHeight, Roster.BaseWidth);
        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
        var u = new UpperState(0, default);
        foreach (var (min, reach) in new[] { (0.9, 0.9), (0.5, 0.5), (0.9, 0.8), (0.3, 0.3), (0.3, 0.31) })
        {
            Assert.Equal(Reference(contact, arm, default, u, min, reach), contact.HeadReachLimit(arm, default, u, min, reach));
        }
    }

    /// <summary>A deterministic stand-in for the real head-reach query: always at most the reach, smoothly dependent on the gap.</summary>
    private static double FakeLimit(MoveSet m, FighterState move, double gap) =>
        Math.Min(m.Get(move).ReachM, m.Get(move).ReachM - 0.15 + 0.1 * Math.Sin(gap * 7) + (move == FighterState.Cross ? 0.02 : 0));

    private sealed class SeededRandom(int seed) : IRandomSource
    {
        private readonly Random _r = new(seed);
        public int Calls;
        public double Next() { Calls++; return _r.NextDouble(); }
    }

    [Fact]
    public void NewBrainMatchesTheOriginalBrainTickForTickOnRandomisedWalks()
    {
        var ai = TestData.Ai();
        for (var seed = 1; seed <= 40; seed++)
        {
            foreach (var withLimit in new[] { true, false })
            {
                Func<FighterState, double, double>? limit = withLimit ? (mv, g) => FakeLimit(Moves, mv, g) : null;
                var rn = new SeededRandom(seed);
                var ro = new SeededRandom(seed);
                var brain = new AiBrain(ai, Moves, rn, limit);
                var old = new RefAiBrain(ai, Moves, ro, limit);
                var world = new Random(seed * 31);
                var ownX = Roster.OpponentX;
                var playerX = Roster.PlayerX;
                for (var t = 0; t < 3000; t++)
                {
                    playerX += (world.NextDouble() - 0.45) * 0.03;
                    ownX += (world.NextDouble() - 0.55) * 0.03;
                    var states = new[] { FighterState.Idle, FighterState.Guarding, FighterState.Jab, FighterState.Cross, FighterState.GuardRaising };
                    var seen = new PlayerSnapshot(playerX, FighterState.Idle, MovePhase.Startup, 0, null, false);
                    var own = new OwnView(states[world.Next(states.Length)], MovePhase.Startup, 0, ownX);
                    var hit = world.NextDouble() < 0.01;
                    var a = brain.Think(seen, own, hit);
                    var b = old.Think(seen, own, hit);
                    Assert.True(a == b, $"seed {seed} tick {t}: {a} vs {b}");
                    Assert.Equal(old.State, brain.State);
                    Assert.Equal(old.Plan, brain.Plan);
                    Assert.Equal(old.PlanBody, brain.PlanBody);
                    Assert.Equal(ro.Calls, rn.Calls);
                }
            }
        }
    }

    [Fact]
    public void NewBrainAsksNoMoreOftenThanOriginalAndCoarseTickCostIsSmall()
    {
        var ai = TestData.Ai();
        long newCalls = 0, oldCalls = 0;
        var rn = new SeededRandom(7);
        var ro = new SeededRandom(7);
        var brain = new AiBrain(ai, Moves, rn, (m, g) => { newCalls++; return FakeLimit(Moves, m, g); });
        var old = new RefAiBrain(ai, Moves, ro, (m, g) => { oldCalls++; return FakeLimit(Moves, m, g); });
        var world = new Random(7);
        double x = Roster.OpponentX, px = Roster.PlayerX;
        for (var t = 0; t < 5000; t++)
        {
            px += (world.NextDouble() - 0.5) * 0.02;
            var seen = new PlayerSnapshot(px, FighterState.Idle, MovePhase.Startup, 0, null, false);
            var own = new OwnView(FighterState.Idle, MovePhase.Startup, 0, x);
            brain.Think(seen, own, false);
            old.Think(seen, own, false);
        }

        Assert.True(newCalls <= oldCalls, $"{newCalls} vs {oldCalls}");
    }

    [Fact]
    public void AFullBoutTickStaysUnderTenMsDebugWithTheRealHeadReachQueryWiredIn()
    {
        // (Debug build: one capped plan is about 2 ms, so a hinted query of two plans is about 5 ms; the old scan was 60-75 ms.) Wire the real contact-based query (the optimised one) as the brain's limit and time many ticks of a bout: a loose bound that catches a per-tick scan.
        var attacker = Roster.Fighters[0];
        var struck = Roster.Fighters[^1];
        var (arm, pivot) = PunchContactTests.Rest(attacker, BodySide.Left);
        var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
        var upper = new UpperState(0, default);
        var hints = new Dictionary<FighterState, double>();
        var queryTime = new Stopwatch();
        var queries = 0;
        double Query(FighterState m, double gap)
        {
            queries++;
            queryTime.Start();
            hints.TryGetValue(m, out var near);
            var r = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, Moves.Get(m).ReachM, null, near == 0 ? null : near);
            hints[m] = r;
            queryTime.Stop();
            return r;
        }

        var probeJab = Moves.Get(FighterState.Jab).ReachM;
        var t0 = Stopwatch.StartNew();
        var first = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, probeJab);
        var tFirst = t0.Elapsed.TotalMilliseconds;
        t0.Restart();
        var again = contact.HeadReachLimit(arm, default, upper, Moves.MinSeparationM, probeJab, null, first);
        var tHint = t0.Elapsed.TotalMilliseconds;
        t0.Restart();
        contact.Plan(arm, 0.8, default, upper, PunchTarget.Head);
        var tPlan = t0.Elapsed.TotalMilliseconds;
        var probe = $"first {first} {tFirst:0.0} ms, hinted {again} {tHint:0.0} ms, one plan {tPlan:0.0} ms (min {Moves.MinSeparationM}, reach {probeJab}); ";
        var bout = AiRig.NewBout(new SeededRandom(3), limit: Query);
        bout.Tick(default);
        var sw = Stopwatch.StartNew();
        for (var t = 0; t < 1500; t++)
        {
            bout.Tick(default);
        }

        sw.Stop();
        var perTickMs = sw.Elapsed.TotalMilliseconds / 1500;
        var baseline = AiRig.NewBout(new SeededRandom(3));
        baseline.Tick(default);
        var sw2 = Stopwatch.StartNew();
        for (var t = 0; t < 1500; t++)
        {
            baseline.Tick(default);
        }

        sw2.Stop();
        Assert.True(perTickMs < 10.0, probe + $"{perTickMs:0.000} ms per tick; queries {queries}, query time {queryTime.Elapsed.TotalMilliseconds:0} ms of {sw.Elapsed.TotalMilliseconds:0} ms; no-query bout {sw2.Elapsed.TotalMilliseconds:0} ms");
    }

    [Fact]
    public void WithoutAnAiTheBoutNeverTouchesTheHeadReachQuery()
    {
        var calls = 0;
        var bout = new Bout(TestData.Moves(), Roster.PlayerX, Roster.OpponentX, null, null, (_, _) => { calls++; return 0; });
        for (var t = 0; t < 500; t++)
        {
            bout.Tick(new FighterInput(MoveAxis: 1, JabPressed: t % 40 == 0));
        }

        Assert.Equal(0, calls);
    }
}
