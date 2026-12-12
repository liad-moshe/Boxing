using System;
using System.Collections.Generic;

namespace Boxing.Core.Tests;

/// <summary>
/// A tiny tick driver for the move rules. Ticks are numbered from 1: the first <c>Step</c> is tick 1, as in the spec's examples
/// ("a Jab started on tick 1").
/// </summary>
internal sealed class Sim
{
    public Sim(MoveSet moves, double? gap = null)
    {
        Moves = moves;
        var roster = TestData.Roster();
        Fighter = gap is { } g
            ? new PlayerFighter(moves, roster.OpponentX - g, roster.OpponentX)
            : new PlayerFighter(moves, roster.PlayerX, roster.OpponentX);
    }

    public MoveSet Moves { get; }

    public PlayerFighter Fighter { get; }

    /// <summary>Number of ticks run so far (the number of the tick just run).</summary>
    public int Tick { get; private set; }

    public void Step(FighterInput input = default)
    {
        Fighter.Tick(input);
        Tick++;
    }

    /// <summary>Runs idle-input ticks until <see cref="Tick"/> equals <paramref name="tick"/> (does nothing when already there or past).</summary>
    public void RunTo(int tick)
    {
        while (Tick < tick)
        {
            Step();
        }
    }

    public static FighterInput Press(FighterState move, bool body = false, bool guard = false) => new(
        GuardHeld: guard,
        JabPressed: move == FighterState.Jab,
        CrossPressed: move == FighterState.Cross,
        SlipLeftPressed: move == FighterState.SlipLeft,
        SlipRightPressed: move == FighterState.SlipRight,
        BodyHeld: body,
        LeadHookPressed: move == FighterState.LeadHook,
        RearHookPressed: move == FighterState.RearHook,
        LeadUppercutPressed: move == FighterState.LeadUppercut,
        RearUppercutPressed: move == FighterState.RearUppercut);

    public static bool IsPunch(FighterState state) => MoveSet.IsPunch(state);

    /// <summary>The first tick of a move started on tick <paramref name="start"/> that is in Recovery.</summary>
    public static int FirstRecoveryTick(MoveSet moves, FighterState move, int start, int skip = 0) =>
        start + moves.Get(move).StartupFrames - skip + moves.Get(move).ActiveFrames;

    /// <summary>
    /// Throws a chain, each punch pressed on the first Recovery tick of the one before (L held on the press tick when its flag is set). Returns, per tick run,
    /// what the fighter reported, and the tick on which each punch had its first Active tick.
    /// </summary>
    public static (List<(int Tick, string? Combo)> Reports, List<int> FirstActive, Sim Sim) ThrowChain(MoveSet moves, params (FighterState Move, bool Body)[] punches)
    {
        var sim = new Sim(moves);
        var reports = new List<(int, string?)>();
        var firstActive = new List<int>();
        var index = 0;
        var press = Press(punches[0].Move, punches[0].Body);
        for (var guard = 0; guard < 300; guard++)
        {
            sim.Step(press);
            press = default;
            var f = sim.Fighter;
            reports.Add((sim.Tick, f.ComboName));
            if (f.Phase == MovePhase.Active && f.PhaseFrame == 1)
            {
                firstActive.Add(sim.Tick);
            }

            if (index + 1 < punches.Length && f.State == punches[index].Move && f.Phase == MovePhase.Active && f.PhaseFrame == moves.Get(f.State).ActiveFrames)
            {
                index++;
                press = Press(punches[index].Move, punches[index].Body);
            }

            if (f.State == FighterState.Idle && index + 1 >= punches.Length)
            {
                break;
            }
        }

        return (reports, firstActive, sim);
    }

    /// <summary>The names a chain reported, with the tick each came on.</summary>
    public static List<(int Tick, string Name)> Names(List<(int Tick, string? Combo)> reports)
    {
        var list = new List<(int, string)>();
        foreach (var (tick, combo) in reports)
        {
            if (combo is not null)
            {
                list.Add((tick, combo));
            }
        }

        return list;
    }
}
