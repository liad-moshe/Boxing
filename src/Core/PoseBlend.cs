namespace Boxing.Core;

/// <summary>
/// How far each pose is blended in, 0 (the build's guard pose) to 1 (full), derived from the fighter's
/// state, phase, frame and stance. The Godot adapter turns these into part positions using the data file's
/// <see cref="VisualTuning"/> offsets. Idle is exactly all zero. Arms are anatomical (the boxer's own left and
/// right); the stance only decides which one a punch drives and which way the torso turns, so a
/// southpaw pose is the orthodox pose reflected (left and right swapped, turns negated).
/// </summary>
/// <param name="LeftExtend">Left glove punch extension.</param>
/// <param name="RightExtend">Right glove punch extension.</param>
/// <param name="TorsoTurn">Signed cross torso turn, -1..1: positive brings the right shoulder forward (orthodox cross), negative the left (southpaw cross).</param>
/// <param name="Guard">Both gloves raised and inward.</param>
/// <param name="Slip">Upper-body dip, lean and shoulder turn (not mirrored by stance: the side is the boxer's own).</param>
/// <param name="SlipSide">Which side the slip leans to; None when not slipping.</param>
/// <param name="HookTurnDeg">The hook or uppercut torso turn in degrees (issue #27 steps 2 and 3), already scaled by the blend and mirrored by stance, with the sign convention of <see cref="TorsoTurn"/> x the cross turn: the rear hook the same way as the cross, the lead hook the opposite way; 0 for every other move.</param>
/// <param name="HookArc">The hook's outward glove arc as a share of its full width, 4b(1-b) in Startup (b = the blend), exactly 0 on every other tick and for every other move.</param>
public readonly record struct PoseBlend(
    double LeftExtend,
    double RightExtend,
    double TorsoTurn,
    double Guard,
    double Slip,
    EvadeSide SlipSide,
    double HookTurnDeg = 0,
    double HookArc = 0)
{
    public static PoseBlend From(PlayerFighter fighter, MoveSet moves, Stance stance)
    {
        switch (fighter.State)
        {
            case FighterState.GuardRaising:
                return new PoseBlend(0, 0, 0, fighter.GuardFrame / (double)moves.GuardRaiseFrames, 0, EvadeSide.None);
            case FighterState.Guarding:
                return new PoseBlend(0, 0, 0, 1, 0, EvadeSide.None);
            case FighterState.Jab:
            case FighterState.Cross:
            case FighterState.LeadHook:
            case FighterState.RearHook:
            case FighterState.LeadUppercut:
            case FighterState.RearUppercut:
                return Punch(fighter, moves, stance);
            case FighterState.SlipLeft:
                return new PoseBlend(0, 0, 0, 0, Amount(fighter), EvadeSide.Left);
            case FighterState.SlipRight:
                return new PoseBlend(0, 0, 0, 0, Amount(fighter), EvadeSide.Right);
            default:
                return default;
        }
    }

    /// <summary>
    /// The signed full-scale torso turn of a punch in degrees, mirrored by stance (positive = the sense of the orthodox cross): the cross and the rear hook
    /// turn one way, the lead hook the other, the jab not at all; the rear uppercut turns like the cross, the lead uppercut the other way.
    /// </summary>
    public static double FullTurnDeg(FighterState punch, VisualTuning visual, Stance stance) => StanceRules.MirrorSign(stance) * punch switch
    {
        FighterState.Cross => visual.CrossTorsoTurnDeg,
        FighterState.RearHook => visual.RearHookTorsoTurnDeg,
        FighterState.LeadHook => -visual.LeadHookTorsoTurnDeg,
        FighterState.RearUppercut => visual.RearUppercutTorsoTurnDeg,
        FighterState.LeadUppercut => -visual.LeadUppercutTorsoTurnDeg,
        _ => 0.0,
    };

    /// <summary>The hook's outward arc share 4b(1-b) at the startup blend <paramref name="blend"/> (0 at rest and at full blend).</summary>
    public static double ArcShare(double blend) => 4 * blend * (1 - blend);

    private static PoseBlend Punch(PlayerFighter fighter, MoveSet moves, Stance stance)
    {
        var amount = Amount(fighter);
        var left = StanceRules.PunchSide(fighter.State, stance) == BodySide.Left ? amount : 0;
        var right = StanceRules.PunchSide(fighter.State, stance) == BodySide.Right ? amount : 0;
        var turn = fighter.State == FighterState.Cross ? amount * StanceRules.MirrorSign(stance) : 0;
        var isHook = fighter.State is FighterState.LeadHook or FighterState.RearHook;
        var isUppercut = fighter.State is FighterState.LeadUppercut or FighterState.RearUppercut;
        var hookTurn = isHook || isUppercut ? amount * FullTurnDeg(fighter.State, moves.Visual, stance) : 0;
        var arc = isHook && fighter.Phase == MovePhase.Startup ? ArcShare(amount) : 0;
        return new PoseBlend(left, right, turn, 0, 0, EvadeSide.None, hookTurn, arc);
    }

    /// <summary>Ramps up through Startup, holds 1 through Active, eases back down through Recovery (never exactly 0 until Idle).</summary>
    private static double Amount(PlayerFighter fighter)
    {
        var recovery = fighter.RecoveryFrames; // longer for a whiffed power punch (slice F4), so the pose eases back over the longer length
        var frame = fighter.PhaseFrame;
        return fighter.Phase switch
        {
            MovePhase.Startup => frame / (double)fighter.StartupFrames,
            MovePhase.Active => 1.0,
            _ => (recovery - frame + 1) / (double)(recovery + 1),
        };
    }
}
