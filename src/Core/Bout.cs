using System;

namespace Boxing.Core;

/// <summary>A CPU punch that reached the player on one tick: the punch and the height it was aimed at (step 1b: every Contact is Landed).</summary>
public readonly record struct CpuHit(ContactKind Kind, PunchTarget Target);

/// <summary>
/// The fight between the player and the CPU, ticked once per physics tick (docs/specs/ai-opponent.md rule B3). The CPU is a second
/// <see cref="PlayerFighter"/> built from the same <see cref="MoveSet"/> in mirrored coordinates (its X is minus its world X), driven by an
/// <see cref="AiBrain"/>. Order of a tick: player, one root-gap query, brain, CPU. No head-reach check is given to the CPU (rule P1).
/// </summary>
public sealed class Bout
{
    private readonly Func<double, double, double> _range;
    private bool _playerPunchLanded;
    private int _tick;

    /// <param name="rangeProbe">Test hook replacing the root-gap computation (player X, CPU world X); null means the plain difference.</param>
    public Bout(MoveSet moves, AiTuning ai, double playerX, double opponentX, Func<double, double, double>? rangeProbe = null)
    {
        Player = new PlayerFighter(moves, playerX, opponentX);
        Cpu = new PlayerFighter(moves, -opponentX, -playerX);
        Brain = new AiBrain(ai);
        _range = rangeProbe ?? ((player, cpu) => cpu - player);
        Gap = opponentX - playerX;
    }

    public PlayerFighter Player { get; }

    /// <summary>The CPU's fighter, in mirrored coordinates: its X is minus <see cref="CpuX"/> and its forward is toward the player.</summary>
    public PlayerFighter Cpu { get; }

    public AiBrain Brain { get; }

    /// <summary>The CPU's world X.</summary>
    public double CpuX => -Cpu.X;

    /// <summary>The root gap computed on the latest tick (the tick's one range query).</summary>
    public double Gap { get; private set; }

    /// <summary>The input the brain gave the CPU on the latest tick.</summary>
    public FighterInput CpuInput { get; private set; }

    /// <summary>The CPU's punch that landed on the player on the latest tick, or null (the root-gap rule, no head-reach check: rule P1).</summary>
    public CpuHit? CpuHit { get; private set; }

    public void Tick(FighterInput playerInput)
    {
        _tick++;
        Player.Tick(playerInput, CpuX);
        Gap = _range(Player.X, CpuX);
        var view = new AiView(
            Gap, Cpu.State, Cpu.Phase, Cpu.PhaseFrame, Player.State, Player.Phase, Player.PhaseFrame, Player.Target, _tick, _playerPunchLanded);
        CpuInput = Brain.Decide(view);
        Cpu.Tick(CpuInput, -Player.X);

        // Hit outcome (step 2 later): every Contact is Landed today, for both fighters.
        CpuHit = Cpu.Contact != ContactKind.None && Cpu.Target is { } target ? new CpuHit(Cpu.Contact, target) : null;
        _playerPunchLanded = Player.Contact != ContactKind.None;
    }
}
