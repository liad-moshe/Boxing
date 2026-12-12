using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// The landed-punch look of one attacker (issues #21, #24), shared by the player and the CPU: while its punch will land, the plan that stops the glove on
/// the struck boxer as it is posed right now (reaction included); from the contact tick, the glove squash. A punch that will not land only gets the
/// vertical glove move toward the height it would have aimed at. Moved out of FightController unchanged so the opponent's punches look the same.
/// </summary>
public sealed class AttackLook
{
    private readonly PlayerFighter _fighter;
    private readonly FighterAnimator _animator;
    private readonly PunchContact _contact;
    private readonly MoveSet _moves;
    private readonly Stance _stance;
    private readonly HitReactionTuning _hit;
    private readonly Func<StruckPose> _struck;
    private readonly double _height;
    private readonly double _width;
    private readonly int _facing;
    private int _ticksSinceContact = -1;
    private BodySide _squashSide;
    private Vector3 _upperOffset;
    private readonly System.Collections.Generic.Dictionary<FighterState, double> _lastLimit = new();

    /// <param name="struck">The struck boxer's upper body as posed on its last tick.</param>
    /// <param name="facing">+1 if the attacker faces +X, -1 if -X.</param>
    public AttackLook(PlayerFighter fighter, FighterAnimator animator, PunchContact contact, MoveSet moves, Stance stance, double height, double width, HitReactionTuning hit, Func<StruckPose> struck, int facing)
    {
        _fighter = fighter;
        _animator = animator;
        _contact = contact;
        _moves = moves;
        _stance = stance;
        _height = height;
        _width = width;
        _hit = hit;
        _struck = struck;
        _facing = facing;
    }

    /// <summary>The contact plan of the last tick, or null when the punch is out of reach or the look is off; a short head miss has a (capped) plan too.</summary>
    public PunchPlan? LastPlan { get; private set; }

    /// <summary>Raised on the tick a punch that Landed (outcome, not just reach) has its plan: the struck boxer's reaction listens.</summary>
    public event Action<ContactImpact>? ImpactLanded;

    /// <summary>One tick: <paramref name="offset"/> is the attacker's upper-body offset, <paramref name="landed"/> whether the punch's outcome on this tick is Landed.</summary>
    public (LandingPunch? Landing, GloveSquashState? Squash, double MissLift, UppercutShape? MissDip) Tick(Vector3 offset, PoseBlend blend, bool landed)
    {
        _upperOffset = offset;
        if (!HitReactionSwitch.Enabled)
        {
            LastPlan = null;
            _ticksSinceContact = -1;
            return (null, null, 0.0, null);
        }

        var struck = _struck();
        LandingPunch? landing = null;
        var missLift = 0.0;
        UppercutShape? missDip = null;
        LastPlan = null;
        if (_fighter.Target is { } target && !_fighter.PunchInReach)
        {
            missLift = _contact.MissLiftM(_animator.RestArm(StanceRules.PunchSide(_fighter.State, _stance)), struck, target, _height, IsUppercut(_fighter.State));
            missDip = HookStyleOf(_fighter.State, StanceRules.PunchSide(_fighter.State, _stance), 0.0)?.Up;
        }

        if (_fighter.PunchInReach)
        {
            var side = StanceRules.PunchSide(_fighter.State, _stance);
            var yaw = PoseBlend.FullTurnDeg(_fighter.State, _moves.Visual, _stance);
            var hook = HookStyleOf(_fighter.State, side, blend.HookArc);
            var gap = _fighter.OpponentX - _fighter.X;
            var plan = _contact.Plan(_animator.RestArm(side), gap, struck, new UpperState(yaw, new Vec3(offset.X, offset.Y, offset.Z)), _fighter.Target ?? PunchTarget.Head, hook);
            hook = hook?.WithPlan(plan);
            landing = new LandingPunch(_contact, plan, new Clearance(gap, struck), hook);
            LastPlan = plan;
            if (landed && _fighter.Contact != ContactKind.None && _fighter.PunchWillLand)
            {
                _ticksSinceContact = 0;
                _squashSide = side;
                ImpactLanded?.Invoke(new ContactImpact(_fighter.Contact, plan.Part, side, _facing));
            }
        }

        GloveSquashState? squash = null;
        if (_ticksSinceContact >= 0)
        {
            var c = _hit.Contact;
            var total = c.SquashAttackFrames + c.SquashHoldFrames + c.SquashReturnFrames;
            squash = new GloveSquashState(_squashSide, GloveSquash.Scale(c, _ticksSinceContact));
            _ticksSinceContact = _ticksSinceContact + 1 >= total ? -1 : _ticksSinceContact + 1;
        }

        return (landing, squash, missLift, missDip);
    }

    /// <summary>
    /// The head-reach check of docs/specs/head-body-punches.md Design 3a, asked by <see cref="PlayerFighter"/> once on the tick a Head punch starts:
    /// can the glove still touch the struck boxer's head at this root gap? Uses its pose of this tick and the upper-body offset of the last tick.
    /// A rule, not a look: it is supplied whether or not <see cref="HitReactionSwitch"/> is on.
    /// </summary>
    public bool CanReachHead(FighterState move, double gap) => gap <= HeadReachLimit(move) + 1e-9;

    /// <summary>The root gap up to which a Head punch of this kind can touch the struck boxer's head right now (head-body-punches.md Design 3a; smoke and tests).</summary>
    public double HeadReachLimit(FighterState move)
    {
        // Asked every tick by the CPU brain: last tick's answer for this move makes it two plans instead of a scan (the result is the same).
        _lastLimit.TryGetValue(move, out var near);
        var limit = ComputeHeadReachLimit(move, near == 0 ? null : near);
        _lastLimit[move] = limit;
        return limit;
    }

    private double ComputeHeadReachLimit(FighterState move, double? near)
    {
        var yaw = PoseBlend.FullTurnDeg(move, _moves.Visual, _stance);
        var side = StanceRules.PunchSide(move, _stance);
        return _contact.HeadReachLimit(
            _animator.RestArm(side),
            _struck(),
            new UpperState(yaw, new Vec3(_upperOffset.X, _upperOffset.Y, _upperOffset.Z)),
            _moves.MinSeparationM,
            _moves.Get(move).ReachM,
            HookStyleOf(move, side, 0.0),
            near);
    }

    /// <summary>
    /// The bent-arm shape of the punch for this tick (null for the straights): a hook's cap, elbow hint and outward arc (Design H), or an uppercut's cap, elbow hint below the glove,
    /// chin aim and dip-and-rise path (Design U; the path only shapes the Startup of the punch being thrown, and the plan's height is added once the plan is solved).
    /// </summary>
    private HookStyle? HookStyleOf(FighterState move, BodySide side, double arcShare)
    {
        if (IsUppercut(move))
        {
            var arm = _animator.RestArm(side);
            return HookStyle.ForUppercut(_moves.Visual, _height, arm.UpperLength, _contact.LegalFloorY(arm, _struck()), move == _fighter.State && _fighter.Phase == MovePhase.Startup);
        }

        return move is FighterState.LeadHook or FighterState.RearHook
            ? HookStyle.For(_moves.Visual, _height, _width, arcShare, _animator.RestArm(side).UpperLength)
            : null;
    }

    private static bool IsUppercut(FighterState move) => move is FighterState.LeadUppercut or FighterState.RearUppercut;
}
