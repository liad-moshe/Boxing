namespace Boxing.Core;

/// <summary>What a punch did on its first Active tick (docs/specs/ai-opponent.md Design 4).</summary>
public enum PunchOutcome
{
    Missed,
    Slipped,
    Blocked,
    Landed,
}

/// <summary>The outcome table, shared by both fighters: it reads only the attacker's and the defender's flags.</summary>
public static class PunchOutcomes
{
    /// <summary>True on the first Active tick of a punch, the tick its outcome is decided.</summary>
    public static bool IsFirstActiveTick(PlayerFighter fighter) =>
        MoveSet.IsPunch(fighter.State) && fighter.Phase == MovePhase.Active && fighter.PhaseFrame == 1;

    /// <summary>Missed if the punch will not land; Slipped if the defender evades a straight to the head; Blocked if it is guarding; else Landed.</summary>
    public static PunchOutcome Resolve(PlayerFighter attacker, PlayerFighter defender)
    {
        if (!attacker.PunchWillLand)
        {
            return PunchOutcome.Missed;
        }

        if (defender.IsEvading && attacker.State is FighterState.Jab or FighterState.Cross && attacker.Target == PunchTarget.Head)
        {
            return PunchOutcome.Slipped;
        }

        return defender.IsBlocking ? PunchOutcome.Blocked : PunchOutcome.Landed;
    }
}
