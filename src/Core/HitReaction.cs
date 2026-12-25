using System;

namespace Boxing.Core;

/// <summary>The part of the struck boxer a landed glove meets (chosen at the glove's height, see <see cref="BodySurface"/>).</summary>
public enum StruckPart
{
    Head,
    Neck,
    Torso,
}

/// <summary>A landed punch as the struck boxer's reaction needs it: the punch kind, the part struck, the striking glove, which way the attacker faces and the Counter factor on the peaks (slice F4).</summary>
public readonly record struct ContactImpact(ContactKind Kind, StruckPart Part, BodySide GloveSide, int AttackerFacing, double PeakMult = 1.0);

/// <summary>
/// The struck boxer's reaction amounts for one tick. HeadPitchDeg tips the head back about the base of the skull, TorsoPitchDeg leans the upper
/// body back about the waist (both away from the attacker), RockBackH slides the upper body back (fraction of the struck boxer's H).
/// HeadYawDeg is signed: positive turns the nose toward world +Z. AwayX is the world X direction away from the attacker (its facing; 0 before any hit).
/// </summary>
public readonly record struct ReactionPose(double HeadPitchDeg, double HeadYawDeg, double TorsoPitchDeg, double RockBackH, double AwayX);

/// <summary>
/// Pure hit reaction (issue #21): per-channel smoothstep envelope (rise, hold, fall to exactly 0), with stacking. A new landed punch while a
/// reaction runs sets each channel's new peak to min(current amount + that punch's peak, stackCapShare x the cross's full peak) and restarts the
/// rise from the current amount, so no amount ever jumps. The yaw is kept as two non-negative channels (nose toward +Z / toward -Z) so
/// hits from different gloves stack without the face snapping from one side to the other. Call <see cref="Register"/> then <see cref="Step"/> once per tick.
/// </summary>
public sealed class HitReaction
{
    private const int Pitch = 0;
    private const int YawPlus = 1;
    private const int YawMinus = 2;
    private const int Torso = 3;
    private const int Rock = 4;

    private readonly ReactionTuning _t;
    private readonly double[] _from = new double[5];
    private readonly double[] _peak = new double[5];
    private readonly double[] _value = new double[5];
    private int _attack;
    private int _hold;
    private int _return;
    private int _steps;
    private double _awayX;

    public HitReaction(ReactionTuning tuning)
    {
        _t = tuning;
    }

    /// <summary>True from <see cref="Register"/> until the last tick of the envelope has been stepped.</summary>
    public bool IsActive { get; private set; }

    /// <param name="gloveSide">The striking glove (anatomical side of the attacker; its lane is -Z x facing for the left glove).</param>
    /// <param name="attackerFacing">+1 if the attacker faces +X, -1 if it faces -X.</param>
    /// <param name="peakMult">Slice F4 R4: every peak amount of the punch is multiplied by this (a Counter), before the stack cap; 1 for an ordinary hit.</param>
    public void Register(ContactKind kind, StruckPart part, BodySide gloveSide, int attackerFacing, double peakMult = 1.0)
    {
        var p = kind switch
        {
            ContactKind.Jab => _t.Jab,
            ContactKind.LeadHook or ContactKind.RearHook => _t.Hook,
            ContactKind.LeadUppercut or ContactKind.RearUppercut => _t.Uppercut,
            _ => _t.Cross,
        };
        var share = part == StruckPart.Torso ? _t.BodyHitHeadShare : 1.0;
        var noseToPlusZ = (gloveSide == BodySide.Left) == (attackerFacing > 0);
        var punch = new double[5];
        punch[Pitch] = p.HeadPitchDeg * share;
        punch[noseToPlusZ ? YawPlus : YawMinus] = p.HeadYawDeg * share;
        punch[Torso] = p.TorsoPitchDeg;
        punch[Rock] = p.RockBackH;

        var cross = _t.Cross;
        var caps = new[] { cross.HeadPitchDeg, cross.HeadYawDeg, cross.HeadYawDeg, cross.TorsoPitchDeg, cross.RockBackH };
        for (var i = 0; i < 5; i++)
        {
            _from[i] = _value[i];
            _peak[i] = Math.Max(_from[i], Math.Min(_from[i] + (punch[i] * peakMult), _t.StackCapShare * caps[i]));
        }

        _attack = p.AttackFrames;
        _hold = p.HoldFrames;
        _return = p.ReturnFrames;
        _steps = 0;
        _awayX = attackerFacing;
        IsActive = true;
    }

    /// <summary>Advances one tick. The first step after <see cref="Register"/> is the first tick of the rise.</summary>
    public ReactionPose Step()
    {
        if (!IsActive)
        {
            return new ReactionPose(0, 0, 0, 0, _awayX);
        }

        _steps++;
        for (var i = 0; i < 5; i++)
        {
            _value[i] = Amount(i);
        }

        if (_steps >= _attack + _hold + _return)
        {
            IsActive = false;
        }

        return new ReactionPose(_value[Pitch], _value[YawPlus] - _value[YawMinus], _value[Torso], _value[Rock], _awayX);
    }

    private static double Smooth(double u) => u * u * (3 - (2 * u));

    private double Amount(int i)
    {
        if (_steps <= _attack)
        {
            return _from[i] + ((_peak[i] - _from[i]) * Smooth((double)_steps / _attack));
        }

        if (_steps <= _attack + _hold)
        {
            return _peak[i];
        }

        return _steps <= _attack + _hold + _return ? _peak[i] * (1 - Smooth((double)(_steps - _attack - _hold) / _return)) : 0.0;
    }
}

/// <summary>The punching glove's squash along its own axis on impact (issue #21). Tick 0 is the contact tick.</summary>
public static class GloveSquash
{
    /// <summary>Length of the glove along its axis as a share of its built length (1 = built).</summary>
    public static double Scale(ContactTuning t, int ticksSinceContact)
    {
        var n = ticksSinceContact + 1;
        double amount;
        if (n < 1)
        {
            amount = 0;
        }
        else if (n <= t.SquashAttackFrames)
        {
            amount = Smooth((double)n / t.SquashAttackFrames);
        }
        else if (n <= t.SquashAttackFrames + t.SquashHoldFrames)
        {
            amount = 1;
        }
        else
        {
            var k = n - t.SquashAttackFrames - t.SquashHoldFrames;
            amount = k <= t.SquashReturnFrames ? 1 - Smooth((double)k / t.SquashReturnFrames) : 0;
        }

        return 1 - ((1 - t.SquashShare) * amount);
    }

    private static double Smooth(double u) => u * u * (3 - (2 * u));
}
