using System;
using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>A CPU punch that landed on the player on one tick: the punch and the height it was aimed at (a blocked or slipped punch is not a hit, see <see cref="Bout.CpuStrike"/>).</summary>
public readonly record struct CpuHit(ContactKind Kind, PunchTarget Target);

/// <summary>The stamina rules of a bout (slice F1): the tuning and the stamina stat of each boxer. A null setup, or <c>Tuning.Enabled</c> false, gives no meters at all.</summary>
public readonly record struct StaminaSetup(StaminaTuning Tuning, int PlayerStat, int CpuStat);

/// <summary>The health rules of a bout (slice F2): the parsed blocks and the power and chin stat of each boxer. A null setup, or <c>Rules.Health.Enabled</c> false, gives no health, no round end and no result.</summary>
public readonly record struct HealthSetup(HealthRules Rules, int PlayerPower, int PlayerChin, int CpuPower, int CpuChin);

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
    private readonly HealthSetup? _health;
    private readonly int _tickRate;
    private readonly RangeTuning? _rangeTuning;

    /// <param name="rangeProbe">Test hook replacing the root-gap computation (player X, CPU world X); null means the plain difference.</param>
    /// <param name="stamina">Slice F1: each boxer's stamina meter (the CPU is under the same rules); null or disabled means none, and the bout is exactly as before F1.</param>
    /// <param name="health">Slice F2: health, punch points, the round clock, KO and the points decision; null or disabled means none, and the bout never ends (exactly as before F2).</param>
    /// <param name="range">Slice F3: the range band, each boxer's live reach and the Outside rest regen; null means none (exactly as before F3). Throws when the CPU's Stalk zone would be Outside (E3).</param>
    public Bout(MoveSet moves, AiTuning ai, double playerX, double opponentX, Func<double, double, double>? rangeProbe = null, StaminaSetup? stamina = null, HealthSetup? health = null, RangeSetup? range = null)
    {
        _tickRate = moves.TickRate;
        var playerReachMult = 1.0;
        var cpuReachMult = 1.0;
        if (range is { } rangeRules)
        {
            rangeRules.Tuning.CheckEngage(ai);
            _rangeTuning = rangeRules.Tuning;
            playerReachMult = rangeRules.Tuning.ReachMult(rangeRules.PlayerReach);
            cpuReachMult = rangeRules.Tuning.ReachMult(rangeRules.CpuReach);
        }

        if (health is { Rules.Health.Enabled: true } rules)
        {
            _health = rules;
            PlayerHealth = new Health(rules.Rules.Health);
            CpuHealth = new Health(rules.Rules.Health);
        }

        Player = new PlayerFighter(moves, playerX, opponentX) { ReachMult = playerReachMult };
        Cpu = new PlayerFighter(moves, -opponentX, -playerX) { ReachMult = cpuReachMult };
        if (stamina is { Tuning.Enabled: true } setup)
        {
            Player.Stamina = new Stamina(setup.Tuning, setup.PlayerStat, moves.TickRate);
            Cpu.Stamina = new Stamina(setup.Tuning, setup.CpuStat, moves.TickRate);
        }

        // Slice F3 R2.4: the defence read compares the gap with the player's effective reach, handed to the brain as plain numbers inside its tuning (the brain still takes only the tuning).
        Brain = new AiBrain(_rangeTuning is null ? ai : ai with { PunchReachM = ScaledReach(ai, playerReachMult) });
        _range = rangeProbe ?? ((player, cpu) => cpu - player);
        Gap = opponentX - playerX;
        Band = _rangeTuning?.PlainBand(Gap);
    }

    private static Dictionary<FighterState, double> ScaledReach(AiTuning ai, double mult)
    {
        var scaled = new Dictionary<FighterState, double>();
        foreach (var (kind, reach) in ai.PunchReachM)
        {
            scaled[kind] = reach * mult;
        }

        return scaled;
    }

    public PlayerFighter Player { get; }

    /// <summary>The CPU's fighter, in mirrored coordinates: its X is minus <see cref="CpuX"/> and its forward is toward the player.</summary>
    public PlayerFighter Cpu { get; }

    public AiBrain Brain { get; }

    /// <summary>The CPU's world X.</summary>
    public double CpuX => -Cpu.X;

    /// <summary>The root gap computed on the latest tick (the tick's one range query).</summary>
    public double Gap { get; private set; }

    /// <summary>The range band of the latest tick (slice F3 R1, from the tick's one range query), or null when range is off. Read-only: it changes no input, position or timing.</summary>
    public RangeBand? Band { get; private set; }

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

    /// <summary>Test and smoke hook: moves the player so that the root gap is exactly <paramref name="gap"/> (walking only moves in 3 cm steps). Nothing in the game calls it.</summary>
    public void PlacePlayerAtGap(double gap) => Player.PlaceAt(CpuX - gap);

    /// <summary>The player's health (slice F2), or null when health is off.</summary>
    public Health? PlayerHealth { get; }

    /// <summary>The CPU's health (slice F2), or null when health is off.</summary>
    public Health? CpuHealth { get; }

    /// <summary>The player's punch points (R6): the weights of his Landed punches.</summary>
    public double PlayerPunchPoints { get; private set; }

    /// <summary>The CPU's punch points (R6).</summary>
    public double CpuPunchPoints { get; private set; }

    /// <summary>How the bout ended (R7, R8), or null while it runs and always when health is off. After it is set <see cref="Tick"/> changes nothing.</summary>
    public BoutResult? Result { get; private set; }

    /// <summary>Bout ticks run so far (the clock counts these, not render frames).</summary>
    public int TicksElapsed => _tick;

    /// <summary>The round length in bout ticks (R4); 0 when health is off.</summary>
    public int RoundTicks => _health is { } h ? h.Rules.BoutEnd.RoundTicks(_tickRate) : 0;

    /// <summary>The seconds left in the round (R4), or null when health is off.</summary>
    public double? RemainingSeconds => _health is null ? null : (double)(RoundTicks - _tick) / _tickRate;

    /// <summary>The clock text M:SS, or null when health is off.</summary>
    public string? ClockText => RemainingSeconds is { } seconds ? BoutReadout.ClockText(seconds) : null;

    /// <summary>The end-of-bout lines (R9), or null while the bout runs or when health is off.</summary>
    public System.Collections.Generic.IReadOnlyList<string>? EndLines => Result is { } result && _health is { } h ? BoutReadout.EndLines(result, h.Rules.Scoring, _tickRate) : null;

    /// <summary>Test and smoke hook: sets both punch-point totals.</summary>
    public void SetPunchPoints(double player, double cpu)
    {
        PlayerPunchPoints = player;
        CpuPunchPoints = cpu;
    }

    public void Tick(FighterInput playerInput)
    {
        if (Result is not null)
        {
            // R7: nothing moves after the end. The strikes of the end tick are cleared so adapters do not read them twice.
            PlayerStrike = null;
            CpuStrike = null;
            CpuHit = null;
            return;
        }

        _tick++;
        Player.DeferStaminaSettle = true;
        Cpu.DeferStaminaSettle = true;
        Player.Tick(playerInput, CpuX);
        Gap = _range(Player.X, CpuX);
        if (_rangeTuning is { } tuning && Band is { } band)
        {
            Band = tuning.Next(band, Gap);
        }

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

        if (_health is { } rules)
        {
            ResolveHealth(rules);
        }

        var outside = Band == RangeBand.Outside;
        Player.SettleStamina(outside);
        Cpu.SettleStamina(outside);
        Player.DeferStaminaSettle = false;
        Cpu.DeferStaminaSettle = false;
    }

    /// <summary>Slice F2 R5 steps 2, 3 and 5: damage and punch points of this tick's Landed punches (both boxers' strikes), the KO check, then the clock and the time-up decision.</summary>
    private void ResolveHealth(HealthSetup setup)
    {
        var health = setup.Rules.Health;
        var scoring = setup.Rules.Scoring;
        if (PlayerStrike is { Outcome: HitOutcome.Landed } byPlayer)
        {
            CpuHealth!.Lose(health.Damage(byPlayer.Kind, byPlayer.Target, setup.PlayerPower, setup.CpuChin, Player.PunchDamageMult));
            PlayerPunchPoints += scoring.Weight(byPlayer.Kind, byPlayer.Target);
        }

        if (CpuStrike is { Outcome: HitOutcome.Landed } byCpu)
        {
            PlayerHealth!.Lose(health.Damage(byCpu.Kind, byCpu.Target, setup.CpuPower, setup.PlayerChin, Cpu.PunchDamageMult));
            CpuPunchPoints += scoring.Weight(byCpu.Kind, byCpu.Target);
        }

        var playerDown = PlayerHealth!.IsEmpty;
        var cpuDown = CpuHealth!.IsEmpty;
        if (playerDown || cpuDown)
        {
            var winner = playerDown && cpuDown ? BoutWinner.None : playerDown ? BoutWinner.Cpu : BoutWinner.Player;
            Result = new BoutResult(winner, winner == BoutWinner.None ? BoutMethod.DoubleKo : BoutMethod.Ko, _tick, 0, 0, PlayerPunchPoints, CpuPunchPoints);
        }
        else if (_tick >= RoundTicks)
        {
            var (playerCard, cpuCard) = scoring.Card(PlayerPunchPoints, CpuPunchPoints);
            var winner = playerCard == cpuCard ? BoutWinner.None : playerCard > cpuCard ? BoutWinner.Player : BoutWinner.Cpu;
            Result = new BoutResult(winner, BoutMethod.Decision, _tick, playerCard, cpuCard, PlayerPunchPoints, CpuPunchPoints);
        }
    }

    private static Strike? Resolve(PlayerFighter attacker, PlayerFighter defender) =>
        attacker.Contact != ContactKind.None && attacker.Target is { } target
            ? new Strike(attacker.Contact, target, HitRules.Decide(attacker.Contact, target, defender.IsBlocking, defender.IsEvading))
            : null;
}
