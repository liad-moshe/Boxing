using System;
using System.Collections.Generic;
using System.Linq;

namespace Boxing.Core.Tests;

/// <summary>A random source that returns the scripted numbers in order, then <see cref="Fallback"/>.</summary>
internal sealed class ScriptedRandom : IRandomSource
{
    private readonly Queue<double> _values;

    public ScriptedRandom(params double[] values)
    {
        _values = new Queue<double>(values);
    }

    public double Fallback { get; init; } = 0.5;

    public double Next() => _values.Count > 0 ? _values.Dequeue() : Fallback;
}

/// <summary>One recorded tick of a bout: what the player and the brain did.</summary>
internal sealed record AiFrame(int Tick, AiState State, FighterInput PlayerInput, FighterInput CpuInput, PunchOutcome? PlayerOutcome, PunchOutcome? CpuOutcome, double Gap);

internal static class AiRig
{
    // Plan rolls against the shipped weights 5 / 3 / 2, target rolls against bodyChance 0.25, draw rolls at both ends of a range.
    public const double Jab = 0.1;
    public const double Cross = 0.6;
    public const double OneTwo = 0.9;
    public const double Body = 0.1;
    public const double Head = 0.9;
    public const double Low = 0.0;
    public const double High = 0.999;

    public static FighterRoster Roster => TestData.Roster();

    public static Bout NewBout(IRandomSource random, AiTuning? ai = null, Func<FighterState, double, double>? limit = null) =>
        new(TestData.Moves(), Roster.PlayerX, Roster.OpponentX, ai ?? TestData.Ai(), random, limit);

    /// <summary>Runs <paramref name="ticks"/> ticks; <paramref name="player"/> gets the bout and the tick number (1-based) and returns the player's input.</summary>
    public static List<AiFrame> Run(Bout bout, int ticks, Func<Bout, int, FighterInput>? player = null)
    {
        var frames = new List<AiFrame>();
        for (var t = 1; t <= ticks; t++)
        {
            var input = player?.Invoke(bout, t) ?? default;
            var gapBefore = bout.OpponentWorldX - bout.Player.X;
            bout.Tick(input);
            frames.Add(new AiFrame(t, bout.Brain!.State, input, bout.OpponentInput, bout.PlayerOutcome, bout.OpponentOutcome, gapBefore));
        }

        return frames;
    }

    /// <summary>The tick of the AI's first press against a passive player, for the given plan roll.</summary>
    public static int FirstPressTick(double plan) =>
        Run(NewBout(new ScriptedRandom(plan, Head, Low, Low, Low)), 190).First(f => IsPress(f.CpuInput)).Tick;

    public static bool IsPress(FighterInput i) => i.JabPressed || i.CrossPressed;

    public static double AttackGap(MoveSet m, AiTuning t, bool cross) => m.Get(cross ? FighterState.Cross : FighterState.Jab).ReachM - t.InsideReachM;
}
