using System;

namespace Boxing.Core;

/// <summary>The stamina condition of a boxer (T7 of docs/specs/fight-feel-architecture.md).</summary>
public enum StaminaCondition
{
    Fresh,
    Tired,
    Exhausted,
}

/// <summary>The words the HUD shows for a condition.</summary>
public static class StaminaConditionExtensions
{
    public static string Word(this StaminaCondition condition) => condition switch
    {
        StaminaCondition.Tired => "TIRED",
        StaminaCondition.Exhausted => "EXHAUSTED",
        _ => "FRESH",
    };
}

/// <summary>
/// One boxer's stamina meter (slice F1, docs/specs/stamina-condition.md R1, R3, R4). The owner calls <see cref="Spend"/> for every cost of a tick and
/// <see cref="Settle"/> once at the end of the tick: costs of the tick, then regen, then the condition update. The condition after tick t is the one
/// every action that starts on tick t + 1 uses.
/// </summary>
public sealed class Stamina
{
    private const double Epsilon = 1e-9;

    private readonly StaminaTuning _tuning;
    private readonly int _tickRate;
    private int _ticks;
    private int _lastCostTick;

    public Stamina(StaminaTuning tuning, int staminaStat, int tickRate)
    {
        _tuning = tuning;
        _tickRate = tickRate;
        Max = tuning.MaxFor(staminaStat);
        Current = Max;
    }

    public double Max { get; }

    /// <summary>The cost table of the data file (R2).</summary>
    public StaminaCosts Costs => _tuning.Costs;

    public double Current { get; private set; }

    /// <summary>Current / Max, 0 to 1.</summary>
    public double Share => Current / Max;

    public StaminaCondition Condition { get; private set; }

    /// <summary>The damage multiplier of the current condition (1 when Fresh); carried by a punch that starts in it, applied by slice F2.</summary>
    public double DamageMult => Condition switch
    {
        StaminaCondition.Tired => _tuning.TiredDamageMult,
        StaminaCondition.Exhausted => _tuning.ExhaustedDamageMult,
        _ => 1.0,
    };

    /// <summary>Extra Startup ticks a punch that starts in the current condition gets (R5).</summary>
    public int StartupExtraFrames => Condition switch
    {
        StaminaCondition.Tired => _tuning.TiredStartupExtraFrames,
        StaminaCondition.Exhausted => _tuning.ExhaustedStartupExtraFrames,
        _ => 0,
    };

    /// <summary>Pays a cost on the tick in progress (never below 0) and restarts the regen delay, even when the cost is clamped.</summary>
    public void Spend(double cost)
    {
        Current = Math.Max(0, Current - cost);
        _lastCostTick = _ticks + 1;
    }

    /// <summary>
    /// Ends the tick in progress: regen (only once the delay since the last cost is over; x guardRegenMult while <paramref name="guarding"/>, x restRegenMult when
    /// <paramref name="resting"/>: slice F3 R3, the Outside band and not punching), then the condition.
    /// </summary>
    public void Settle(bool guarding, bool resting = false)
    {
        _ticks++;
        if (_lastCostTick == 0 || _ticks - _lastCostTick >= _tuning.RegenDelayFrames)
        {
            Current = Math.Min(Max, Current + _tuning.RegenPerSecond * (guarding ? _tuning.GuardRegenMult : 1.0) * (resting ? _tuning.RestRegenMult : 1.0) / _tickRate);
        }

        Evaluate();
    }

    /// <summary>Test hook: sets the stamina directly (clamped to 0..Max) and updates the condition as the end of a tick would, without a regen.</summary>
    public void Set(double value)
    {
        Current = Math.Min(Max, Math.Max(0, value));
        Evaluate();
    }

    private void Evaluate()
    {
        var share = Share;
        var tired = _tuning.TiredShare;
        var exhausted = _tuning.ExhaustedShare;
        var exit = _tuning.ConditionHysteresis;
        if (share < exhausted - Epsilon)
        {
            Condition = StaminaCondition.Exhausted;
        }
        else if (Condition == StaminaCondition.Exhausted)
        {
            if (share >= tired + exit - Epsilon)
            {
                Condition = StaminaCondition.Fresh;
            }
            else if (share >= exhausted + exit - Epsilon)
            {
                Condition = StaminaCondition.Tired;
            }
        }
        else if (Condition == StaminaCondition.Tired)
        {
            if (share >= tired + exit - Epsilon)
            {
                Condition = StaminaCondition.Fresh;
            }
        }
        else if (share < tired - Epsilon)
        {
            Condition = StaminaCondition.Tired;
        }
    }
}
