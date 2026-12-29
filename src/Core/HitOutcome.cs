namespace Boxing.Core;

/// <summary>What became of a punch that reached its target (docs/specs/ai-opponent.md Part H).</summary>
public enum HitOutcome
{
    /// <summary>The punch hit: the struck boxer reacts and the hit text shows.</summary>
    Landed,

    /// <summary>The defender's held guard stopped a punch to the head (H1).</summary>
    Blocked,

    /// <summary>The defender's slip window evaded a jab or cross to the head (H2).</summary>
    Slipped,
}

/// <summary>A punch that reached its target on one tick, its aim and what became of it. <c>Counter</c> (slice F4 R3): a Landed punch on a boxer who was open to it.</summary>
public readonly record struct Strike(ContactKind Kind, PunchTarget Target, HitOutcome Outcome, bool Counter = false);

/// <summary>The hit-outcome rule of Part H, the same for both boxers. Pure: it reads the defender's state after both fighters ticked.</summary>
public static class HitRules
{
    /// <summary>
    /// H1 Blocked: the defender is blocking (Guarding; GuardRaising does not) and the target is the head, any punch. H2 Slipped: not blocked, the defender is
    /// evading (a slip's Active window) and the punch is a jab or cross to the head. H3 Landed: everything else.
    /// </summary>
    public static HitOutcome Decide(ContactKind kind, PunchTarget target, bool blocking, bool evading)
    {
        if (target != PunchTarget.Head)
        {
            return HitOutcome.Landed;
        }

        if (blocking)
        {
            return HitOutcome.Blocked;
        }

        return evading && kind is ContactKind.Jab or ContactKind.Cross ? HitOutcome.Slipped : HitOutcome.Landed;
    }
}
