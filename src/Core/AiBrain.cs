using System;

namespace Boxing.Core;

public enum AiState
{
    Start,
    Approach,
    Measure,
    Attack,
    Recover,
}

public enum AiPlan
{
    Jab,
    Cross,
    OneTwo,
}

/// <summary>What the AI sees of the player: the state at the end of an earlier tick (perception delay), in world X.</summary>
public readonly record struct PlayerSnapshot(double X, FighterState State, MovePhase Phase, int PhaseFrame, PunchTarget? Target, bool IsBlocking);

/// <summary>A read-only view of the AI's own fighter (no delay). WorldX is the fighter's X in world coordinates.</summary>
public readonly record struct OwnView(FighterState State, MovePhase Phase, int PhaseFrame, double WorldX)
{
    public bool IsFree => State is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding;
}

/// <summary>
/// The AI's state machine (docs/specs/ai-opponent.md Design 3, step 1: Start, Approach, Measure, Attack, Recover). Pure and deterministic: every roll is one
/// call of the random source, and the only output is the per-tick <see cref="FighterInput"/> a keyboard would give; the brain never touches a fighter.
/// </summary>
public sealed class AiBrain
{
    private readonly AiTuning _t;
    private readonly MoveSet _moves;
    private readonly IRandomSource _random;
    private readonly Func<FighterState, double, double>? _headReachLimit;
    private int _count;
    private int _wait;
    private int _backOff;
    private int _recoverTicks;
    private int _stage;
    private double? _attackGap;

    public AiBrain(AiTuning tuning, MoveSet moves, IRandomSource random, Func<FighterState, double, double>? headReachLimit = null)
    {
        _t = tuning;
        _moves = moves;
        _random = random;
        _headReachLimit = headReachLimit;
    }

    public AiState State { get; private set; } = AiState.Start;

    public AiPlan Plan { get; private set; }

    /// <summary>True when the plan's punches go to the body.</summary>
    public bool PlanBody { get; private set; }

    /// <summary>
    /// One tick. <paramref name="seen"/> is the delayed player snapshot, <paramref name="own"/> the AI's fighter as it ended the last tick, and
    /// <paramref name="wasHit"/> is true on the tick after a player punch landed on it.
    /// </summary>
    public FighterInput Think(PlayerSnapshot seen, OwnView own, bool wasHit)
    {
        if (wasHit && State is AiState.Approach or AiState.Measure or AiState.Attack)
        {
            EnterRecover();
        }

        var gap = own.WorldX - seen.X;
        _attackGap = null;
        if (State == AiState.Start)
        {
            if (_count < _t.IdleFrames)
            {
                _count++;
                return default;
            }

            EnterApproach();
        }

        if (State == AiState.Recover && _count >= _recoverTicks)
        {
            EnterApproach();
        }

        if (State == AiState.Approach && gap <= MaxAttackGap() && gap <= AttackGap(gap))
        {
            State = AiState.Measure;
            _count = 0;
            _wait = Draw(_t.MeasureMinFrames, _t.MeasureMaxFrames);
        }

        var inTell = State == AiState.Measure && _count >= _wait - _t.TellFrames;
        if (State == AiState.Measure && !inTell && (gap > MaxAttackGap() + _t.RangeSlackM || gap > AttackGap(gap) + _t.RangeSlackM))
        {
            State = AiState.Approach;
        }

        if (State == AiState.Measure && _count >= _wait)
        {
            State = AiState.Attack;
            _count = 0;
            _stage = 0;
        }

        if (State == AiState.Attack && _count >= 1 && own.IsFree && _stage > 0)
        {
            EnterRecover();
        }

        var i = _count++;
        switch (State)
        {
            case AiState.Approach:
                return new FighterInput(MoveAxis: 1);
            case AiState.Attack:
                return AttackInput(own);
            case AiState.Recover:
                return new FighterInput(MoveAxis: i < _backOff ? -1 : 0, GuardHeld: i >= _recoverTicks - _t.GuardFrames);
            default:
                return default;
        }
    }

    private FighterInput AttackInput(OwnView own)
    {
        if (_stage == 0)
        {
            _stage = Plan == AiPlan.OneTwo ? 1 : 2;
            return Plan == AiPlan.Cross ? new FighterInput(CrossPressed: true, BodyHeld: PlanBody) : new FighterInput(JabPressed: true, BodyHeld: PlanBody);
        }

        // The cross of a One-Two is pressed on the first tick the jab is in Recovery (the view is one tick old, so on the last Active tick it shows).
        var jab = _moves.Get(FighterState.Jab);
        if (_stage == 1 && own.State == FighterState.Jab && (own.Phase == MovePhase.Recovery || (own.Phase == MovePhase.Active && own.PhaseFrame == jab.ActiveFrames)))
        {
            _stage = 2;
            return new FighterInput(CrossPressed: true, BodyHeld: PlanBody);
        }

        return default;
    }

    private void EnterApproach()
    {
        State = AiState.Approach;
        var sum = _t.JabWeight + _t.CrossWeight + _t.OneTwoWeight;
        var pick = _random.Next() * sum;
        Plan = pick < _t.JabWeight ? AiPlan.Jab : pick < _t.JabWeight + _t.CrossWeight ? AiPlan.Cross : AiPlan.OneTwo;
        PlanBody = _random.Next() < _t.BodyChance;
        _attackGap = null;
        _count = 0;
    }

    private void EnterRecover()
    {
        State = AiState.Recover;
        _backOff = Draw(_t.BackOffMinFrames, _t.BackOffMaxFrames);
        _recoverTicks = _backOff + Draw(_t.PauseMinFrames, _t.PauseMaxFrames);
        _count = 0;
    }

    /// <summary>The largest gap the plan's first punch can be thrown from (its reach minus approach.insideReachM): the attack gap is never more, so a far gap needs no head-reach query.</summary>
    private double MaxAttackGap() => _moves.Get(Plan == AiPlan.Cross ? FighterState.Cross : FighterState.Jab).ReachM - _t.InsideReachM;

    /// <summary>
    /// The gap at which the plan's first punch is thrown: its reach (for a head punch no more than the head-reach limit) minus approach.insideReachM.
    /// The head-reach query is costly, so it is asked at most once per tick (the plan does not change inside one tick after the Approach entry).
    /// </summary>
    private double AttackGap(double perceivedGap)
    {
        if (_attackGap is { } known)
        {
            return known;
        }

        var punch = Plan == AiPlan.Cross ? FighterState.Cross : FighterState.Jab;
        var reach = _moves.Get(punch).ReachM;
        if (!PlanBody && _headReachLimit is not null)
        {
            reach = Math.Min(reach, _headReachLimit(punch, perceivedGap));
        }

        _attackGap = reach - _t.InsideReachM;
        return _attackGap.Value;
    }

    private int Draw(int min, int max) => Math.Min(max, min + (int)(_random.Next() * (max - min + 1)));
}
