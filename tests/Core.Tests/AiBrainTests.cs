using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Boxing.Core.Tests.AiRig;

namespace Boxing.Core.Tests;

/// <summary>AC5 to AC11 of docs/specs/ai-opponent.md: the brain's states, driven through a Bout against scripted players.</summary>
public class AiBrainTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.Ai();

    [Fact]
    public void StartIdlesThenApproachesWalkingForward()
    {
        var frames = Run(NewBout(new ScriptedRandom()), Ai.IdleFrames + 3);
        for (var i = 0; i < Ai.IdleFrames; i++)
        {
            Assert.Equal(AiState.Start, frames[i].State);
            Assert.Equal(default, frames[i].CpuInput);
        }

        Assert.Equal(AiState.Approach, frames[Ai.IdleFrames].State);
        Assert.Equal(1, frames[Ai.IdleFrames].CpuInput.MoveAxis);
    }

    [Theory]
    [InlineData(Jab, Head, false)]
    [InlineData(Jab, Body, true)]
    [InlineData(Cross, Head, false)]
    [InlineData(Cross, Body, true)]
    [InlineData(OneTwo, Head, false)]
    [InlineData(OneTwo, Body, true)]
    public void ApproachWalksUntilThePlansAttackGapThenMeasures(double plan, double target, bool body)
    {
        var bout = NewBout(new ScriptedRandom(plan, target, Low));
        var frames = Run(bout, 140);
        var first = frames.First(f => f.State == AiState.Measure);
        var cross = plan == Cross;
        Assert.Equal(body, bout.Brain!.PlanBody);
        var attackGap = AttackGap(Moves, Ai, cross);
        Assert.True(first.Gap <= attackGap, "the gap was inside the attack gap on the tick Measure began");
        var before = frames[first.Tick - 2];
        Assert.True(before.Gap > attackGap && before.CpuInput.MoveAxis == 1, "the tick before it was still walking from outside the attack gap");
        Assert.Equal(0, first.CpuInput.MoveAxis);
        Assert.All(frames.Skip(first.Tick).TakeWhile(f => f.State == AiState.Measure), f => Assert.Equal(0, f.CpuInput.MoveAxis));
    }

    [Fact]
    public void AHeadPlanUsesTheHeadReachLimitWhenItIsSmaller()
    {
        var limit = 0.95;
        var bout = NewBout(new ScriptedRandom(Jab, Head, Low), limit: (_, _) => limit);
        var first = Run(bout, 400).First(f => f.State == AiState.Measure);
        Assert.True(first.Gap <= limit - Ai.InsideReachM);
        Assert.True(first.Gap > limit - Ai.InsideReachM - 0.05);

        // A body plan ignores the query.
        var body = Run(NewBout(new ScriptedRandom(Jab, Body, Low), limit: (_, _) => limit), 400).First(f => f.State == AiState.Measure);
        Assert.True(body.Gap > limit - Ai.InsideReachM);
    }

    [Fact]
    public void PlanAndTargetSharesFollowTheWeights()
    {
        var bout = NewBout(new SeededRandom(7));
        var counts = new int[3];
        var body = 0;
        var plans = 0;
        var last = AiState.Start;
        for (var t = 0; t < 600_000 && plans < 2000; t++)
        {
            bout.Tick(default);
            if (bout.Brain!.State == AiState.Approach && last != AiState.Approach && last != AiState.Measure)
            {
                plans++;
                counts[(int)bout.Brain.Plan]++;
                body += bout.Brain.PlanBody ? 1 : 0;
            }

            last = bout.Brain.State;
        }

        Assert.Equal(2000, plans);
        var sum = Ai.JabWeight + Ai.CrossWeight + Ai.OneTwoWeight;
        Assert.InRange(counts[0] / 2000.0, (Ai.JabWeight / sum) - 0.05, (Ai.JabWeight / sum) + 0.05);
        Assert.InRange(counts[1] / 2000.0, (Ai.CrossWeight / sum) - 0.05, (Ai.CrossWeight / sum) + 0.05);
        Assert.InRange(counts[2] / 2000.0, (Ai.OneTwoWeight / sum) - 0.05, (Ai.OneTwoWeight / sum) + 0.05);
        Assert.InRange(body / 2000.0, Ai.BodyChance - 0.05, Ai.BodyChance + 0.05);
    }

    [Theory]
    [InlineData(Low)]
    [InlineData(High)]
    public void MeasureWaitsWTicksWithATellThenAttacks(double w)
    {
        var bout = NewBout(new ScriptedRandom(Jab, Head, w));
        var frames = Run(bout, 230);
        var start = frames.First(f => f.State == AiState.Measure).Tick;
        var press = frames.First(f => f.CpuInput.JabPressed);
        Assert.Equal(start + (w == Low ? Ai.MeasureMinFrames : Ai.MeasureMaxFrames), press.Tick);
        Assert.All(frames.Where(f => f.Tick >= press.Tick - Ai.TellFrames && f.Tick < press.Tick), f =>
        {
            Assert.False(f.CpuInput.GuardHeld);
            Assert.Equal(0, f.CpuInput.MoveAxis);
        });
    }

    [Fact]
    public void LosingRangeDuringMeasureGoesBackToApproachKeepingThePlan()
    {
        var bout = NewBout(new ScriptedRandom(Cross, Body, High));
        var frames = Run(bout, 170, (b, _) => b.Brain!.State == AiState.Measure ? new FighterInput(MoveAxis: -1) : default);
        var measure = frames.First(f => f.State == AiState.Measure);
        var back = frames.First(f => f.Tick > measure.Tick && f.State == AiState.Approach);
        Assert.True(back.Tick < measure.Tick + Ai.MeasureMaxFrames - Ai.TellFrames);
        Assert.Equal(AiPlan.Cross, bout.Brain!.Plan);
        Assert.True(bout.Brain.PlanBody);
        Assert.Equal(1, back.CpuInput.MoveAxis);
    }

    private static (Bout Bout, List<AiFrame> Frames) Attack(double plan, double target, double b = Low, double p = Low, System.Func<Bout, int, FighterInput>? player = null, int ticks = 190)
    {
        var bout = NewBout(new ScriptedRandom(plan, target, Low, b, p));
        return (bout, Run(bout, ticks, player));
    }

    [Theory]
    [InlineData(Jab, Head)]
    [InlineData(Cross, Body)]
    public void SingleAttackPressesOnlyThePlansPunch(double plan, double target)
    {
        var (_, frames) = Attack(plan, target);
        var presses = frames.Where(f => f.CpuInput != default && f.State == AiState.Attack).ToList();
        var press = Assert.Single(presses);
        Assert.Equal(plan == Cross, press.CpuInput.CrossPressed);
        Assert.Equal(plan == Jab, press.CpuInput.JabPressed);
        Assert.Equal(target == Body, press.CpuInput.BodyHeld);
        Assert.Equal(new FighterInput(JabPressed: plan == Jab, CrossPressed: plan == Cross, BodyHeld: target == Body), press.CpuInput);
    }

    [Theory]
    [InlineData(Head)]
    [InlineData(Body)]
    public void OneTwoCrossesOnTheJabsFirstRecoveryTickAndNamesTheCombo(double target)
    {
        var bout = NewBout(new ScriptedRandom(OneTwo, target, Low, Low, Low));
        string? combo = null;
        var chain = 0;
        var crossTick = -1;
        var jabActiveLast = false;
        var attackInputs = new List<FighterInput>();
        for (var t = 1; t <= 400 && bout.Brain!.State != AiState.Recover; t++)
        {
            var jab = bout.Opponent.State == FighterState.Jab && bout.Opponent.Phase == MovePhase.Active && bout.Opponent.PhaseFrame == Moves.Get(FighterState.Jab).ActiveFrames;
            bout.Tick(default);
            if (bout.OpponentInput.CrossPressed)
            {
                crossTick = t;
                jabActiveLast = jab;
                chain = bout.Opponent.ChainLength;
            }

            combo ??= bout.Opponent.ComboName;
            if (bout.Brain.State == AiState.Attack)
            {
                attackInputs.Add(bout.OpponentInput);
            }
        }

        Assert.True(crossTick > 0 && jabActiveLast, "the cross was pressed on the tick the jab entered Recovery");
        Assert.Equal(2, chain);
        Assert.Equal("One-Two", combo);
        Assert.Single(attackInputs, i => i.JabPressed);
        Assert.Single(attackInputs, i => i.CrossPressed);
        Assert.All(attackInputs.Where(i => i.JabPressed || i.CrossPressed), i => Assert.Equal(target == Body, i.BodyHeld));
        Assert.All(attackInputs, i => Assert.True(i.MoveAxis == 0 && !i.GuardHeld));
    }

    [Fact]
    public void RecoverBacksOffThenStandsWithTheGuardReturningAtTheEnd()
    {
        var (_, frames) = Attack(Jab, Head, Low, High, ticks: 320);
        var recover = frames.SkipWhile(f => f.State != AiState.Recover).TakeWhile(f => f.State == AiState.Recover).ToList();
        var b = Ai.BackOffMinFrames;
        var total = b + Ai.PauseMaxFrames;
        Assert.Equal(total, recover.Count);
        for (var i = 0; i < total; i++)
        {
            var input = recover[i].CpuInput;
            Assert.Equal(i < b ? -1 : 0, input.MoveAxis);
            Assert.Equal(i >= total - Ai.GuardFrames, input.GuardHeld);
            Assert.False(AiRig.IsPress(input));
        }

        var next = frames[recover[^1].Tick];
        Assert.Equal(AiState.Approach, next.State);
        Assert.Equal(1, next.CpuInput.MoveAxis);
        Assert.False(next.CpuInput.GuardHeld);
    }


    [Fact]
    public void AHitDuringMeasureSendsTheBrainToRecoverNextTick()
    {
        var pressed = false;
        var frames = Run(NewBout(new ScriptedRandom(Jab, Head, High, Low, Low)), 400, (b, _) =>
        {
            if (pressed || b.Brain!.State != AiState.Measure)
            {
                return default;
            }

            pressed = true;
            return new FighterInput(JabPressed: true);
        });
        var landed = frames.First(f => f.PlayerOutcome == PunchOutcome.Landed);
        Assert.Equal(AiState.Measure, frames[landed.Tick - 1].State);
        Assert.Equal(AiState.Recover, frames[landed.Tick].State);
    }

    [Fact]
    public void AHitDuringApproachSendsTheBrainToRecover()
    {
        var pressed = false;
        var frames = Run(NewBout(new ScriptedRandom(Jab, Head, Low)), 400, (b, _) =>
        {
            if (pressed || b.Brain!.State != AiState.Approach || b.OpponentWorldX - b.Player.X >= 1.25)
            {
                return default;
            }

            pressed = true;
            return new FighterInput(JabPressed: true);
        });
        var landed = frames.First(f => f.PlayerOutcome == PunchOutcome.Landed);
        Assert.Equal(AiState.Approach, frames[landed.Tick - 1].State);
        Assert.Equal(AiState.Recover, frames[landed.Tick].State);
    }

    [Fact]
    public void AHitDuringAttackDropsTheCrossButTheStartedJabPlaysOut()
    {
        var press = FirstPressTick(OneTwo);
        var total = Moves.Get(FighterState.Jab).TotalFrames;
        var bout = NewBout(new ScriptedRandom(OneTwo, Head, Low, Low, Low));
        var frames = Run(bout, press + total - 1, (_, t) => t == press ? new FighterInput(JabPressed: true) : default);
        var landed = frames.First(f => f.PlayerOutcome == PunchOutcome.Landed);
        Assert.Equal(AiState.Attack, frames[landed.Tick - 1].State);
        Assert.Equal(AiState.Recover, frames[landed.Tick].State);
        Assert.Equal(FighterState.Jab, bout.Opponent.State);
        frames.AddRange(Run(bout, 1));
        Assert.Equal(FighterState.Idle, bout.Opponent.State);
        Assert.DoesNotContain(frames, f => f.CpuInput.CrossPressed);
    }

    [Fact]
    public void AHitInRecoverChangesNothing()
    {
        var press = FirstPressTick(Jab);
        List<FighterInput> Recover(bool hit)
        {
            var bout = NewBout(new ScriptedRandom(Jab, Head, Low, Low, Low));
            var frames = Run(bout, press + 120, (_, t) => hit && t == press + Moves.Get(FighterState.Jab).TotalFrames - 4 ? new FighterInput(JabPressed: true) : default);
            if (hit)
            {
                Assert.Contains(frames, f => f.PlayerOutcome == PunchOutcome.Landed && f.State == AiState.Recover);
            }

            return frames.SkipWhile(f => f.State != AiState.Recover).TakeWhile(f => f.State == AiState.Recover).Select(f => f.CpuInput).ToList();
        }

        Assert.Equal(Recover(false), Recover(true));
    }
}
