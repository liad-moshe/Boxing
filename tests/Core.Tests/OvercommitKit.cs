using System;

namespace Boxing.Core.Tests;

/// <summary>Bouts for the slice F4 tests (issue #55): a CPU that stands still and does only what the test scripts, so every number comes from the data files.</summary>
internal static class OvercommitKit
{
    public static readonly MoveSet Moves = TestData.Moves();
    public static readonly FighterRoster Roster = TestData.Roster();
    public static readonly StaminaTuning StaminaData = TestData.Stamina();
    public static readonly HealthRules HealthData = TestData.Health();
    public static readonly OvercommitTuning Overcommit = TestData.Overcommit();

    /// <summary>The shipped overcommit data with the CPU's punish switched off (the punish has its own tests).</summary>
    public static readonly OvercommitTuning NoPunish = Overcommit with { AiPunishChance = 0 };

    public static readonly AiTuning Still = TestData.AiNoDefence() with { AttackChance = 0 };

    public static readonly FighterState[] PowerPunches =
    {
        FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    public static readonly FighterState[] AllPunches =
    {
        FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut,
    };

    /// <summary>A gap no punch reaches.</summary>
    public const double FarGap = 2.0;

    /// <summary>A gap every punch reaches.</summary>
    public const double NearGap = 0.8;

    /// <summary>A bout at this root gap with stamina and health on; the CPU gets <see cref="Bout.CpuInputOverride"/> = stand still until the test replaces it.</summary>
    public static Bout Bout(double gap, OvercommitTuning? overcommit, AiTuning? ai = null, int playerPower = 5, int playerChin = 5, int cpuPower = 5, int cpuChin = 5)
    {
        var bout = new Bout(
            Moves,
            ai ?? Still,
            -gap / 2,
            gap / 2,
            null,
            new StaminaSetup(StaminaData, 5, 5),
            new HealthSetup(HealthData, playerPower, playerChin, cpuPower, cpuChin),
            null,
            overcommit);
        bout.CpuInputOverride = _ => default;
        return bout;
    }

    /// <summary>
    /// A bout in which one side (the attacker under test, the player when <paramref name="playerThrows"/>) and the other are driven by per-tick scripts (tick 1 first).
    /// </summary>
    public static void Step(Bout bout, ref int tick, bool playerThrows, Func<int, FighterInput> attacker, Func<int, FighterInput> other)
    {
        var next = ++tick;
        bout.CpuInputOverride = _ => playerThrows ? other(next) : attacker(next);
        bout.Tick(playerThrows ? attacker(next) : other(next));
    }

    public static PlayerFighter Thrower(Bout bout, bool playerThrows) => playerThrows ? bout.Player : bout.Cpu;

    public static PlayerFighter Target(Bout bout, bool playerThrows) => playerThrows ? bout.Cpu : bout.Player;
}
