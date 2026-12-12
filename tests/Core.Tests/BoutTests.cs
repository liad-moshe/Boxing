using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using static Boxing.Core.Tests.AiRig;

namespace Boxing.Core.Tests;

/// <summary>AC2 to AC4, AC13 to AC17 of docs/specs/ai-opponent.md: the bout order, outcomes, determinism and the AI's rate and counter window.</summary>
public class BoutTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.Ai();
    private readonly ITestOutputHelper _output;

    public BoutTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>A scripted player that walks, guards, slips and throws every punch at random (its own seed, so the same input every run).</summary>
    private static Func<Bout, int, FighterInput> RandomPlayer(int seed)
    {
        var r = new SeededRandom(seed);
        var axis = 0;
        var guard = false;
        var body = false;
        return (_, t) =>
        {
            if (t % 20 == 0)
            {
                axis = (int)(r.Next() * 3) - 1;
                guard = r.Next() < 0.2;
                body = r.Next() < 0.3;
            }

            var press = r.Next() < 0.12 ? (int)(r.Next() * 8) : -1;
            return new FighterInput(axis, guard, press == 0, press == 1, press == 2, press == 3, body, press == 4, press == 5, press == 6, press == 7);
        };
    }

    [Fact]
    public void WithoutTheAiTheBoutIsTodaysFixedOpponent()
    {
        var roster = Roster;
        var bout = new Bout(Moves, roster.PlayerX, roster.OpponentX);
        var lone = new PlayerFighter(Moves, roster.PlayerX, roster.OpponentX);
        var player = RandomPlayer(3);
        for (var t = 1; t <= 10800; t++)
        {
            var input = player(bout, t);
            bout.Tick(input);
            lone.Tick(input);
            var p = bout.Player;
            Assert.Equal((lone.X, lone.State, lone.Phase, lone.PhaseFrame, lone.Contact, lone.ComboName, lone.ChainLength), (p.X, p.State, p.Phase, p.PhaseFrame, p.Contact, p.ComboName, p.ChainLength));
            Assert.Equal(roster.OpponentX, bout.OpponentWorldX);
        }
    }

    private static List<(FighterState, MovePhase, int, double, ContactKind, int, double)> Trace(Bout bout, int ticks, Func<Bout, int, FighterInput> player, List<FighterInput> inputs, List<double> opponentX)
    {
        var trace = new List<(FighterState, MovePhase, int, double, ContactKind, int, double)>();
        for (var t = 1; t <= ticks; t++)
        {
            bout.Tick(player(bout, t));
            var o = bout.Opponent;
            trace.Add((o.State, o.Phase, o.PhaseFrame, o.X, o.Contact, o.ChainLength, bout.Player.X));
            inputs.Add(bout.OpponentInput);
            opponentX.Add(o.OpponentX);
        }

        return trace;
    }

    [Fact]
    public void TheOpponentIsJustAFighterFedByTheBrain()
    {
        var roster = Roster;
        var inputs = new List<FighterInput>();
        var oppX = new List<double>();
        var trace = Trace(NewBout(new SeededRandom(5)), 10800, RandomPlayer(11), inputs, oppX);
        Assert.Contains(inputs, i => i.JabPressed);
        var replay = new PlayerFighter(Moves, -roster.OpponentX, -roster.PlayerX);
        for (var t = 0; t < inputs.Count; t++)
        {
            replay.OpponentX = oppX[t];
            replay.Tick(inputs[t]);
            Assert.Equal((trace[t].Item1, trace[t].Item2, trace[t].Item3, trace[t].Item4, trace[t].Item5, trace[t].Item6), (replay.State, replay.Phase, replay.PhaseFrame, replay.X, replay.Contact, replay.ChainLength));
        }
    }

    [Fact]
    public void SameSeedSameBoutDifferentSeedDiffers()
    {
        List<AiFrame> Frames(int seed) => Run(NewBout(new SeededRandom(seed)), 10800, RandomPlayer(21));
        var a = Frames(1);
        var b = Frames(1);
        Assert.Equal(a, b);
        Assert.NotEqual(a, Frames(2));
    }

    [Fact]
    public void AFightersGapAndBoundsHoldForThreeMinutes()
    {
        var bout = NewBout(new SeededRandom(9));
        var player = RandomPlayer(4);
        var lastWorld = bout.OpponentWorldX;
        for (var t = 1; t <= 10800; t++)
        {
            bout.Tick(player(bout, t));
            Assert.True(bout.OpponentWorldX - bout.Player.X >= Moves.MinSeparationM - 1e-9);
            Assert.InRange(bout.Player.X, Moves.MinX, bout.OpponentWorldX - Moves.MinSeparationM + 1e-9);
            Assert.InRange(bout.Opponent.X, Moves.MinX, -bout.Player.X - Moves.MinSeparationM + 1e-9);
            Assert.Equal(-bout.Opponent.X, bout.OpponentWorldX);

            // The order of Design 2: the player was ticked against the opponent's position at the end of the last tick, the opponent against the player's new X.
            Assert.Equal(lastWorld, bout.Player.OpponentX);
            Assert.Equal(-bout.Player.X, bout.Opponent.OpponentX);
            lastWorld = bout.OpponentWorldX;
        }
    }

    [Fact]
    public void TheBrainSeesThePlayerExactlyDelayFramesLate()
    {
        var bout = NewBout(new ScriptedRandom());
        const int pressTick = 40;
        for (var t = 1; t <= pressTick + Ai.DelayFrames + 2; t++)
        {
            bout.Tick(t == pressTick ? new FighterInput(JabPressed: true) : default);
            var seen = bout.Seen!.Value;
            if (t == pressTick)
            {
                Assert.Equal(FighterState.Jab, bout.Player.State);
            }

            Assert.Equal(t >= pressTick + Ai.DelayFrames, seen.State == FighterState.Jab);
            if (t <= Ai.DelayFrames)
            {
                Assert.Equal((Roster.PlayerX, FighterState.Idle), (seen.X, seen.State));
            }
        }
    }

    private static List<AiFrame> CpuJab(double target, Func<Bout, int, FighterInput> player, int ticks) =>
        Run(NewBout(new ScriptedRandom(Jab, target, Low, Low, Low)), ticks, player);

    [Fact]
    public void ACpuJabIsBlockedSlippedLandedOrMissed()
    {
        var press = FirstPressTick(Jab);
        var active = press + Moves.Get(FighterState.Jab).StartupFrames;
        PunchOutcome? Outcome(double target, Func<Bout, int, FighterInput> player) =>
            CpuJab(target, player, active).Last().CpuOutcome;

        Assert.Equal(PunchOutcome.Landed, Outcome(Head, (_, _) => default));
        Assert.Equal(PunchOutcome.Blocked, Outcome(Head, (_, t) => new FighterInput(GuardHeld: t >= active - Moves.GuardRaiseFrames)));
        Assert.Equal(PunchOutcome.Landed, Outcome(Head, (_, t) => new FighterInput(GuardHeld: t >= active - Moves.GuardRaiseFrames + 1)));
        foreach (var offset in new[] { 3, 10 })
        {
            Assert.Equal(PunchOutcome.Slipped, Outcome(Head, (_, t) => new FighterInput(SlipLeftPressed: t == active - offset)));
            Assert.Equal(PunchOutcome.Slipped, Outcome(Head, (_, t) => new FighterInput(SlipRightPressed: t == active - offset)));
            Assert.Equal(PunchOutcome.Landed, Outcome(Body, (_, t) => new FighterInput(SlipLeftPressed: t == active - offset)));
        }

        Assert.Equal(PunchOutcome.Missed, Outcome(Head, (_, t) => t >= press - 5 ? new FighterInput(MoveAxis: -1) : default));
        Assert.Equal(PunchOutcome.Blocked, Outcome(Body, (_, _) => new FighterInput(GuardHeld: true)));
    }

    [Fact]
    public void ThePunchRateIsAboutARealBoutsAndAGuardingPlayerBlocksEverything()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            foreach (var guarding in new[] { false, true })
            {
                var frames = Run(NewBout(new SeededRandom(seed)), 10800, (_, _) => new FighterInput(GuardHeld: guarding));
                var perMinute = frames.Count(f => IsPress(f.CpuInput)) / 3.0;
                _output.WriteLine($"seed {seed} guard {guarding}: {perMinute:0.0} CPU punches per minute");
                Assert.InRange(perMinute, 12, 36);
                if (guarding)
                {
                    var outcomes = frames.Where(f => f.CpuOutcome is not null).Select(f => f.CpuOutcome!.Value).ToList();
                    Assert.Contains(PunchOutcome.Blocked, outcomes);
                    Assert.All(outcomes, o => Assert.True(o is PunchOutcome.Blocked or PunchOutcome.Missed));
                }
            }
        }
    }

    [Fact]
    public void EveryRecoverHasACounterWindowAndAttacksAreSpacedOut()
    {
        var window = Ai.BackOffMinFrames + Ai.PauseMinFrames - Ai.GuardFrames;
        var spacing = Ai.BackOffMinFrames + Ai.PauseMinFrames + Ai.TellFrames;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var frames = Run(NewBout(new SeededRandom(seed)), 10800);
            var lastAttackEnd = -1;
            var recovers = 0;
            for (var i = 1; i < frames.Count; i++)
            {
                if (frames[i].State == AiState.Recover && frames[i - 1].State != AiState.Recover)
                {
                    recovers++;
                    Assert.All(frames.Skip(i).Take(window), f => Assert.False(f.CpuInput.GuardHeld));
                    Assert.All(frames.Skip(i).TakeWhile(f => f.State == AiState.Recover), f => Assert.False(IsPress(f.CpuInput)));
                    lastAttackEnd = frames[i - 1].State == AiState.Attack ? frames[i].Tick : lastAttackEnd;
                }

                if (IsPress(frames[i].CpuInput) && frames[i].State == AiState.Attack && frames[i - 1].State != AiState.Attack && lastAttackEnd > 0)
                {
                    Assert.True(frames[i].Tick - lastAttackEnd >= spacing, $"attacks only {frames[i].Tick - lastAttackEnd} ticks apart");
                }
            }

            Assert.True(recovers > 20);
        }
    }

    [Theory]
    [InlineData(22, PunchOutcome.Landed)]
    [InlineData(52, PunchOutcome.Landed)]
    [InlineData(53, PunchOutcome.Blocked)]
    public void APlayerPunchIsLandedInTheCounterWindowAndBlockedOnceTheGuardIsUp(int activeIndex, PunchOutcome expected)
    {
        // Recover with back-off 20 and pause 45: the guard is held from index B + P - guardFrames = 50, and blocks from that + raiseFrames.
        var first = Run(NewBout(new ScriptedRandom(Jab, Head, Low, Low, High)), 320);
        var recoverStart = first.First(f => f.State == AiState.Recover).Tick;
        var guardIndex = Ai.BackOffMinFrames + Ai.PauseMaxFrames - Ai.GuardFrames;
        Assert.Equal(53, guardIndex + Moves.GuardRaiseFrames);
        var punchTick = recoverStart + activeIndex - Moves.Get(FighterState.Jab).StartupFrames;
        var frames = Run(NewBout(new ScriptedRandom(Jab, Head, Low, Low, High)), recoverStart + activeIndex, (_, t) =>
            t == punchTick ? new FighterInput(JabPressed: true) : t >= recoverStart && t < punchTick ? new FighterInput(MoveAxis: 1) : default);
        Assert.Equal(expected, frames[^1].PlayerOutcome);
    }
}
