using System;
using System.Collections.Generic;
using System.Globalization;

namespace Boxing.Core;

public enum BoutWinner
{
    None,
    Player,
    Cpu,
}

public enum BoutMethod
{
    Ko,
    DoubleKo,
    Decision,
}

/// <summary>How a bout ended (R7, R8): winner, method, the end tick, the round card (0 and 0 on a KO, the round is not scored) and both punch-point totals.</summary>
public readonly record struct BoutResult(BoutWinner Winner, BoutMethod Method, int EndTick, int PlayerRoundPoints, int CpuRoundPoints, double PlayerPunchPoints, double CpuPunchPoints);

/// <summary>The texts of the health HUD (R9): the clock and the end-of-bout lines. Pure strings, so the Godot HUD only places labels.</summary>
public static class BoutReadout
{
    /// <summary>The remaining time as M:SS, seconds rounded up (3:00 at the start, 0:00 only at time-up).</summary>
    public static string ClockText(double remainingSeconds) => Minutes((int)Math.Ceiling(Math.Max(0, remainingSeconds) - 1e-9));

    /// <summary>The time elapsed at the end tick as M:SS (seconds rounded down).</summary>
    public static string ElapsedText(int endTick, int tickRate) => Minutes(endTick / tickRate);

    /// <summary>The three end lines of the R9 table.</summary>
    public static IReadOnlyList<string> EndLines(BoutResult result, ScoringTuning scoring, int tickRate)
    {
        const string Menu = "Esc: menu";
        if (result.Method != BoutMethod.Decision)
        {
            var head = result.Method == BoutMethod.DoubleKo ? "DOUBLE KO - DRAW" : result.Winner == BoutWinner.Player ? "KO - YOU WIN" : "KO - CPU WINS";
            return new[] { head, $"Round time {ElapsedText(result.EndTick, tickRate)}", Menu };
        }

        var title = result.Winner switch
        {
            BoutWinner.Player => "YOU WIN ON POINTS",
            BoutWinner.Cpu => "CPU WINS ON POINTS",
            _ => "DRAW",
        };
        var card = $"{Math.Max(result.PlayerRoundPoints, result.CpuRoundPoints)}-{Math.Min(result.PlayerRoundPoints, result.CpuRoundPoints)}";
        var format = scoring.WholeWeights ? "0" : "0.0";
        var you = result.PlayerPunchPoints.ToString(format, CultureInfo.InvariantCulture);
        var cpu = result.CpuPunchPoints.ToString(format, CultureInfo.InvariantCulture);
        return new[] { title, $"{card}   Punch points: YOU {you} - CPU {cpu}", Menu };
    }

    private static string Minutes(int seconds) => string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
}
