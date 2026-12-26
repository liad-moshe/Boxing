using System.Collections.Generic;

namespace Boxing.Core;

/// <summary>The brain's own states (not <see cref="FighterState"/>). Defend comes in step 3.</summary>
public enum AiState
{
    Wait,
    Approach,
    Stalk,
    Tell,
    Attack,
    Recover,
    Defend,
}

/// <summary>
/// What the brain may look at on one tick (rule B3 step 3): numbers only, never a fighter or a geometry query (rule P1). <c>Gap</c> is the root gap
/// computed once for this tick; the player's values are those after the player's tick; <c>PlayerPunchLanded</c> is true when a player punch landed
/// on the CPU on the previous tick. The CPU values are those after the CPU's own previous tick. <c>PlayerWhiffing</c> (slice F4 R6): the player is in the
/// longer Recovery of a whiffed power punch. <c>CpuCanCounter</c> (R6): the CPU's fighter can start defence.counterPunch now, so a press on this tick starts it.
/// </summary>
public readonly record struct AiView(
    double Gap,
    FighterState CpuState,
    MovePhase CpuPhase,
    int CpuPhaseFrame,
    FighterState PlayerState,
    MovePhase PlayerPhase,
    int PlayerPhaseFrame,
    PunchTarget? PlayerTarget,
    int Tick,
    bool PlayerPunchLanded,
    bool PlayerWhiffing = false,
    bool CpuCanCounter = true);

/// <summary>
/// The CPU's decisions, one call per bout tick (docs/specs/ai-opponent.md Part A). It waits, walks in to the engage gap, holds there (Stalk), rolls to
/// attack, shows a tell, throws one plan of jabs and crosses, backs off and waits out a cooldown; a player punch that lands on it while it is not
/// attacking sends it to Recover. It walks toward the player (MoveAxis +1 in its own mirrored coordinates) and never on a tick the player is in a
/// punch (walk freeze, rule B4). From step 3 it also reads each player punch once and sometimes guards, slips and counters (Part D): it learns of a punch
/// from the player's state in two consecutive views (a punch's first Startup tick), so the bout gives it nothing more than the numbers of the view.
/// </summary>
public sealed class AiBrain
{
    private const double GapEpsilon = 1e-9;

    /// <summary>A player punch to read: the tick to read it on, its kind and the height it is aimed at.</summary>
    private readonly record struct PendingRead(int Tick, FighterState Kind, PunchTarget Target);

    private readonly AiTuning _tuning;
    private readonly Queue<PendingRead> _reads = new();
    private FighterState _lastPlayerState;
    private MovePhase _lastPlayerPhase;
    private int _lastPlayerFrame;
    private bool _hasDefended;
    private int _defenceTick;
    private int _guardTicks;
    private FighterState _slip;
    private int _counterTick;
    private int _waitTicks;
    private int _stalkTicks;
    private bool _rollPassed;
    private int _tellTicks;
    private int _punchesPressed;
    private int _recoverTicks;
    private int _recoverTick;
    private bool _hasRecovered;

    // Slice F4 R6: the one tick on which the current whiff of the player is checked, or null.
    private int? _punishTick;
    private bool _playerWasWhiffing;

    public AiBrain(AiTuning tuning)
    {
        _tuning = tuning;
        Random = new AiRandom(tuning.RandomSeed);
    }

    public AiState State { get; private set; }

    /// <summary>The plan chosen when the latest tell began (kept until the next one); null before the first.</summary>
    public AiPlan? Plan { get; private set; }

    /// <summary>The brain's generator, seeded from randomSeed. It draws only at the roll (one per think tick) and when a tell begins (one for the plan).</summary>
    public AiRandom Random { get; }

    /// <summary>The plan for a number in [0, 1): plans are taken in file order, each with a share of the total weight.</summary>
    public static AiPlan ChoosePlan(IReadOnlyList<AiPlan> plans, double r)
    {
        var total = 0.0;
        foreach (var plan in plans)
        {
            total += plan.Weight;
        }

        var target = r * total;
        var sum = 0.0;
        foreach (var plan in plans)
        {
            sum += plan.Weight;
            if (target < sum)
            {
                return plan;
            }
        }

        return plans[^1];
    }

    public FighterInput Decide(AiView view)
    {
        NotePlayerPunch(view);
        NotePlayerWhiff(view);
        if (State == AiState.Wait && ++_waitTicks > _tuning.StartDelayFrames)
        {
            State = AiState.Approach;
        }

        // A5: a player punch that landed last tick sends a brain that is not attacking (or backing off already) to Recover.
        if (view.PlayerPunchLanded && State is AiState.Approach or AiState.Stalk or AiState.Tell)
        {
            EnterRecover(view.Tick);
        }

        // D1 to D4: the defence. A read can start one (the read tick's input is returned at once); a running one holds the guard or waits for its counter.
        var due = DueRead(view.Tick);
        if (State == AiState.Defend)
        {
            if (Defending(view) is { } defending)
            {
                return defending;
            }
        }
        else if (due is { } read && Read(view, read) is { } defence)
        {
            return defence;
        }

        // Slice F4 R6: after the defence read of the same tick, the one check of a whiffed power punch.
        if (view.Tick == _punishTick && Punish(view) is { } punish)
        {
            return punish;
        }

        if (State == AiState.Attack)
        {
            // The plan is over when the fighter is free again (or a press expired unstarted): Recover starts on this very tick.
            if (view.CpuState == FighterState.Idle)
            {
                EnterRecover(view.Tick);
            }
            else if (FollowUpDue(view))
            {
                return Press(Plan!.Punches[_punchesPressed++]);
            }
        }
        else if (State == AiState.Tell && ++_tellTicks > _tuning.TellFrames)
        {
            State = AiState.Attack;
            _punchesPressed = 1;
            return Press(Plan!.Punches[0]);
        }

        if (State == AiState.Recover)
        {
            if (_recoverTicks < _tuning.BackOffFrames)
            {
                _recoverTicks++;
                return new FighterInput(MoveAxis: MoveSet.IsPunch(view.PlayerState) ? 0 : -1);
            }

            State = AiState.Approach;
        }

        var enteredStalk = false;
        if (State == AiState.Approach && view.Gap <= _tuning.EngageGapM + GapEpsilon)
        {
            State = AiState.Stalk;
            _stalkTicks = 0;
            _rollPassed = false;
            enteredStalk = true;
        }
        else if (State == AiState.Stalk && view.Gap > _tuning.EngageGapM + _tuning.ReengageMarginM)
        {
            State = AiState.Approach;
            _rollPassed = false;
        }

        if (State == AiState.Stalk && !enteredStalk)
        {
            if (_rollPassed)
            {
                // A2/A3: the roll of the last tick passed, so the tell starts now with one draw for the plan.
                _rollPassed = false;
                Plan = ChoosePlan(_tuning.Plans, Random.Next());
                State = AiState.Tell;
                _tellTicks = 1;
            }
            else if (++_stalkTicks % _tuning.ThinkIntervalFrames == 0 && CooldownOver(view.Tick))
            {
                _rollPassed = Random.Next() < _tuning.AttackChance;
            }
        }

        return new FighterInput(MoveAxis: State == AiState.Approach && !MoveSet.IsPunch(view.PlayerState) ? 1 : 0);
    }

    /// <summary>A punch of the player starts on the first Startup tick of a punch state (a flow punch's first tick is later than frame 1, a repeated punch follows Recovery).</summary>
    private void NotePlayerPunch(AiView view)
    {
        var started = MoveSet.IsPunch(view.PlayerState) && view.PlayerPhase == MovePhase.Startup
            && !(_lastPlayerState == view.PlayerState && _lastPlayerPhase == MovePhase.Startup && _lastPlayerFrame < view.PlayerPhaseFrame);
        if (started)
        {
            _reads.Enqueue(new PendingRead(view.Tick + _tuning.ReactDelayFrames, view.PlayerState, view.PlayerTarget ?? PunchTarget.Head));
        }

        _lastPlayerState = view.PlayerState;
        _lastPlayerPhase = view.PlayerPhase;
        _lastPlayerFrame = view.PlayerPhaseFrame;
    }

    /// <summary>Slice F4 R6: the first tick of a player's WhiffRecovery (W) sets the check for tick W + aiPunishDelayFrames; a whiff that ends first is forgotten.</summary>
    private void NotePlayerWhiff(AiView view)
    {
        if (!view.PlayerWhiffing)
        {
            _punishTick = null;
        }
        else if (!_playerWasWhiffing)
        {
            _punishTick = view.Tick + _tuning.PunishDelayFrames;
        }

        _playerWasWhiffing = view.PlayerWhiffing;
    }

    /// <summary>Slice F4 R6: a free brain and fighter in reach of the counter punch draw one number; below the chance the brain enters Recover and presses it to the head.</summary>
    private FighterInput? Punish(AiView view)
    {
        if (_tuning.PunishChance <= 0
            || State is not (AiState.Approach or AiState.Stalk or AiState.Recover)
            || view.CpuState is not (FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding)
            || !view.CpuCanCounter
            || view.Gap > _tuning.PunishReachM + GapEpsilon
            || Random.Next() >= _tuning.PunishChance)
        {
            return null;
        }

        EnterRecover(view.Tick);
        return Press(new ChainPunch(_tuning.CounterPunch, PunchTarget.Head));
    }

    private PendingRead? DueRead(int tick)
    {
        PendingRead? due = null;
        while (_reads.Count > 0 && _reads.Peek().Tick <= tick)
        {
            var read = _reads.Dequeue();
            due = read.Tick == tick ? read : due;
        }

        return due;
    }

    /// <summary>D1: the one read of a punch. Eligible (free brain, free fighter, punch in reach, cooldown over) it draws one number and maybe starts a guard or a slip (D2, D3).</summary>
    private FighterInput? Read(AiView view, PendingRead read)
    {
        // A brain whose chances are both 0 (tests and the smoke switch defence off this way) can never defend, so it draws nothing: its draws stay those of step 1b.
        if (_tuning.GuardChance + _tuning.SlipChance <= 0
            || State is not (AiState.Approach or AiState.Stalk or AiState.Recover)
            || view.CpuState is not (FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding)
            || !_tuning.PunchReachM.TryGetValue(read.Kind, out var reach) || view.Gap > reach + GapEpsilon
            || (_hasDefended && view.Tick - _defenceTick < _tuning.DefenceCooldownFrames))
        {
            return null;
        }

        var r = Random.Next();
        var head = read.Target == PunchTarget.Head;
        if (r < _tuning.GuardChance && head)
        {
            Begin(view.Tick);
            _guardTicks = 1;
            _slip = FighterState.Idle;
            _counterTick = 0;
            return new FighterInput(GuardHeld: true);
        }

        if (r < _tuning.GuardChance + _tuning.SlipChance && head && read.Kind is FighterState.Jab or FighterState.Cross)
        {
            Begin(view.Tick);
            _guardTicks = 0;
            _slip = Random.Next() < 0.5 ? FighterState.SlipLeft : FighterState.SlipRight;
            _counterTick = Random.Next() < _tuning.CounterChance ? view.Tick + _tuning.SlipCounterPressTicks[_slip] : 0;
            return new FighterInput(SlipLeftPressed: _slip == FighterState.SlipLeft, SlipRightPressed: _slip == FighterState.SlipRight);
        }

        return null;
    }

    private void Begin(int tick)
    {
        State = AiState.Defend;
        _hasDefended = true;
        _defenceTick = tick;
        _rollPassed = false;
    }

    /// <summary>The running defence: the guard is held for guardHoldFrames ticks, a slip waits for its counter tick (D3); then back to Stalk (the gap rule runs on this same tick) or, after a counter, to Recover.</summary>
    private FighterInput? Defending(AiView view)
    {
        if (_slip == FighterState.Idle ? _guardTicks < _tuning.GuardHoldFrames : view.CpuState == _slip)
        {
            _guardTicks++;
            if (_counterTick == view.Tick)
            {
                EnterRecover(view.Tick);
                return Press(new ChainPunch(_tuning.CounterPunch, PunchTarget.Head));
            }

            return new FighterInput(GuardHeld: _slip == FighterState.Idle);
        }

        State = AiState.Stalk;
        _stalkTicks = 0;
        _rollPassed = false;
        return null;
    }

    private bool CooldownOver(int tick) => !_hasRecovered || tick - _recoverTick >= _tuning.CooldownFrames;

    private void EnterRecover(int tick)
    {
        State = AiState.Recover;
        _recoverTicks = 0;
        _recoverTick = tick;
        _hasRecovered = true;
        _rollPassed = false;
    }

    /// <summary>A4: the next punch of the plan is pressed on (first Recovery tick of the punch before + followUpDelayFrames).</summary>
    private bool FollowUpDue(AiView view)
    {
        if (Plan is null || _punchesPressed >= Plan.Punches.Count || view.CpuState != Plan.Punches[_punchesPressed - 1].Move)
        {
            return false;
        }

        // The view shows the tick before this one. With a delay of 0 the press is the first Recovery tick itself: the last Active tick of the view.
        return _tuning.FollowUpDelayFrames == 0
            ? view.CpuPhase == MovePhase.Active && _tuning.PunchActiveFrames.TryGetValue(view.CpuState, out var active) && view.CpuPhaseFrame == active
            : view.CpuPhase == MovePhase.Recovery && view.CpuPhaseFrame == _tuning.FollowUpDelayFrames;
    }

    private static FighterInput Press(ChainPunch punch) => new(
        JabPressed: punch.Move == FighterState.Jab,
        CrossPressed: punch.Move == FighterState.Cross,
        BodyHeld: punch.Target == PunchTarget.Body);
}
