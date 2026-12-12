using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Poses and moves the opponent each physics tick (issues #14, #21, #35). The opponent's fighter is the <see cref="Bout"/>'s second fighter (fed by the
/// AI brain, or by nothing with <see cref="AiSwitch"/> off, when it only bounces in place): this node puts its root at the fighter's X, feeds the pure
/// footwork the distance walked and a free-running tick counter (started <c>idle.opponentPhaseOffsetFrames</c> ahead of the player's), poses its arms from
/// the fighter's state like the player's, plays the pure <see cref="HitReaction"/> when the player's punch lands, and gives its own landing punches the
/// same contact look as the player's. It decides nothing: every rule is in Boxing.Core.
/// </summary>
public partial class OpponentController : Node
{
    private FighterFootwork _footwork = null!;
    private FighterAnimator _animator = null!;
    private HitReaction _reaction = null!;
    private Node3D _root = null!;
    private MoveSet _moves = null!;
    private Stance _stance;
    private FighterRoster _roster = null!;
    private Bout _bout = null!;
    private AttackLook _look = null!;
    private FightController? _fight;
    private double _lastX;
    private ContactImpact? _pending;
    private float _height;
    private float _width;
    private float _facing;
    private int _tick;
    private int _offset;
    private bool _footworkShown;

    /// <summary>The tick number the bounce used on the last physics tick, including the phase offset (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>The upper body as posed on the last physics tick, in the struck boxer's own forward coordinates (what the attacker's glove aims at).</summary>
    public StruckPose Struck { get; private set; }

    /// <summary>The hit reaction amounts of the last physics tick (smoke and tests).</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D root, FighterDef opponent, FighterRoster roster, MoveSet moves, FootworkTuning footwork, Stance stance, HitReactionTuning hit)
    {
        _footwork = new FighterFootwork(root, opponent, roster, moves, footwork, stance, -1f);
        _animator = new FighterAnimator(root, opponent, roster, moves, -1f, stance);
        _reaction = new HitReaction(hit.Reaction);
        _offset = footwork.Idle.OpponentPhaseOffsetFrames;
        _height = (float)(roster.BaseHeight * opponent.Look.HeightScale);
        _width = (float)(roster.BaseWidth * opponent.Look.WidthScale);
        _facing = -1f;
        _root = root;
        _moves = moves;
        _stance = stance;
        _roster = roster;

        // Run before the player's controller so the punch it plans this tick sees this tick's pose; a hit then starts the next tick (one tick of latency).
        ProcessPhysicsPriority = -1;
    }

    /// <summary>
    /// Binds the opponent to the bout's second fighter and builds the look of its own punches (they aim at the player's posed surface). Call after the
    /// fight controller's Setup, before adding the node to the tree.
    /// </summary>
    public void Bind(Bout bout, FighterDef player, HitReactionTuning hit, FightController fight)
    {
        _bout = bout;
        _lastX = bout.Opponent.X;
        var contact = new PunchContact(hit.Contact, hit.Aim, BodySurface.Build(_roster.Body, player.Look, _roster.BaseHeight, _roster.BaseWidth), -1.0, _animator.PivotY);
        _look = new AttackLook(bout.Opponent, _animator, contact, _moves, _stance, _height, _width, hit, () => fight.Struck, -1);
        _look.ImpactLanded += fight.OnCpuImpact;
        bout.Opponent.HeadReach = _look.CanReachHead;
    }

    /// <summary>The root gap up to which a Head punch of this kind can touch the player's head right now (the brain's head-reach query).</summary>
    public double HeadReachLimit(FighterState move) => _look.HeadReachLimit(move);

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

        // The fighter was ticked by the bout at the end of the last physics tick: the root and the pose follow it (one tick behind, never ahead).
        var fighter = _bout.Opponent;
        var position = _root.Position;
        position.X = (float)_bout.OpponentWorldX;
        _root.Position = position;
        var blend = PoseBlend.From(fighter, _moves, _stance);
        var walked = fighter.X - _lastX;
        _lastX = fighter.X;

        LastFootworkTick = _tick + _offset;
        var shift = Vector3.Zero;
        UpperBodyPose? lean = null;
        if (FootworkSwitch.Enabled)
        {
            shift = _footwork.Tick(walked, blend, LastFootworkTick);
            lean = _footwork.Lean;
            _footworkShown = true;
        }
        else if (_footworkShown)
        {
            _footwork.Restore();
            _footworkShown = false;
        }

        var (landing, squash, missLift, missDip) = _look.Tick(shift, blend, _bout.OpponentOutcome == PunchOutcome.Landed);
        _animator.Apply(blend, shift, lean, landing, reaction, squash, missLift, fighter.State, missDip);
        Struck = new StruckPose((_facing * shift.X) - (hit.RockBackH * _height), shift.Y, hit.TorsoPitchDeg, hit.HeadPitchDeg);
        _tick++;
    }

    private void OnImpact(ContactImpact impact)
    {
        if (HitReactionSwitch.Enabled)
        {
            _pending = impact;
        }
    }
}
