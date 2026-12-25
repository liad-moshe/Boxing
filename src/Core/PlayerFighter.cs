using System;
using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>
/// One tick of player input. The eight <c>Pressed</c> flags (the hook and uppercut flags are steps 2 and 3 of issue #27 and optional) are true only on the tick of a fresh press
/// (never on key repeat or while held). <c>MoveAxis</c> is -1 (back), 0 or +1 (forward).
/// <c>BodyHeld</c> is the level of the body key (issues #24, #27): read on the tick a punch is pressed (also when the press waits in the input buffer), it aims that punch at the body; false means head.
/// </summary>
public readonly record struct FighterInput(
    int MoveAxis = 0,
    bool GuardHeld = false,
    bool JabPressed = false,
    bool CrossPressed = false,
    bool SlipLeftPressed = false,
    bool SlipRightPressed = false,
    bool BodyHeld = false,
    bool LeadHookPressed = false,
    bool RearHookPressed = false,
    bool LeadUppercutPressed = false,
    bool RearUppercutPressed = false);

/// <summary>
/// The player's move state machine, advanced in whole ticks (60 per second from the data file).
/// A move started on tick N occupies ticks N to N + startup + active + recovery - 1 (a flow punch, see below, is shorter by the flow skip);
/// on the next tick the fighter is free and that tick's input is processed normally. Order inside one tick (issue #27, spec
/// docs/specs/punch-variety-and-pace.md Part S): (1) move timer and move end, (2) guard held or released, (3a) buffer expiry, (3b) the highest-priority
/// fresh press starts if legal now, else is stored in the one-slot buffer (the other presses of the tick are dropped), (3c) otherwise a buffered
/// press that is legal now starts, (4) walking, (5) contact check and combo name.
/// The opponent is a fixed X unless the caller passes a new one each tick (<see cref="Tick(FighterInput, double)"/>, issue #35).
/// </summary>
public sealed class PlayerFighter
{
    private const double ReachEpsilon = 1e-9;

    private readonly MoveSet _moves;
    private double _maxX;
    private readonly List<ChainPunch> _chain = new();
    private int _moveTick;
    private int _tickNumber;
    private bool _contactReported;
    private PunchTarget _target;
    private bool _headReachable = true;

    // Slice F1 (stamina): the extra Startup ticks and the damage multiplier of the condition the current punch started in, latched for the whole punch.
    private int _startupExtra;
    private double _damageMult = 1.0;

    // Slice F4 (overcommit): the extra Recovery ticks of the current punch, fixed on its first Recovery tick when it is a whiff, and what became of its Contact.
    private int _recoveryExtra;
    private bool _whiffRecovery;
    private bool _contactSlipped;

    // The reset of rule C7: the last tick of the window after an uncancelled punch end (0 = none). While _tickNumber <= this, only a named follow-up of
    // the chain's last punch may start; the chain is kept until something else starts.
    private int _resetLastTick;

    // The one-slot input buffer: the latest press that could not start on its own tick.
    private FighterState? _bufferedMove;
    private int _bufferedTick;
    private bool _bufferedBody;

    public PlayerFighter(MoveSet moves, double startX, double opponentX)
    {
        _moves = moves;
        OpponentX = opponentX;
        _maxX = opponentX - moves.MinSeparationM;
        if (startX < moves.MinX || startX > _maxX)
        {
            throw new ArgumentOutOfRangeException(nameof(startX), startX, $"Start X must be between {moves.MinX} and {_maxX}.");
        }

        X = startX;
    }

    public FighterState State { get; private set; } = FighterState.Idle;

    /// <summary>Position along the move's timeline; None unless State is a timed move.</summary>
    public MovePhase Phase
    {
        get
        {
            if (!MoveSet.IsTimedMove(State))
            {
                return MovePhase.None;
            }

            var def = _moves.Get(State);
            if (_moveTick <= StartupFrames)
            {
                return MovePhase.Startup;
            }

            return _moveTick <= StartupFrames + def.ActiveFrames ? MovePhase.Active : MovePhase.Recovery;
        }
    }

    /// <summary>1-based tick inside the current phase; 0 when Phase is None.</summary>
    public int PhaseFrame
    {
        get
        {
            var def = MoveSet.IsTimedMove(State) ? _moves.Get(State) : null;
            return Phase switch
            {
                MovePhase.Startup => _moveTick,
                MovePhase.Active => _moveTick - StartupFrames,
                MovePhase.Recovery => _moveTick - StartupFrames - def!.ActiveFrames,
                _ => 0,
            };
        }
    }

    /// <summary>
    /// The Startup length of the current move in ticks: the move data's, plus the extra ticks of the condition the punch started in (slice F1; slips and
    /// guard never get any). 0 when the state is not a timed move.
    /// </summary>
    public int StartupFrames => MoveSet.IsTimedMove(State) ? _moves.Get(State).StartupFrames + _startupExtra : 0;

    /// <summary>The damage multiplier of the condition the current punch started in (1 when Fresh, with stamina off, or not punching); carried only, applied by slice F2.</summary>
    public double PunchDamageMult => MoveSet.IsPunch(State) ? _damageMult : 1.0;

    /// <summary>The Recovery length of the current move in ticks: the move data's, plus the extra ticks of a whiffed power punch (slice F4 R2). 0 when the state is not a timed move.</summary>
    public int RecoveryFrames => MoveSet.IsTimedMove(State) ? _moves.Get(State).RecoveryFrames + _recoveryExtra : 0;

    /// <summary>The overcommit rules (slice F4), or null when they are off: then no punch is extended, charged or open (R8).</summary>
    public OvercommitTuning? Overcommit { get; set; }

    /// <summary>True from the first Recovery tick of a whiffed power punch to the last tick of its longer Recovery, or until it is cancelled (slice F4 R2).</summary>
    public bool InWhiffRecovery => _whiffRecovery;

    /// <summary>Slice F4 R3: a Landed punch on this boxer now is a Counter: he is in the Startup of a power punch, or in WhiffRecovery.</summary>
    public bool IsOpenToCounter => _whiffRecovery || (IsPowerPunch(State) && Phase == MovePhase.Startup);

    /// <summary>Called by the bout when this tick's Contact was Slipped (slice F4 R1): such a punch is a whiff.</summary>
    internal void NoteSlipped() => _contactSlipped = true;

    /// <summary>The stamina meter (slice F1), or null when stamina is off: then nothing below changes the fight.</summary>
    public Stamina? Stamina { get; set; }

    /// <summary>
    /// True while a <see cref="Bout"/> ticks this fighter: the bout charges the outcome costs and then calls <see cref="SettleStamina"/> itself, so the costs of
    /// a tick all come before its regen. Standalone, the fighter settles its meter at the end of its own tick.
    /// </summary>
    public bool DeferStaminaSettle { get; set; }

    /// <summary>
    /// Ends the tick for the meter: regen (guard multiplier by the state now; the Outside rest multiplier of slice F3 R3 when <paramref name="outsideBand"/> and the state is not a punch),
    /// then the condition. Called by the bout, or by <see cref="Tick(FighterInput)"/> standalone (no band).
    /// </summary>
    public void SettleStamina(bool outsideBand = false) =>
        Stamina?.Settle(State is FighterState.GuardRaising or FighterState.Guarding, outsideBand && !MoveSet.IsPunch(State));

    /// <summary>1-based tick inside GuardRaising (1 to raiseFrames); 0 in every other state.</summary>
    public int GuardFrame { get; private set; }

    public double X { get; private set; }

    /// <summary>Only for <see cref="Bout.PlacePlayerAtGap"/> (test and smoke hook).</summary>
    internal void PlaceAt(double x) => X = x;

    /// <summary>The opponent's position of the latest tick: fixed unless <see cref="Tick(FighterInput, double)"/> moves it (issue #35, rule B1).</summary>
    public double OpponentX { get; private set; }

    public bool IsBlocking => State == FighterState.Guarding;

    public bool IsEvading => IsSlip(State) && Phase == MovePhase.Active;

    public EvadeSide EvadeSide => !IsEvading ? EvadeSide.None : (State == FighterState.SlipLeft ? EvadeSide.Left : EvadeSide.Right);

    /// <summary>The punch contact reported by the latest tick (None on most ticks).</summary>
    public ContactKind Contact { get; private set; }

    /// <summary>
    /// True while the current punch (any phase) is within reach of the opponent: the root-gap inequality of the Contact rule. Read-only; it
    /// changes no rule. The player cannot walk during a punch, so it is fixed from startup tick 1 to the end of the move.
    /// </summary>
    public bool PunchInReach => MoveSet.IsPunch(State) && InReach(State);

    /// <summary>
    /// True while the current punch will land (issue #24): it is in reach and, for a Head punch, the head-reach check said yes on the tick the punch
    /// started (a Body punch, or no check set, always says yes). A Head punch in reach that the glove cannot touch is a short miss: no Contact.
    /// </summary>
    public bool PunchWillLand => PunchInReach && _headReachable;

    /// <summary>
    /// The head-reach check of docs/specs/head-body-punches.md Design 3a: given the punch that starts and the root gap, can the glove still touch the
    /// head? Asked only on the tick a Head punch starts (never for a Body punch), the answer is kept for the whole punch. Null (default): yes.
    /// </summary>
    public Func<FighterState, double, bool>? HeadReach { get; set; }

    /// <summary>
    /// The target of the current punch, latched from <c>BodyHeld</c> on the tick it started (also from a cancel) and kept for every tick of it;
    /// null whenever the state is not a punch. It changes no rule.
    /// </summary>
    public PunchTarget? Target => MoveSet.IsPunch(State) ? _target : null;

    /// <summary>The number of punches in the current chain (a run of punches each started by cancelling the one before); 0 when no punch is being thrown.</summary>
    public int ChainLength => MoveSet.IsPunch(State) ? _chain.Count : 0;

    /// <summary>
    /// The name of the combination the chain completed, on the first Active tick of the punch that completed it (landed or not); null on every
    /// other tick.
    /// </summary>
    public string? ComboName { get; private set; }

    /// <summary>One tick against an opponent that may have moved: this tick's walk bound, reach and Contact use <paramref name="opponentX"/> (rule B1).</summary>
    public void Tick(FighterInput input, double opponentX)
    {
        OpponentX = opponentX;
        _maxX = opponentX - _moves.MinSeparationM;
        Tick(input);
    }

    public void Tick(FighterInput input)
    {
        Contact = ContactKind.None;
        ComboName = null;

        _tickNumber++;

        // (1) Move timer and move end. A punch that plays through its last tick uncancelled starts the reset of rule C7 (this tick is its first).
        if (MoveSet.IsTimedMove(State))
        {
            _moveTick++;
            if (_moveTick > _moves.Get(State).TotalFrames + _startupExtra + _recoveryExtra)
            {
                if (MoveSet.IsPunch(State) && _moves.UnnamedResetFrames > 0)
                {
                    _resetLastTick = _tickNumber + _moves.UnnamedResetFrames - 1;
                }

                State = FighterState.Idle;
                _moveTick = 0;
                _recoveryExtra = 0;
                _whiffRecovery = false;
            }
        }

        // Slice F4 R1 and R2: on the first Recovery tick of a power punch that hit nothing (no Contact, or a Slipped one) the Recovery grows and the extra cost is
        // paid, before this tick's own action cost.
        if (Overcommit is { } overcommit && IsPowerPunch(State) && Phase == MovePhase.Recovery && PhaseFrame == 1 && (!_contactReported || _contactSlipped))
        {
            _recoveryExtra = overcommit.ExtraRecoveryFrames(State);
            _whiffRecovery = true;
            Stamina?.Spend(Stamina.Costs.WhiffExtra);
        }

        // (2) Guard is level-based and only changes while the fighter is free.
        if (IsFree(State))
        {
            UpdateGuard(input.GuardHeld);
        }

        // (3a) A buffered press older than input.bufferFrames is dropped.
        if (_bufferedMove is not null && _tickNumber - _bufferedTick > _moves.InputBufferFrames)
        {
            _bufferedMove = null;
        }

        // (3b) Only the highest-priority fresh press of this tick counts (SlipLeft, SlipRight, Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut): it starts if legal now, else it
        // replaces the buffer slot. Every other press of this tick is dropped.
        var started = false;
        if (FreshPress(input) is { } pressed)
        {
            if (CanStart(pressed, input.BodyHeld))
            {
                Begin(pressed, input.BodyHeld);
                started = true;
            }
            else
            {
                _bufferedMove = pressed;
                _bufferedTick = _tickNumber;
                _bufferedBody = input.BodyHeld;
            }
        }

        // (3c) Nothing started: a buffered press that is legal now starts, with the body level of its press tick.
        if (!started && _bufferedMove is { } waiting && CanStart(waiting, _bufferedBody))
        {
            Begin(waiting, _bufferedBody);
        }

        // (4) Walking, then the bounds every tick.
        if (IsFree(State))
        {
            var step = Math.Sign(input.MoveAxis) * _moves.WalkSpeedMps / _moves.TickRate;
            if (State is FighterState.GuardRaising or FighterState.Guarding)
            {
                step *= _moves.GuardMoveSpeedMultiplier;
            }

            X += step;
        }

        X = Math.Min(Math.Max(X, _moves.MinX), _maxX);

        // (5) Contact: first Active tick of a punch whose reach covers the gap. The combo name comes on that same tick, landed or not.
        if (MoveSet.IsPunch(State) && Phase == MovePhase.Active)
        {
            if (PhaseFrame == 1)
            {
                ComboName = _moves.Combos.Match(_chain)?.Name;
            }

            if (!_contactReported && PunchWillLand)
            {
                _contactReported = true;
                Contact = ContactOf(State);
            }
        }

        if (!DeferStaminaSettle)
        {
            SettleStamina();
        }
    }

    private static FighterState? FreshPress(FighterInput input) =>
        input.SlipLeftPressed ? FighterState.SlipLeft
        : input.SlipRightPressed ? FighterState.SlipRight
        : input.JabPressed ? FighterState.Jab
        : input.CrossPressed ? FighterState.Cross
        : input.LeadHookPressed ? FighterState.LeadHook
        : input.RearHookPressed ? FighterState.RearHook
        : input.LeadUppercutPressed ? FighterState.LeadUppercut
        : input.RearUppercutPressed ? FighterState.RearUppercut
        : null;

    private static ContactKind ContactOf(FighterState punch) => punch switch
    {
        FighterState.Jab => ContactKind.Jab,
        FighterState.Cross => ContactKind.Cross,
        FighterState.LeadHook => ContactKind.LeadHook,
        FighterState.RearHook => ContactKind.RearHook,
        FighterState.LeadUppercut => ContactKind.LeadUppercut,
        _ => ContactKind.RearUppercut,
    };

    /// <summary>This boxer's reach multiplier (slice F3 R2), fixed for the bout by the <see cref="Bout"/>; 1 means the base reach of the move data.</summary>
    public double ReachMult { get; set; } = 1.0;

    /// <summary>The effective reach of a punch kind: the move data's <c>reachM</c> times <see cref="ReachMult"/> (slice F3 R2).</summary>
    public double EffectiveReachM(FighterState punch) => _moves.Get(punch).ReachM * ReachMult;

    private bool InReach(FighterState punch) => OpponentX - X <= EffectiveReachM(punch) + ReachEpsilon;

    private static bool IsSlip(FighterState state) => state is FighterState.SlipLeft or FighterState.SlipRight;

    /// <summary>A power punch is a cross, either hook or either uppercut (slice F4): every punch but the jab.</summary>
    private static bool IsPowerPunch(FighterState state) => MoveSet.IsPunch(state) && state != FighterState.Jab;

    private static bool IsFree(FighterState state) =>
        state is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding;

    private void UpdateGuard(bool held)
    {
        if (!held)
        {
            State = FighterState.Idle;
            GuardFrame = 0;
        }
        else if (State == FighterState.Idle)
        {
            State = FighterState.GuardRaising;
            GuardFrame = 1;
        }
        else if (State == FighterState.GuardRaising)
        {
            GuardFrame++;
            if (GuardFrame > _moves.GuardRaiseFrames)
            {
                State = FighterState.Guarding;
                GuardFrame = 0;
            }
        }
    }

    /// <summary>Whether a press of <paramref name="move"/> could start on this very tick (the legality of a fresh press, including the chain limit).</summary>
    private bool CanStart(FighterState move, bool bodyHeld)
    {
        switch (State)
        {
            case FighterState.Idle:
            case FighterState.GuardRaising:
            case FighterState.Guarding:
                if (IsSlip(move))
                {
                    return true;
                }

                if (State != FighterState.Idle && !_moves.PunchFromGuard)
                {
                    return false;
                }

                // Inside the reset of rule C7 only a named follow-up of the punch that just ended may start.
                return !InReset || IsFollowUp(_chain[^1].Move, move, bodyHeld);
            default:
                var def = _moves.Get(State);
                var open = IsSlip(State)
                    ? Phase == MovePhase.Recovery || (Phase == MovePhase.Active && PhaseFrame >= def.PunchCancelFromActiveFrame)
                    : Phase == MovePhase.Recovery;
                if (!open)
                {
                    return false;
                }

                return IsSlip(move) || IsSlip(State) ? Cancels(State, move) : IsFollowUp(State, move, bodyHeld);
        }
    }

    private bool InReset => _tickNumber <= _resetLastTick;

    /// <summary>
    /// Slice F4 R6: whether a fresh head press of <paramref name="punch"/> (guard let go) on the next tick would start it on that tick. The fighter must be free
    /// now; then only the reset of rule C7 can stop it, unless the punch is a named follow-up there.
    /// </summary>
    internal bool CanStartNextTick(FighterState punch) =>
        IsFree(State) && (_tickNumber + 1 > _resetLastTick || IsFollowUp(_chain[^1].Move, punch, bodyHeld: false));

    private bool Cancels(FighterState from, FighterState move)
    {
        foreach (var target in _moves.Get(from).CancelInto)
        {
            if (target == move)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="move"/> may follow the chain's last punch <paramref name="from"/> now (a cancel of its Recovery, or inside the reset): the hand
    /// rule (cancelInto), the chain cap, and, with combo.namedCancelsOnly, the chain with the new punch (aimed by the press tick's body level) starting a combo entry.
    /// </summary>
    private bool IsFollowUp(FighterState from, FighterState move, bool bodyHeld) =>
        _chain.Count < _moves.MaxChainLength
        && Cancels(from, move)
        && (!_moves.NamedCancelsOnly || _moves.Combos.IsPrefix(_chain, new ChainPunch(move, bodyHeld ? PunchTarget.Body : PunchTarget.Head)));

    /// <summary>Starts a press that is legal now: a slip, or a punch aimed by the body level of its press tick.</summary>
    private void Begin(FighterState move, bool bodyHeld)
    {
        _bufferedMove = null;
        SpendStaminaAndLatchCondition(move);
        var inReset = InReset;
        _resetLastTick = 0;
        if (IsSlip(move))
        {
            _chain.Clear();
            Start(move, 0);
            return;
        }

        // A punch started by cancelling a punch's Recovery, or by a named follow-up inside the reset, joins that punch's chain; from anything else it
        // starts a new one.
        if (!MoveSet.IsPunch(State) && !inReset)
        {
            _chain.Clear();
        }
        _target = bodyHeld ? PunchTarget.Body : PunchTarget.Head;
        _chain.Add(new ChainPunch(move, _target));

        // Flow punch: a chained punch whose chain so far starts a named combination begins part-way through its startup.
        var skip = _chain.Count >= 2 && _moves.Combos.IsPrefix(_chain) ? _moves.FlowSkipFrames : 0;
        Start(move, skip);

        // The head-reach check is asked once, here, for a Head punch only; a Body punch always reaches.
        _headReachable = _target == PunchTarget.Body || HeadReach is null || !InReach(move) || HeadReach(move, OpponentX - X);
    }

    /// <summary>R2 and R5: the condition on this tick (before this action's own cost) decides a punch's extra Startup and carried damage multiplier; then the cost is paid.</summary>
    private void SpendStaminaAndLatchCondition(FighterState move)
    {
        _startupExtra = 0;
        _damageMult = 1.0;
        if (Stamina is not { } stamina)
        {
            return;
        }

        if (!IsSlip(move))
        {
            _startupExtra = stamina.StartupExtraFrames;
            _damageMult = stamina.DamageMult;
        }

        stamina.Spend(stamina.Costs.Of(move));
    }

    private void Start(FighterState move, int skippedStartupFrames)
    {
        State = move;
        _moveTick = 1 + skippedStartupFrames;
        GuardFrame = 0;
        _contactReported = false;
        _contactSlipped = false;
        _recoveryExtra = 0;
        _whiffRecovery = false;
    }
}
