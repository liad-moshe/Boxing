using System;

namespace Boxing.Core;

/// <summary>A CPU punch that landed on the player on one tick: the punch and the height it was aimed at (a blocked or slipped punch is not a hit, see <see cref="Bout.CpuStrike"/>).</summary>
public readonly record struct CpuHit(ContactKind Kind, PunchTarget Target);

/// <summary>The stamina rules of a bout (slice F1): the tuning and the stamina stat of each boxer. A null setup, or <c>Tuning.Enabled</c> false, gives no meters at all.</summary>
public readonly record struct StaminaSetup(StaminaTuning Tuning, int PlayerStat, int CpuStat);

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
    /// <param name="stamina">Slice F1: each boxer's stamina meter (the CPU is under the same rules); null or disabled means none, and the bout is exactly as before F1.</param>
    public Bout(MoveSet moves, AiTuning ai, double playerX, double opponentX, Func<double, double, double>? rangeProbe = null, StaminaSetup? stamina = null)
    {
        Player = new PlayerFighter(moves, playerX, opponentX);
        Cpu = new PlayerFighter(moves, -opponentX, -playerX);
        if (stamina is { Tuning.Enabled: true } setup)
        {
            Player.Stamina = new Stamina(setup.Tuning, setup.PlayerStat, moves.TickRate);
            Cpu.Stamina = new Stamina(setup.Tuning, setup.CpuStat, moves.TickRate);
        }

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

    /// <summary>The CPU's punch that landed on the player on the latest tick, or null: only a Landed outcome counts (the root-gap rule, no head-reach check: rule P1).</summary>
    public CpuHit? CpuHit { get; private set; }

    /// <summary>The player's punch that reached the CPU on the latest tick with its outcome (Part H), or null.</summary>
    public Strike? PlayerStrike { get; private set; }

    /// <summary>The CPU's punch that reached the player on the latest tick with its outcome (Part H), or null.</summary>
    public Strike? CpuStrike { get; private set; }

    /// <summary>
    /// Test and smoke hook: when set, the CPU fighter is given this input instead of the brain's. The brain still runs on every tick (it sees the same view and its
    /// state moves as usual), only its input is replaced. Null in the game.
    /// </summary>
    public Func<AiView, FighterInput>? CpuInputOverride { get; set; }

    public void Tick(FighterInput playerInput)
    {
        _tick++;
        Player.DeferStaminaSettle = true;
        Cpu.DeferStaminaSettle = true;
        Player.Tick(playerInput, CpuX);
        Gap = _range(Player.X, CpuX);
        var view = new AiView(
            Gap, Cpu.State, Cpu.Phase, Cpu.PhaseFrame, Player.State, Player.Phase, Player.PhaseFrame, Player.Target, _tick, _playerPunchLanded);
        var decided = Brain.Decide(view);
        CpuInput = CpuInputOverride is { } scripted ? scripted(view) : decided;
        Cpu.Tick(CpuInput, -Player.X);

        // B3 step 5: the outcome of each Contact of this tick, from the defender's state after both fighters ticked (Part H).
        PlayerStrike = Resolve(Player, Cpu);
        CpuStrike = Resolve(Cpu, Player);
        CpuHit = CpuStrike is { Outcome: HitOutcome.Landed } landed ? new CpuHit(landed.Kind, landed.Target) : null;
        _playerPunchLanded = PlayerStrike is { Outcome: HitOutcome.Landed };

        // Slice F1 R2 and R3: the defender whose held guard blocked a punch pays blockedHit on the contact tick; then both meters end the tick (regen, condition).
        if (PlayerStrike is { Outcome: HitOutcome.Blocked })
        {
            Cpu.Stamina?.Spend(Cpu.Stamina.Costs.BlockedHit);
        }

        if (CpuStrike is { Outcome: HitOutcome.Blocked })
        {
            Player.Stamina?.Spend(Player.Stamina.Costs.BlockedHit);
        }

        Player.SettleStamina();
        Cpu.SettleStamina();
        Player.DeferStaminaSettle = false;
        Cpu.DeferStaminaSettle = false;
    }

    private static Strike? Resolve(PlayerFighter attacker, PlayerFighter defender) =>
        attacker.Contact != ContactKind.None && attacker.Target is { } target
            ? new Strike(attacker.Contact, target, HitRules.Decide(attacker.Contact, target, defender.IsBlocking, defender.IsEvading))
            : null;
}
