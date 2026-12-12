using System;

namespace Boxing.Core;

/// <summary>
/// One tick of both fighters (docs/specs/ai-opponent.md Design 2), in a fixed order: the player (against the opponent's position at the end of the last
/// tick), the perception history, the brain (on the player as it was <c>delayFrames</c> ago), the opponent (its own forward axis is the negated world
/// X), then the outcome of every punch on its first Active tick. With no AI tuning the opponent stands still: today's fixed opponent.
/// </summary>
public sealed class Bout
{
    private readonly PlayerSnapshot[]? _history;
    private bool _hitNotice;
    private int _tick;

    /// <param name="playerX">The player's start X (world, faces +X).</param>
    /// <param name="opponentX">The opponent's start X (world, faces -X).</param>
    /// <param name="ai">The AI tuning; null = AI off.</param>
    public Bout(MoveSet moves, double playerX, double opponentX, AiTuning? ai = null, IRandomSource? random = null, Func<FighterState, double, double>? headReachLimit = null)
    {
        Player = new PlayerFighter(moves, playerX, opponentX);
        Opponent = new PlayerFighter(moves, -opponentX, -playerX);
        if (ai is not null)
        {
            Brain = new AiBrain(ai, moves, random ?? throw new ArgumentNullException(nameof(random)), headReachLimit);
            _history = new PlayerSnapshot[ai.DelayFrames + 1];
            Array.Fill(_history, new PlayerSnapshot(playerX, FighterState.Idle, MovePhase.None, 0, null, false));
        }
    }

    public PlayerFighter Player { get; }

    /// <summary>The opponent's fighter, in its own forward coordinates: its X is the negated world X.</summary>
    public PlayerFighter Opponent { get; }

    public AiBrain? Brain { get; }

    public double OpponentWorldX => -Opponent.X;

    /// <summary>The player snapshot the brain read on the last tick (the player as it was <c>delayFrames</c> ticks ago); null with the AI off.</summary>
    public PlayerSnapshot? Seen { get; private set; }

    /// <summary>The input the opponent's fighter got on the last tick.</summary>
    public FighterInput OpponentInput { get; private set; }

    /// <summary>Outcome of the player's punch if it reached its first Active tick on the last tick, else null.</summary>
    public PunchOutcome? PlayerOutcome { get; private set; }

    /// <summary>Outcome of the opponent's punch if it reached its first Active tick on the last tick, else null.</summary>
    public PunchOutcome? OpponentOutcome { get; private set; }

    public void Tick(FighterInput playerInput)
    {
        _tick++;
        Player.OpponentX = OpponentWorldX;
        Player.Tick(playerInput);

        var input = default(FighterInput);
        if (Brain is not null && _history is not null)
        {
            _history[_tick % _history.Length] = new PlayerSnapshot(Player.X, Player.State, Player.Phase, Player.PhaseFrame, Player.Target, Player.IsBlocking);
            var seen = _history[(_tick + 1) % _history.Length];
            Seen = seen;
            input = Brain.Think(seen, new OwnView(Opponent.State, Opponent.Phase, Opponent.PhaseFrame, OpponentWorldX), _hitNotice);
        }

        Opponent.OpponentX = -Player.X;
        Opponent.Tick(input);
        OpponentInput = input;

        // A punch is resolved on its first Active tick and again on the tick its Contact is reported, if that is later (the other fighter walked into reach).
        PlayerOutcome = PunchOutcomes.IsFirstActiveTick(Player) || Player.Contact != ContactKind.None ? PunchOutcomes.Resolve(Player, Opponent) : null;
        OpponentOutcome = PunchOutcomes.IsFirstActiveTick(Opponent) || Opponent.Contact != ContactKind.None ? PunchOutcomes.Resolve(Opponent, Player) : null;
        _hitNotice = PlayerOutcome == PunchOutcome.Landed;
    }
}
