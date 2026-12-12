using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;
using static Boxing.Core.Tests.AiRig;

namespace Boxing.Core.Tests;

/// <summary>Independent QA acceptance tests for step 1 of docs/specs/ai-opponent.md (issue #35).</summary>
public class QaAiOpponentTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.Ai();
    private readonly ITestOutputHelper _output;

    public QaAiOpponentTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // ---------- AC1: data validation ----------

    private static void AssertBad(Action<JsonNode> edit, string key)
    {
        var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(TestData.AiEdited(edit)));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("start")]
    [InlineData("perception")]
    [InlineData("approach")]
    [InlineData("measure")]
    [InlineData("attack")]
    [InlineData("recover")]
    [InlineData("defend")]
    [InlineData("feedback")]
    public void AMissingBlockThrowsNamingTheBlock(string block) =>
        AssertBad(r => r.AsObject().Remove(block), block);

    [Fact]
    public void ANonNumberAndANonObjectBlockThrow()
    {
        AssertBad(r => r["measure"]!["minFrames"] = "30", "measure.minFrames");
        AssertBad(r => r["attack"] = 5, "attack.");
        AssertBad(r => r["recover"]!["guardFrames"] = null, "recover.guardFrames");
    }

    [Fact]
    public void FractionalFrameCountsAreRejectedEverywhere()
    {
        foreach (var (block, key) in new[] { ("start", "idleFrames"), ("perception", "delayFrames"), ("measure", "minFrames"), ("measure", "maxFrames"), ("measure", "tellFrames"),
                     ("recover", "backOffMinFrames"), ("recover", "backOffMaxFrames"), ("recover", "pauseMinFrames"), ("recover", "pauseMaxFrames"), ("recover", "guardFrames"),
                     ("defend", "guardHoldFrames"), ("feedback", "cpuTextFrames") })
        {
            var current = TestData.AiEdited(_ => { });
            var value = JsonNode.Parse(current)![block]![key]!.GetValue<double>();
            AssertBad(r => r[block]![key] = value + 0.5, $"{block}.{key}");
        }
    }

    [Fact]
    public void MinAboveMaxAndTellAboveMinAreRejected()
    {
        AssertBad(r => r["measure"]!["minFrames"] = 80, "measure.maxFrames");
        AssertBad(r => r["recover"]!["backOffMinFrames"] = 50, "recover.backOffMaxFrames");
        AssertBad(r => r["recover"]!["pauseMinFrames"] = 60, "recover.pauseMaxFrames");
        AssertBad(r => r["measure"]!["tellFrames"] = Ai.MeasureMinFrames + 1, "measure.tellFrames");
        AssertBad(r => r["recover"]!["guardFrames"] = Ai.PauseMinFrames + 1, "recover.guardFrames");
    }

    [Fact]
    public void ChancesWeightsAndDistancesOutsideTheirRangeAreRejected()
    {
        AssertBad(r => r["measure"]!["guardChance"] = -0.01, "measure.guardChance");
        AssertBad(r => r["defend"]!["guardChance"] = 0.9, "defend");
        AssertBad(r => r["attack"]!["oneTwoWeight"] = -0.5, "attack.oneTwoWeight");
        AssertBad(r => r["approach"]!["insideReachM"] = -0.01, "approach.insideReachM");
        AssertBad(r => r["approach"]!["rangeSlackM"] = 0.41, "approach.rangeSlackM");
        AssertBad(r => r["defend"]!["maxGapOverReachM"] = -0.1, "defend.maxGapOverReachM");
    }

    [Fact]
    public void RangeEndpointsAreAccepted()
    {
        var text = TestData.AiEdited(r =>
        {
            r["start"]!["idleFrames"] = 0;
            r["perception"]!["delayFrames"] = 30;
            r["approach"]!["insideReachM"] = 0.30;
            r["approach"]!["rangeSlackM"] = 0.05;
            r["measure"]!["minFrames"] = 15;
            r["measure"]!["maxFrames"] = 15;
            r["measure"]!["tellFrames"] = 15;
            r["attack"]!["jabWeight"] = 0;
            r["attack"]!["crossWeight"] = 0;
            r["attack"]!["oneTwoWeight"] = 10;
            r["attack"]!["bodyChance"] = 0.6;
            r["recover"]!["backOffMinFrames"] = 0;
            r["recover"]!["backOffMaxFrames"] = 0;
            r["recover"]!["pauseMinFrames"] = 10;
            r["recover"]!["pauseMaxFrames"] = 10;
            r["recover"]!["guardFrames"] = 10;
        });
        var t = AiTuning.Parse(text);
        Assert.Equal((0, 30, 15, 15, 15), (t.IdleFrames, t.DelayFrames, t.MeasureMinFrames, t.MeasureMaxFrames, t.TellFrames));
        Assert.Equal(10, t.GuardFrames);
    }

    // ---------- AC2: AI off ----------

    [Fact]
    public void AiOffTheOpponentNeverActsAndNeverDefendsSoPlayerPunchesLandAsToday()
    {
        var roster = Roster;
        var bout = new Bout(Moves, roster.PlayerX, roster.OpponentX);
        Assert.Null(bout.Brain);
        var landed = 0;
        var gapForJab = Moves.Get(FighterState.Jab).ReachM - 0.05;
        for (var t = 1; t <= 3000; t++)
        {
            var axis = bout.OpponentWorldX - bout.Player.X > gapForJab ? 1 : 0;
            bout.Tick(new FighterInput(MoveAxis: axis, JabPressed: t % 30 == 0, GuardHeld: false));
            Assert.Equal(default, bout.OpponentInput);
            Assert.Equal(FighterState.Idle, bout.Opponent.State);
            Assert.Equal(roster.OpponentX, bout.OpponentWorldX);
            Assert.Null(bout.OpponentOutcome);
            Assert.NotEqual(PunchOutcome.Blocked, bout.PlayerOutcome);
            Assert.NotEqual(PunchOutcome.Slipped, bout.PlayerOutcome);
            if (bout.PlayerOutcome == PunchOutcome.Landed)
            {
                landed++;
                Assert.Equal(ContactKind.Jab, bout.Player.Contact);
            }
        }

        Assert.True(landed > 10, $"only {landed} jabs landed on the fixed opponent");
    }

    [Fact]
    public void AiOnRequiresARandomSource() =>
        Assert.Throws<ArgumentNullException>(() => new Bout(Moves, Roster.PlayerX, Roster.OpponentX, Ai, null));

    // ---------- AC4: determinism with a scripted source ----------

    [Fact]
    public void ScriptedRollsGiveTheSameBoutEveryTime()
    {
        double[] rolls = { Cross, Body, Low, 0.5, 0.3, Jab, Head, 0.2, 0.7, 0.4, OneTwo, Head, High, High, Low };
        List<AiFrame> Frames() => Run(NewBout(new ScriptedRandom(rolls) { Fallback = 0.37 }), 1500, (_, t) => new FighterInput(GuardHeld: t % 400 > 300));
        Assert.Equal(Frames(), Frames());
    }

    [Fact]
    public void EachPlanRollIsExactlyOneDrawAndTargetIsOneDraw()
    {
        // A counting source: Start consumes nothing; the first plan costs 2 draws (plan, target), Measure's wait 1 draw.
        var counter = new CountingRandom();
        var bout = NewBout(counter);
        Run(bout, Ai.IdleFrames);
        Assert.Equal(0, counter.Calls);
        Run(bout, 1);
        Assert.Equal(2, counter.Calls);
        var guard = 0;
        while (bout.Brain!.State != AiState.Measure && guard++ < 300)
        {
            Assert.Equal(2, counter.Calls);
            Run(bout, 1);
        }

        Assert.Equal(AiState.Measure, bout.Brain.State);
        Assert.Equal(3, counter.Calls);
    }

    private sealed class CountingRandom : IRandomSource
    {
        private readonly SeededRandom _inner = new(42);

        public int Calls { get; private set; }

        public double Next()
        {
            Calls++;
            return _inner.Next();
        }
    }

    // ---------- AC8: plans, including the Slipped One-Two and body punches ----------

    [Fact]
    public void OneTwoCrossesOnTheFirstJabRecoveryTickAndCancelsTheJab()
    {
        var bout = NewBout(new ScriptedRandom(OneTwo, Head, Low, Low, Low));
        var combo = new List<string?>();
        var chain = 0;
        var crossOnRecovery = false;
        for (var t = 1; t <= 400; t++)
        {
            // The press tick is the first Jab Recovery tick: the end of the previous tick was the last Active tick (or already Recovery).
            var jabRecoveryBefore = bout.Opponent.State == FighterState.Jab
                && (bout.Opponent.Phase == MovePhase.Recovery || (bout.Opponent.Phase == MovePhase.Active && bout.Opponent.PhaseFrame == Moves.Get(FighterState.Jab).ActiveFrames));
            bout.Tick(default);
            if (!crossOnRecovery && bout.OpponentInput.CrossPressed && bout.Opponent.State == FighterState.Cross)
            {
                crossOnRecovery = jabRecoveryBefore && bout.Opponent.ChainLength == 2;
                chain = bout.Opponent.ChainLength;
            }

            combo.Add(bout.Opponent.ComboName);
        }

        Assert.True(crossOnRecovery);
        Assert.Equal(2, chain);
        Assert.Contains("One-Two", combo);
    }

    [Fact]
    public void AlsoCpuCrossesToTheHeadAreSlippedByEitherSlipAndBodyCrossesAreNot()
    {
        var press = FirstPressTick(Cross);
        var active = press + Moves.Get(FighterState.Cross).StartupFrames;
        PunchOutcome? Outcome(double target, FighterInput slip, int offset) =>
            Run(NewBout(new ScriptedRandom(Cross, target, Low, Low, Low)), active, (_, t) => t == active - offset ? slip : default).Last().CpuOutcome;

        foreach (var offset in new[] { 4, 12 })
        {
            Assert.Equal(PunchOutcome.Slipped, Outcome(Head, new FighterInput(SlipLeftPressed: true), offset));
            Assert.Equal(PunchOutcome.Slipped, Outcome(Head, new FighterInput(SlipRightPressed: true), offset));
            Assert.Equal(PunchOutcome.Landed, Outcome(Body, new FighterInput(SlipLeftPressed: true), offset));
        }
    }

    [Fact]
    public void ASlippedCpuJabPlayerThenCountersWithinTheSlipAndLandsOnTheCpu()
    {
        // AC22 slip case end to end: slip into the jab, then the player's counter jab on the CPU is a normal outcome (Landed in the counter window).
        var press = FirstPressTick(Jab);
        var active = press + Moves.Get(FighterState.Jab).StartupFrames;
        var frames = Run(NewBout(new ScriptedRandom(Jab, Head, Low, Low, Low)), active + 60, (_, t) =>
            t == active - 8 ? new FighterInput(SlipLeftPressed: true) : t > active + 6 ? new FighterInput(JabPressed: t == active + 8, MoveAxis: 0) : default);
        Assert.Equal(PunchOutcome.Slipped, frames.First(f => f.CpuOutcome is not null).CpuOutcome);
        Assert.All(frames.Where(f => f.CpuOutcome is not null), f => Assert.Equal(PunchOutcome.Slipped, f.CpuOutcome));
    }

    // ---------- AC11 / AC13: "Blocked: Jab" on a player punch, and the label mapping ----------

    [Fact]
    public void APlayerJabIntoTheRaisedRecoverGuardIsBlockedAndTheBannerReadsBlockedJab()
    {
        var first = Run(NewBout(new ScriptedRandom(Jab, Head, Low, Low, High)), 320);
        var recoverStart = first.First(f => f.State == AiState.Recover).Tick;
        var activeIndex = 60;
        var punchTick = recoverStart + activeIndex - Moves.Get(FighterState.Jab).StartupFrames;
        var bout = NewBout(new ScriptedRandom(Jab, Head, Low, Low, High));
        var banner = new ContactBanner(Moves.ContactTextFrames);
        var impacts = 0;
        for (var t = 1; t <= recoverStart + activeIndex; t++)
        {
            bout.Tick(t == punchTick ? new FighterInput(JabPressed: true) : t >= recoverStart && t < punchTick ? new FighterInput(MoveAxis: 1) : default);
            if (bout.Player.Contact != ContactKind.None)
            {
                var landed = bout.PlayerOutcome == PunchOutcome.Landed;
                banner.Show(bout.Player.Contact, landed ? "Contact" : bout.PlayerOutcome.ToString()!);
                if (landed)
                {
                    impacts++;
                }
            }
        }

        Assert.True(bout.Opponent.IsBlocking);
        Assert.Equal(PunchOutcome.Blocked, bout.PlayerOutcome);
        Assert.Equal("Blocked: Jab", banner.Text);
        Assert.Equal(0, impacts);
    }

    [Fact]
    public void AHitNoticeSendsTheBrainToRecoverAndStopsTheUnstartedPlan()
    {
        // Land a player jab on the CPU while it measures; the next tick it is in Recover and it never presses.
        var bout = NewBout(new ScriptedRandom(Jab, Head, Low, Low, Low));
        var pressesAfterHit = 0;
        var hitTick = -1;
        for (var t = 1; t <= 600; t++)
        {
            var gap = bout.OpponentWorldX - bout.Player.X;
            var jab = hitTick < 0 && bout.Brain!.State == AiState.Measure && gap < Moves.Get(FighterState.Jab).ReachM - 0.02 && t % 3 == 0;
            bout.Tick(new FighterInput(JabPressed: jab));
            if (hitTick < 0 && bout.PlayerOutcome == PunchOutcome.Landed)
            {
                hitTick = t;
            }
            else if (hitTick > 0 && t <= hitTick + 1)
            {
                Assert.Equal(AiState.Recover, bout.Brain!.State);
            }

            if (hitTick > 0 && t > hitTick && t < hitTick + 30 && IsPress(bout.OpponentInput))
            {
                pressesAfterHit++;
            }
        }

        Assert.True(hitTick > 0, "the player's jab never landed on the measuring CPU");
        Assert.Equal(0, pressesAfterHit);
    }

    [Fact]
    public void WithTheAiOffEveryReportedPlayerContactAlsoHasAnOutcome()
    {
        // Same probe with a fixed opponent: the player walks in while its punch is Active.
        var orphans = new List<string>();
        for (var pressTick = 1; pressTick <= 60; pressTick++)
        {
            var bout = new Bout(Moves, Roster.PlayerX, Roster.OpponentX);
            var gapAtPress = Moves.Get(FighterState.Jab).ReachM;
            for (var t = 1; t <= 200; t++)
            {
                var gap = bout.OpponentWorldX - bout.Player.X;
                var walking = gap > gapAtPress - 0.2 && t < pressTick + 40;
                bout.Tick(new FighterInput(MoveAxis: walking ? 1 : 0, JabPressed: gap <= gapAtPress + 0.04 && t > 30 && !bout.Player.PunchInReach && bout.Player.State == FighterState.Idle && t % 7 == 0));
                if (bout.Player.Contact != ContactKind.None && bout.PlayerOutcome is null)
                {
                    orphans.Add($"{pressTick}: contact on tick {t}");
                }
            }
        }

        _output.WriteLine(string.Join("\n", orphans.Take(10)));
        Assert.Empty(orphans);
    }

    // ---------- Finding probe: contact on a later Active tick has no outcome ----------

    [Fact]
    public void EveryReportedPlayerContactHasAnOutcome()
    {
        // The CPU walks in while the player's punch is Active: Contact is reported on a later Active tick than the first (existing rule), where the bout reports no outcome.
        var orphans = new List<string>();
        for (var pressTick = 61; pressTick <= 130; pressTick++)
        {
            foreach (var cross in new[] { false, true })
            {
                var bout = NewBout(new ScriptedRandom(Jab, Head, Low, Low, Low));
                for (var t = 1; t <= pressTick + 20; t++)
                {
                    var press = t == pressTick;
                    bout.Tick(new FighterInput(JabPressed: press && !cross, CrossPressed: press && cross));
                    if (bout.Player.Contact != ContactKind.None && bout.PlayerOutcome is null)
                    {
                        orphans.Add($"press {pressTick} {(cross ? "cross" : "jab")} contact on tick {t}");
                    }
                }
            }
        }

        _output.WriteLine(string.Join("\n", orphans.Take(10)));
        Assert.Empty(orphans);
    }

    // ---------- Re-run probes (DEFECT-1 fix): CPU side and no double resolution ----------

    [Fact]
    public void EveryReportedCpuContactHasAnOutcomeAndEachPunchReportsContactOnce()
    {
        var orphans = new List<string>();
        foreach (var axis in new[] { -1, 0, 1 })
        {
            var bout = NewBout(new ScriptedRandom(Jab, Head, Low, Low, Low) { Fallback = 0.37 });
            var contactsThisPunch = 0;
            for (var t = 1; t <= 1500; t++)
            {
                bout.Tick(new FighterInput(MoveAxis: t % 90 < 45 ? axis : -axis));
                if (!MoveSet.IsPunch(bout.Opponent.State))
                {
                    contactsThisPunch = 0;
                }

                if (bout.Opponent.Contact != ContactKind.None)
                {
                    contactsThisPunch++;
                    if (bout.OpponentOutcome is null)
                    {
                        orphans.Add($"axis {axis} tick {t}: CPU contact without outcome");
                    }

                    if (contactsThisPunch > 1)
                    {
                        orphans.Add($"axis {axis} tick {t}: CPU contact twice in one punch");
                    }
                }
            }
        }

        Assert.Empty(orphans);
    }
}
