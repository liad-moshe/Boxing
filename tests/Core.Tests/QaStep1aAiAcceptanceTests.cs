using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #35 step 1a (docs/specs/ai-opponent.md AC1, AC2, AC4 to AC9), written independently of the developer's tests.
/// Every expectation is derived from the shipped data files or from the spec text, not from the brain's own code.
/// </summary>
public class QaStep1aAiAcceptanceTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.Ai();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly double Step = Moves.WalkSpeedMps / Moves.TickRate;

    private static Bout NewBout(Func<double, double, double>? probe = null) => new(Moves, Ai, Roster.PlayerX, Roster.OpponentX, probe);

    // ---------------------------------------------------------------- AC1

    private static IEnumerable<(string Path, string Key, JsonNode Parent)> Leaves(JsonNode node, string path = "")
    {
        if (node is JsonObject obj)
        {
            foreach (var (key, child) in obj.ToList())
            {
                if (key.StartsWith('_') || child is null)
                {
                    continue;
                }

                if (child is JsonObject or JsonArray)
                {
                    foreach (var leaf in Leaves(child, $"{path}{key}."))
                    {
                        yield return leaf;
                    }

                    if (child is JsonObject)
                    {
                        continue;
                    }
                }

                yield return ($"{path}{key}", key, obj);
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is JsonObject plan)
                {
                    foreach (var (key, _) in plan.ToList())
                    {
                        yield return ($"{path}[plan].{key}", key, plan);
                    }

                    break;
                }
            }
        }
    }

    [Fact]
    public void Qa_AC1_EveryKeyOfTheShippedFileIsRequiredAndNamedWhenMissing()
    {
        var keys = Leaves(JsonNode.Parse(TestData.AiText())!).ToList();
        Assert.True(keys.Count >= 20, $"expected every key of the file, found {keys.Count}");
        foreach (var (path, key, _) in keys)
        {
            var text = TestData.AiEdited(root =>
            {
                var parent = path.Contains("[plan]")
                    ? root["attack"]!["plans"]!.AsArray()[0]!.AsObject()
                    : path.Split('.').SkipLast(1).Aggregate(root, (n, k) => n[k]!).AsObject();
                parent.Remove(key);
            });
            var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(text, Moves));
            Assert.True(ex.Message.Contains(key, StringComparison.Ordinal), $"missing '{path}' gave a message that does not name it: {ex.Message}");
        }
    }

    [Fact]
    public void Qa_AC1_ANonWholeFrameCountAndAStringForANumberAreRejectedAndNamed()
    {
        var wholes = new[]
        {
            "start.delayFrames", "stalk.thinkIntervalFrames", "attack.tellFrames", "attack.followUpDelayFrames", "recover.backOffFrames",
            "recover.cooldownFrames", "defence.reactDelayFrames", "defence.guardHoldFrames", "defence.cooldownFrames", "randomSeed",
        };
        foreach (var path in wholes)
        {
            var parts = path.Split('.');
            var key = parts[^1];
            foreach (var bad in new JsonNode[] { 20.5, "20" })
            {
                var text = TestData.AiEdited(root => parts.SkipLast(1).Aggregate(root, (n, k) => n[k]!)[key] = bad.DeepClone());
                var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(text, Moves));
                Assert.Contains(key, ex.Message);
            }
        }
    }

    [Fact]
    public void Qa_AC1_RangesFromTheFileCommentsAreInclusiveAtBothEnds()
    {
        // (path, min, max) copied from the comments of data/balance/ai-opponent.json.
        var ranges = new (string Path, double Min, double Max)[]
        {
            ("start.delayFrames", 0, 180), ("stalk.thinkIntervalFrames", 5, 120), ("stalk.attackChance", 0, 1),
            ("attack.tellFrames", 6, 40), ("attack.followUpDelayFrames", 0, 6), ("recover.backOffFrames", 0, 60),
            ("recover.cooldownFrames", 20, 180), ("defence.reactDelayFrames", 0, 10), ("defence.guardHoldFrames", 10, 90),
            ("defence.counterChance", 0, 1), ("defence.cooldownFrames", 0, 120), ("approach.reengageMarginM", 0.02, 0.30),
        };
        foreach (var (path, min, max) in ranges)
        {
            var parts = path.Split('.');
            JsonNode Set(double v) => v;
            void Edit(JsonNode root, double v) => parts.SkipLast(1).Aggregate(root, (n, k) => n[k]!)[parts[^1]] = Set(v);
            AiTuning.Parse(TestData.AiEdited(r => Edit(r, min)), Moves);
            AiTuning.Parse(TestData.AiEdited(r => Edit(r, max)), Moves);
            var step = max <= 1 ? 0.01 : 1;
            Assert.Throws<AiDataException>(() => AiTuning.Parse(TestData.AiEdited(r => Edit(r, min - step)), Moves));
            Assert.Throws<AiDataException>(() => AiTuning.Parse(TestData.AiEdited(r => Edit(r, max + step)), Moves));
        }
    }

    [Fact]
    public void Qa_AC1_EngageGapUsesTheSmallestFirstPunchReachOfThePlansNotJustTheJab()
    {
        var crossReach = Moves.Get(FighterState.Cross).ReachM;
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        Assert.True(crossReach > jabReach, "premise: the cross reaches further than the jab");
        JsonNode Plan(string name, params string[] punches) => new JsonObject
        {
            ["name"] = name,
            ["weight"] = 1,
            ["punches"] = new JsonArray(punches.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray()),
        };
        string OnlyCross(double gap) => TestData.AiEdited(r =>
        {
            r["attack"]!["plans"] = new JsonArray(Plan("Cross", "cross"), Plan("CrossBody", "cross:body"));
            r["approach"]!["engageGapM"] = gap;
        });

        Assert.Equal(crossReach, AiTuning.Parse(OnlyCross(crossReach), Moves).EngageGapM);
        var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(OnlyCross(crossReach + 0.01), Moves));
        Assert.Contains("engageGapM", ex.Message);
    }

    [Fact]
    public void Qa_AC1_ChancesBelowZeroOrAboveOneAndAnyUnknownPunchNameAreRejected()
    {
        foreach (var (section, key) in new[] { ("stalk", "attackChance"), ("defence", "guardChance"), ("defence", "slipChance"), ("defence", "counterChance") })
        {
            foreach (var bad in new[] { -0.01, 1.01 })
            {
                var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(TestData.AiEdited(r => r[section]![key] = bad), Moves));
                Assert.Contains(key, ex.Message);
            }
        }

        foreach (var punch in new[] { "uppercut", "leadHook", "Jab", "", "jab:head:body", "jab:" })
        {
            var text = TestData.AiEdited(r => r["attack"]!["plans"]![0]!["punches"] = new JsonArray(JsonValue.Create(punch)));
            var ex = Assert.Throws<AiDataException>(() => AiTuning.Parse(text, Moves));
            Assert.Contains("Jab", ex.Message);
        }

        Assert.Throws<AiDataException>(() => AiTuning.Parse("{ not json", Moves));
    }

    // ---------------------------------------------------------------- AC2

    [Fact]
    public void Qa_AC2_ThereIsNoDrawInStep1a_SoTheBrainsGeneratorIsStillAtItsFirstNumberAfterThreeMinutes()
    {
        var bout = NewBout();
        for (var tick = 0; tick < 10800; tick++)
        {
            bout.Tick(tick % 90 < 30 ? new FighterInput(MoveAxis: tick % 180 < 90 ? 1 : -1) : Sim.Press(FighterState.Jab));
        }

        Assert.Equal(new AiRandom(Ai.RandomSeed).Next(), bout.Brain.Random.Next());
    }

    // ---------------------------------------------------------------- AC4

    [Fact]
    public void Qa_AC4_AnOpponentThatRetreatsBeforeTheActiveTickTurnsAHitIntoAMissAndWidensTheWalkBound()
    {
        var jab = Moves.Get(FighterState.Jab);
        var start = Roster.PlayerX;
        var inReach = start + jab.ReachM - 0.05;
        var f = new PlayerFighter(Moves, start, inReach);
        for (var tick = 1; tick <= 20; tick++)
        {
            f.Tick(tick == 1 ? Sim.Press(FighterState.Jab) : default, tick >= 2 ? start + jab.ReachM + 0.3 : inReach);
            Assert.Equal(ContactKind.None, f.Contact);
            Assert.False(tick >= 2 && f.PunchInReach, "the retreated opponent must be out of reach on tick " + tick);
        }

        // The control (opponent never moves) does land, so the miss above comes only from the moving opponent.
        var landed = false;
        var again = new PlayerFighter(Moves, start, inReach);
        for (var tick = 1; tick <= 20; tick++)
        {
            again.Tick(tick == 1 ? Sim.Press(FighterState.Jab) : default);
            landed |= again.Contact != ContactKind.None;
        }

        Assert.True(landed);

        // The walk bound follows the opponent in both directions.
        var walker = new PlayerFighter(Moves, start, start + 2.0);
        for (var tick = 0; tick < 200; tick++)
        {
            walker.Tick(new FighterInput(MoveAxis: 1), start + 2.0);
        }

        Assert.Equal(start + 2.0 - Moves.MinSeparationM, walker.X, 9);
        walker.Tick(new FighterInput(MoveAxis: 1), start + 3.0);
        Assert.Equal(start + 2.0 - Moves.MinSeparationM + Step, walker.X, 9);
    }

    // ---------------------------------------------------------------- AC5

    [Fact]
    public void Qa_AC5_AFreshBoutStartsAtTheRingPositionsAndAWalkingPlayerNeverClosesBelowTheMinimumSeparation()
    {
        var bout = NewBout();
        Assert.Equal(Roster.PlayerX, bout.Player.X);
        Assert.Equal(Roster.OpponentX, bout.CpuX);
        Assert.Equal(-Roster.OpponentX, bout.Cpu.X);
        Assert.Equal(Roster.OpponentX - Roster.PlayerX, bout.Gap, 9);
        Assert.Equal(AiState.Wait, bout.Brain.State);

        // The player walks in without stopping for 20 seconds: the CPU settles, the player is stopped by the bound.
        for (var tick = 0; tick < 1200; tick++)
        {
            bout.Tick(new FighterInput(MoveAxis: 1));
            Assert.True(bout.CpuX - bout.Player.X >= Moves.MinSeparationM - 1e-9, $"tick {tick}");
            Assert.True(bout.CpuX <= -Moves.MinX + 1e-9);
        }

        Assert.Equal(bout.CpuX - Moves.MinSeparationM, bout.Player.X, 9);
        var settled = bout.CpuX;
        for (var tick = 0; tick < 300; tick++)
        {
            bout.Tick(new FighterInput(MoveAxis: 1));
        }

        Assert.Equal(settled, bout.CpuX, 12);

        // The player walks all the way back to the wall; the CPU follows and never passes its own bound.
        for (var tick = 0; tick < 1200; tick++)
        {
            bout.Tick(new FighterInput(MoveAxis: -1));
            Assert.True(bout.Player.X >= Moves.MinX - 1e-9);
            Assert.True(bout.CpuX - bout.Player.X >= Moves.MinSeparationM - 1e-9);
        }

        Assert.Equal(Moves.MinX, bout.Player.X, 9);
        Assert.True(bout.CpuX - bout.Player.X <= Ai.EngageGapM + 1e-9);
    }

    // ---------------------------------------------------------------- AC6

    [Fact]
    public void Qa_AC6_ACpuFacingAStillPlayerWaitsThenWalksExactlyTheStepsToTheEngageGapAndThenStays()
    {
        var bout = NewBout();
        var gap0 = Roster.OpponentX - Roster.PlayerX;
        var expectedWalks = (int)Math.Ceiling(((gap0 - Ai.EngageGapM) / Step) - 1e-6);
        var axes = new List<int>();
        var xs = new List<double> { bout.CpuX };
        for (var tick = 0; tick < Ai.StartDelayFrames + expectedWalks + 200; tick++)
        {
            bout.Tick(default);
            axes.Add(bout.CpuInput.MoveAxis);
            xs.Add(bout.CpuX);
        }

        Assert.All(axes.Take(Ai.StartDelayFrames), a => Assert.Equal(0, a));
        Assert.All(axes.Skip(Ai.StartDelayFrames).Take(expectedWalks), a => Assert.Equal(1, a));
        Assert.All(axes.Skip(Ai.StartDelayFrames + expectedWalks), a => Assert.Equal(0, a));
        for (var i = 1; i < xs.Count; i++)
        {
            Assert.Equal(xs[i - 1] - (axes[i - 1] * Step), xs[i], 9);
        }

        var finalGap = bout.CpuX - bout.Player.X;
        Assert.True(finalGap <= Ai.EngageGapM + 1e-9 && finalGap > Ai.EngageGapM - Step - 1e-9, $"final gap {finalGap}");
        Assert.Equal(AiState.Stalk, bout.Brain.State);
    }

    [Fact]
    public void Qa_AC6_AGapInsideTheHysteresisBandNeverMakesAStalkingCpuWalkAndALargerGapDoesWithinOneTick()
    {
        var bout = NewBout();
        for (var tick = 0; tick < 400; tick++)
        {
            bout.Tick(default);
        }

        Assert.Equal(AiState.Stalk, bout.Brain.State);

        // Back away one step at a time until the gap is inside (engage, engage + margin]; the CPU must not walk on those ticks or the following 120.
        var band = Ai.EngageGapM + Ai.ReengageMarginM;
        var guard = 0;
        while (bout.CpuX - bout.Player.X <= Ai.EngageGapM + 1e-9 && guard++ < 50)
        {
            bout.Tick(new FighterInput(MoveAxis: -1));
            Assert.Equal(0, bout.CpuInput.MoveAxis);
        }

        var inBand = bout.CpuX - bout.Player.X;
        Assert.InRange(inBand, Ai.EngageGapM + 1e-9, band);
        var held = bout.CpuX;
        for (var tick = 0; tick < 120; tick++)
        {
            bout.Tick(default);
            Assert.Equal(0, bout.CpuInput.MoveAxis);
        }

        Assert.Equal(held, bout.CpuX, 12);

        // Keep backing away until the gap is above engage + margin: the CPU walks again on that tick or the next, and not before.
        var crossed = -1;
        var walkedAt = -1;
        for (var tick = 0; tick < 10 && walkedAt < 0; tick++)
        {
            bout.Tick(new FighterInput(MoveAxis: crossed < 0 ? -1 : 0));
            if (crossed < 0 && bout.Gap > band)
            {
                crossed = tick;
            }

            if (crossed < 0)
            {
                Assert.Equal(0, bout.CpuInput.MoveAxis);
            }
            else if (bout.CpuInput.MoveAxis == 1)
            {
                walkedAt = tick;
            }
        }

        Assert.True(crossed >= 0, "the player never backed out of the band");
        Assert.InRange(walkedAt - crossed, 0, 1);
        for (var tick = 0; tick < 60; tick++)
        {
            bout.Tick(default);
        }

        Assert.True(bout.CpuX - bout.Player.X <= Ai.EngageGapM + 1e-9);
        Assert.Equal(AiState.Stalk, bout.Brain.State);
    }

    [Fact]
    public void Qa_AC6_ACpuHoldsItsGroundWhenThePlayerWalksInOnIt()
    {
        var bout = NewBout();
        for (var tick = 0; tick < 700; tick++)
        {
            bout.Tick(new FighterInput(MoveAxis: 1));
            Assert.True(bout.CpuX - bout.Player.X >= Moves.MinSeparationM - 1e-9);
        }

        // The player gets inside the engage gap before the delay ends, so the CPU never walks at all.
        Assert.Equal(Roster.OpponentX, bout.CpuX, 12);
        Assert.Equal(Moves.MinSeparationM, bout.CpuX - bout.Player.X, 9);
        Assert.Equal(AiState.Stalk, bout.Brain.State);
    }

    // ---------------------------------------------------------------- AC7

    [Theory]
    [InlineData(FighterState.Jab, false)]
    [InlineData(FighterState.Jab, true)]
    [InlineData(FighterState.Cross, false)]
    [InlineData(FighterState.Cross, true)]
    [InlineData(FighterState.LeadHook, false)]
    [InlineData(FighterState.RearHook, false)]
    [InlineData(FighterState.LeadUppercut, false)]
    [InlineData(FighterState.RearUppercut, false)]
    public void Qa_AC7_ForEveryPunchThrownAtEveryTickOfTheApproachTheCpuStandsStillAndTheGapIsConstant(FighterState punch, bool body)
    {
        // The punch starts on every tick from 40 to 160 (before the delay ends, during the walk-in, and after the stop), one bout per start tick.
        for (var start = 40; start <= 160; start++)
        {
            var bout = NewBout();
            double? gapAtStart = null;
            for (var tick = 0; tick < start + 120; tick++)
            {
                var input = tick == start ? Sim.Press(punch, body) : default;
                bout.Tick(input);
                if (MoveSet.IsPunch(bout.Player.State))
                {
                    Assert.Equal(0, bout.CpuInput.MoveAxis);
                    gapAtStart ??= bout.Gap;
                    Assert.Equal(gapAtStart.Value, bout.Gap, 12);
                }
                else
                {
                    gapAtStart = null;
                }
            }

            Assert.True(bout.Player.X == Roster.PlayerX);
        }
    }

    // ---------------------------------------------------------------- AC8

    [Fact]
    public void Qa_AC8_TheCpuFighterIsIdleOnEveryTickAndItsInputHasNoPressAndNoGuardForThreeMinutesOfPlayerPunching()
    {
        var bout = NewBout();
        var kinds = new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut, FighterState.SlipLeft, FighterState.SlipRight };
        for (var tick = 0; tick < 10800; tick++)
        {
            var phase = tick / 30;
            var input = tick % 30 == 0 ? Sim.Press(kinds[phase % kinds.Length], body: phase % 3 == 0, guard: phase % 7 == 0) : new FighterInput(GuardHeld: phase % 5 == 0);
            bout.Tick(input);
            Assert.Equal(FighterState.Idle, bout.Cpu.State);
            Assert.Equal(ContactKind.None, bout.Cpu.Contact);
            Assert.Equal(default, bout.CpuInput with { MoveAxis = 0 });
        }
    }

    // ---------------------------------------------------------------- AC9 (P1)

    [Fact]
    public void Qa_AC9_TheBrainReadsTheOneProbedGapAndTheCpuFighterHasNoHeadReachCheck()
    {
        var calls = 0;
        // A probe that always reports a gap far above the engage gap: the brain must walk on it (it reads this number, not its own geometry).
        var bout = NewBout((_, _) =>
        {
            calls++;
            return 5.0;
        });
        for (var tick = 0; tick < 300; tick++)
        {
            bout.Tick(default);
        }

        Assert.Equal(300, calls);
        Assert.Equal(AiState.Approach, bout.Brain.State);
        Assert.Equal(1, bout.CpuInput.MoveAxis);
        Assert.Null(bout.Cpu.HeadReach);
    }
}
