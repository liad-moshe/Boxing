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
}

/// <summary>
/// What the brain may look at on one tick (rule B3 step 3): numbers only, never a fighter or a geometry query (rule P1). <c>Gap</c> is the root gap
/// computed once for this tick; the player's values are those after the player's tick; <c>PlayerPunchLanded</c> is true when a player punch landed
/// on the CPU on the previous tick. The CPU values are those after the CPU's own previous tick.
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
    bool PlayerPunchLanded);

/// <summary>
/// The CPU's decisions, one call per bout tick (docs/specs/ai-opponent.md Part A). It waits, walks in to the engage gap, holds there (Stalk), rolls to
/// attack, shows a tell, throws one plan of jabs and crosses, backs off and waits out a cooldown; a player punch that lands on it while it is not
/// attacking sends it to Recover. It walks toward the player (MoveAxis +1 in its own mirrored coordinates) and never on a tick the player is in a
/// punch (walk freeze, rule B4). It never presses guard or a slip in step 1b.
/// </summary>
public sealed class AiBrain
{
    private const double GapEpsilon = 1e-9;

    private readonly AiTuning _tuning;
    private int _waitTicks;
    private int _stalkTicks;
    private bool _rollPassed;
    private int _tellTicks;
    private int _punchesPressed;
    private int _recoverTicks;
    private int _recoverTick;
    private bool _hasRecovered;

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
        if (State == AiState.Wait && ++_waitTicks > _tuning.StartDelayFrames)
        {
            State = AiState.Approach;
        }

        // A5: a player punch that landed last tick sends a brain that is not attacking (or backing off already) to Recover.
        if (view.PlayerPunchLanded && State is AiState.Approach or AiState.Stalk or AiState.Tell)
        {
            EnterRecover(view.Tick);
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
