using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>Global switch for the AI opponent (issue #35, rule B6). Off: the CPU stands and bounces exactly as before the AI; the smoke turns it off for every check that assumes a still opponent.</summary>
public static class AiSwitch
{
    public static bool Enabled { get; set; } = true;
}

/// <summary>
/// Per-tick source for the opponent's root movement (issue #35, from the bout), footwork (issue #14) and its hit reaction (issue #21). With the AI on, the root X comes from the pure <see cref="Bout"/> and the walk distance feeds the footwork; with it off the opponent only bounces
/// in place. Each physics tick it feeds the pure footwork a free-running tick counter (started <c>idle.opponentPhaseOffsetFrames</c> ahead of the
/// player's, so the two bounces are not in lockstep) and poses the opponent. When the player's punch lands it also plays the pure
/// <see cref="HitReaction"/> on top, a visual offset of the upper body only. It never feeds back into the fight and writes only the root's X (from the bout) and the visual pose.
/// </summary>
public partial class OpponentController : Node
{
    private FighterFootwork _footwork = null!;
    private FighterAnimator _animator = null!;
    private HitReaction _reaction = null!;
    private FightController? _fight;
    private Bout? _bout;
    private Node3D _root = null!;
    private MoveSet _moves = null!;
    private Stance _stance;
    private double _lastCpuX;
    private ContactImpact? _pending;
    private float _height;
    private float _facing;
    private int _tick;
    private int _offset;
    private bool _footworkShown;
    private bool _reactionShown;

    /// <summary>The tick number the bounce used on the last physics tick, including the phase offset (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>The upper body as posed on the last physics tick, in the struck boxer's own forward coordinates (what the attacker's glove aims at).</summary>
    public StruckPose Struck { get; private set; }

    /// <summary>The hit reaction amounts of the last physics tick (smoke and tests).</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>The CPU's stance: which glove its jab and cross use (the player adapter reads it for the glove side of a hit).</summary>
    public Stance Stance => _stance;

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D root, FighterDef opponent, FighterRoster roster, MoveSet moves, FootworkTuning footwork, Stance stance, HitReactionTuning hit)
    {
        _root = root;
        _moves = moves;
        _stance = stance;
        _footwork = new FighterFootwork(root, opponent, roster, moves, footwork, stance, -1f);
        _animator = new FighterAnimator(root, opponent, roster, moves, -1f, stance);
        _reaction = new HitReaction(hit.Reaction);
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
        _bout = fight.Bout;
        _lastCpuX = _bout.Cpu.X;
        fight.ImpactLanded += OnImpact;
    }

    public override void _ExitTree()
    {
        if (_fight is not null)
        {
            _fight.ImpactLanded -= OnImpact;
        }
    }

    /// <summary>How long the last physics tick of this node took in microseconds (smoke, AC10 and AC22 of issue #35).</summary>
    public ulong LastTickUsec { get; private set; }

    public override void _PhysicsProcess(double delta)
    {
        var startedUsec = Time.GetTicksUsec();
        if (_pending is { } impact)
        {
            _reaction.Register(impact.Kind, impact.Part, impact.GloveSide, impact.AttackerFacing);
            _pending = null;
        }

        var hit = _reaction.Step();
        ReactionPose? reaction = hit.HeadPitchDeg != 0 || hit.HeadYawDeg != 0 || hit.TorsoPitchDeg != 0 || hit.RockBackH != 0 ? hit : null;
        LastReaction = hit;

        LastFootworkTick = _tick + _offset;
        // The CPU walks as the bout of the last tick left it (this node runs before the fight node, so the player's tick of this frame used the same X).
        var walked = 0.0;
        var blend = default(PoseBlend);
        var punch = FighterState.Idle;
        if (AiSwitch.Enabled && _bout is not null)
        {
            var position = _root.Position;
            position.X = (float)_bout.CpuX;
            _root.Position = position;
            walked = _bout.Cpu.X - _lastCpuX;
            _lastCpuX = _bout.Cpu.X;
            blend = PoseBlend.From(_bout.Cpu, _moves, _stance);

            // The CPU's punch is posed like a missed player punch (spec "Known limits"): fixed extend, no arm solve, no glove stop on the player.
            punch = _bout.Cpu.State;
        }

        var shift = Vector3.Zero;
        if (FootworkSwitch.Enabled)
        {
            shift = _footwork.Tick(walked, blend, LastFootworkTick);
            _footworkShown = true;
            _animator.Apply(blend, shift, _footwork.Lean, null, reaction, punch: punch);
        }
        else if (reaction is not null)
        {
            _animator.Apply(default, default, null, null, reaction);
        }
        else if (_footworkShown || _reactionShown)
        {
            _footwork.Restore();
            _animator.Apply(default);
            _footworkShown = false;
        }

        _reactionShown = reaction is not null;
        Struck = new StruckPose((_facing * shift.X) - (hit.RockBackH * _height), shift.Y, hit.TorsoPitchDeg, hit.HeadPitchDeg);
        _tick++;
        LastTickUsec = Time.GetTicksUsec() - startedUsec;
    }

    private void OnImpact(ContactImpact impact)
    {
        if (HitReactionSwitch.Enabled)
        {
            _pending = impact;
        }
    }
}
