using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Per-tick source for the idle opponent's footwork (issue #14) and its hit reaction (issue #21). The opponent has no AI yet, so it only bounces
/// in place: each physics tick it feeds the pure footwork a free-running tick counter (started <c>idle.opponentPhaseOffsetFrames</c> ahead of the
/// player's, so the two bounces are not in lockstep) and poses the opponent. When the player's punch lands it also plays the pure
/// <see cref="HitReaction"/> on top, a visual offset of the upper body only. It also owns the <see cref="GuardOpen"/> state (issue #22): the fight controller
/// calls <see cref="GuardTick"/> once per tick right after the player's tick, and the arms are posed again with the new amounts. It changes nothing about
/// the fight and never writes the root or the legs.
/// </summary>
public partial class OpponentController : Node
{
    private FighterFootwork _footwork = null!;
    private FighterAnimator _animator = null!;
    private HitReaction _reaction = null!;
    private GuardOpen _guard = null!;
    private GuardOpenTuning _guardTuning = null!;
    private Vector3 _shift;
    private ReactionPose? _lastReaction;
    private FightController? _fight;
    private ContactImpact? _pending;
    private float _height;
    private float _facing;
    private int _tick;
    private int _offset;
    private bool _footworkShown;
    private bool _reactionShown;
    private bool _guardShown;

    /// <summary>The tick number the bounce used on the last physics tick, including the phase offset (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>The upper body as posed on the last physics tick, in the struck boxer's own forward coordinates (what the attacker's glove aims at).</summary>
    public StruckPose Struck { get; private set; }

    /// <summary>The hit reaction amounts of the last physics tick (smoke and tests).</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>The guard-open amounts (head pose, body pose) of the last guard tick (smoke and tests).</summary>
    public (double Head, double Body) GuardAmounts => (_guard.HeadOpen, _guard.BodyOpen);

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D root, FighterDef opponent, FighterRoster roster, MoveSet moves, FootworkTuning footwork, Stance stance, HitReactionTuning hit)
    {
        _footwork = new FighterFootwork(root, opponent, roster, moves, footwork, stance, -1f);
        _animator = new FighterAnimator(root, opponent, roster, moves, -1f, stance);
        _reaction = new HitReaction(hit.Reaction);
        _guardTuning = hit.GuardOpen;
        _guard = new GuardOpen(hit.GuardOpen);
        _offset = footwork.Idle.OpponentPhaseOffsetFrames;
        _height = (float)(roster.BaseHeight * opponent.Look.HeightScale);
        _facing = -1f;

        // Run before the player's controller so the punch it plans this tick sees this tick's pose; a hit then starts the next tick (one tick of latency).
        ProcessPhysicsPriority = -1;
    }

    /// <summary>Listens to the player's landed punches. Call before adding the node to the tree.</summary>
    public void Watch(FightController fight)
    {
        _fight = fight;
        fight.ImpactLanded += OnImpact;
    }

    public override void _ExitTree()
    {
        if (_fight is not null)
        {
            _fight.ImpactLanded -= OnImpact;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_pending is { } impact)
        {
            _reaction.Register(impact.Kind, impact.Part, impact.GloveSide, impact.AttackerFacing);
            _pending = null;
        }

        var hit = _reaction.Step();
        ReactionPose? reaction = hit.HeadPitchDeg != 0 || hit.HeadYawDeg != 0 || hit.TorsoPitchDeg != 0 || hit.RockBackH != 0 ? hit : null;
        LastReaction = hit;

        LastFootworkTick = _tick + _offset;
        _lastReaction = reaction;
        _shift = Vector3.Zero;
        if (FootworkSwitch.Enabled)
        {
            _shift = _footwork.Tick(0.0, default, LastFootworkTick);
        }

        Pose();
        var shift = _shift;
        Struck = new StruckPose((_facing * shift.X) - (hit.RockBackH * _height), shift.Y, hit.TorsoPitchDeg, hit.HeadPitchDeg);
        _tick++;
    }

    /// <summary>
    /// The struck guard of this tick (issue #22): called once per physics tick by the fight controller right after the player's tick (so there is no order lag),
    /// with the landing punch that started on this tick (kind and struck part) if any, and whether the player is in a landing punch. Opens, steps once and
    /// poses the arms again if an amount changed (the pose is stateless: the inputs of this tick's own pass are posed again with the new amounts).
    /// </summary>
    public void GuardTick((ContactKind Kind, StruckPart Part)? start, bool inLandingPunch)
    {
        var before = GuardAmounts;
        if (start is { } s)
        {
            _guard.Open(s.Kind, s.Part);
        }

        _guard.Step(inLandingPunch);
        if (GuardAmounts != before)
        {
            Pose();
        }
    }

    /// <summary>Poses the opponent from the inputs of this tick's footwork and reaction and the current guard amounts, in every footwork branch.</summary>
    private void Pose()
    {
        var (head, body) = GuardAmounts;
        GuardOpenInput? open = head > 0 || body > 0 ? new GuardOpenInput(head, body, _guardTuning) : null;
        if (FootworkSwitch.Enabled)
        {
            _footworkShown = true;
            _animator.Apply(default, _shift, _footwork.Lean, null, _lastReaction, guardOpen: open);
        }
        else if (_lastReaction is not null || open is not null)
        {
            _animator.Apply(default, default, null, null, _lastReaction, guardOpen: open);
        }
        else if (_footworkShown || _reactionShown || _guardShown)
        {
            _footwork.Restore();
            _animator.Apply(default);
            _footworkShown = false;
        }

        _guardShown = open is not null;
        _reactionShown = _lastReaction is not null;
    }

    private void OnImpact(ContactImpact impact)
    {
        if (HitReactionSwitch.Enabled)
        {
            _pending = impact;
        }
    }
}
