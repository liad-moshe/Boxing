namespace Boxing.Core;

/// <summary>The brain's own states (not <see cref="FighterState"/>). Step 1a has Wait, Approach and Stalk; Tell, Attack, Recover and Defend come in steps 1b and 3.</summary>
public enum AiState
{
    Wait,
    Approach,
    Stalk,
}

/// <summary>
/// What the brain may look at on one tick (rule B3 step 3): numbers only, never a fighter or a geometry query (rule P1). <c>Gap</c> is the root gap
/// computed once for this tick; the player's values are those after the player's tick; <c>PlayerPunchLanded</c> is true when a player punch landed
/// on the CPU on the previous tick.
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
/// The CPU's decisions, one call per bout tick (docs/specs/ai-opponent.md Part A). Step 1a: wait, walk in to the engage gap, hold there and follow a
/// retreating player; it never presses a punch, guard or slip. It walks toward the player (MoveAxis +1 in its own mirrored coordinates) and never
/// on a tick the player is in a punch (walk freeze, rule B4).
/// </summary>
public sealed class AiBrain
{
    private const double GapEpsilon = 1e-9;

    private readonly AiTuning _tuning;
    private int _waitTicks;

    public AiBrain(AiTuning tuning)
    {
        _tuning = tuning;
        Random = new AiRandom(tuning.RandomSeed);
    }

    public AiState State { get; private set; }

    /// <summary>The brain's generator, seeded from randomSeed (no draw is made before step 1b).</summary>
    public AiRandom Random { get; }

    public FighterInput Decide(AiView view)
    {
        if (State == AiState.Wait && ++_waitTicks > _tuning.StartDelayFrames)
        {
            State = AiState.Approach;
        }

        if (State == AiState.Approach && view.Gap <= _tuning.EngageGapM + GapEpsilon)
        {
            State = AiState.Stalk;
        }
        else if (State == AiState.Stalk && view.Gap > _tuning.EngageGapM + _tuning.ReengageMarginM)
        {
            State = AiState.Approach;
        }

        return new FighterInput(MoveAxis: State == AiState.Approach && !MoveSet.IsPunch(view.PlayerState) ? 1 : 0);
    }
}
