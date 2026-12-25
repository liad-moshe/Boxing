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
    private PunchContact _contact = null!;
    private GloveSquashTracker _squash = null!;
    private Vector3 _shift;
    private ReactionPose? _poseReaction;
    private bool _posePending;

    /// <summary>The CPU's head-reach table of this ring (null with the AI off): the limit per Head punch kind (smoke).</summary>
    public HeadReachTable? HeadReach { get; private set; }

    /// <summary>The CPU's plan of the last physics tick (smoke and tests); null when no CPU punch was in reach or the look is off.</summary>
    public PunchPlan? LastPlan { get; private set; }

    /// <summary>How many glove plans were solved for the CPU since setup: at most one per tick, only while a CPU punch is in reach (step 4 X2; smoke).</summary>
    public int PlanSolves { get; private set; }

    /// <summary>How many head-reach limit scans the setup builder made for this ring: 2 with the AI on, 0 with it off, never more (step 4 X4; smoke).</summary>
    public int HeadReachSetupCalls { get; private set; }

    /// <summary>The tick number the bounce used on the last physics tick, including the phase offset (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>The upper body as posed on the last physics tick, in the struck boxer's own forward coordinates (what the attacker's glove aims at).</summary>
    public StruckPose Struck { get; private set; }

    /// <summary>The hit reaction amounts of the last physics tick (smoke and tests).</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>The CPU's stance: which glove its jab and cross use (the player adapter reads it for the glove side of a hit).</summary>
    public Stance Stance => _stance;

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D root, FighterDef opponent, FighterRoster roster, MoveSet moves, FootworkTuning footwork, Stance stance, HitReactionTuning hit, FighterDef player)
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

        // Step 4: the CPU's landing glove stops on the player's surface (the same Core geometry as the player's, facing -X).
        _squash = new GloveSquashTracker(hit.Contact);
        _contact = new PunchContact(hit.Contact, hit.Aim, BodySurface.Build(roster.Body, player.Look, roster.BaseHeight, roster.BaseWidth), -1.0, _animator.PivotY);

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

        // Step 4 X4: the CPU's head-reach table, built once for this ring (one scan per CPU Head punch kind, never in a tick). A rule, so the look switch does not matter.
        if (AiSwitch.Enabled)
        {
            HeadReach = HeadReachTable.Build(HeadReachTable.CpuHeadKinds, CpuHeadReachLimit);
            _bout.Cpu.HeadReach = HeadReach.CanReach;
        }
    }

    /// <summary>The setup scan for one kind: the CPU's rest arm for that kind's glove, the player's rest pose, the kind's turn with a zero offset (spec X4).</summary>
    private double CpuHeadReachLimit(FighterState kind)
    {
        HeadReachSetupCalls++;
        var yaw = PoseBlend.FullTurnDeg(kind, _moves.Visual, _stance);
        return _contact.HeadReachLimit(_animator.RestArm(StanceRules.PunchSide(kind, _stance)), default, new UpperState(yaw, default), _moves.MinSeparationM, _bout!.Cpu.EffectiveReachM(kind));
    }

    /// <summary>
    /// The CPU's landing glove of this tick (step 4 X1 and X2): while its punch is in reach the plan is solved again from this tick's gap, the player's struck pose
    /// and the CPU's own turn and bounce offset, as the player's adapter plans its own. At most one solve per tick; null otherwise.
    /// </summary>
    private LandingPunch? CpuLanding(Vector3 shift)
    {
        LastPlan = null;
        if (!HitReactionSwitch.Enabled || _bout is null || _fight is null || !_bout.Cpu.PunchInReach)
        {
            return null;
        }

        var cpu = _bout.Cpu;
        var side = StanceRules.PunchSide(cpu.State, _stance);
        var upper = new UpperState(PoseBlend.FullTurnDeg(cpu.State, _moves.Visual, _stance), new Vec3(shift.X, shift.Y, shift.Z));
        var plan = _contact.Plan(_animator.RestArm(side), _bout.Gap, _fight.Struck, upper, cpu.Target ?? PunchTarget.Head);
        PlanSolves++;
        LastPlan = plan;
        if (_bout.CpuStrike is { Outcome: HitOutcome.Landed })
        {
            _squash.Start(side);
        }

        return new LandingPunch(_contact, plan, new Clearance(_bout.Gap, _fight.Struck));
    }

    /// <summary>
    /// Poses the CPU's body for this frame from the bout state after this frame's tick (called by <see cref="FightController"/> at the end of its physics tick, step 4):
    /// the CPU's punch, and the plan of a punch in reach (this tick's gap and the player's struck pose), with the squash of a landed one.
    /// </summary>
    public void PoseAfterTick()
    {
        if (!_posePending || _bout is null || _fight is null)
        {
            return;
        }

        var startedUsec = Time.GetTicksUsec();
        _posePending = false;
        var landing = CpuLanding(_shift);
        if (!HitReactionSwitch.Enabled)
        {
            _squash.Stop();
        }

        _animator.Apply(PoseBlend.From(_bout.Cpu, _moves, _stance), _shift, _footwork.Lean, landing, _poseReaction, _squash.Step(), punch: _bout.Cpu.State);
        LastTickUsec += Time.GetTicksUsec() - startedUsec;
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
            _reaction.Register(impact.Kind, impact.Part, impact.GloveSide, impact.AttackerFacing, impact.PeakMult);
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

            // A CPU punch out of reach is posed like a missed player punch (fixed extend, no arm solve); one in reach stops on the player (CpuLanding, step 4).
            punch = _bout.Cpu.State;
        }

        var shift = Vector3.Zero;
        if (FootworkSwitch.Enabled)
        {
            shift = _footwork.Tick(walked, blend, LastFootworkTick);
            _footworkShown = true;
            if (AiSwitch.Enabled && _bout is not null)
            {
                // With the AI on the arms are posed after the bout's tick of this frame (PoseAfterTick, called by the fight node), so a CPU punch is planned from the gap and
                // the player's pose of the same tick even while the player walks.
                _shift = shift;
                _poseReaction = reaction;
                _posePending = true;
            }
            else
            {
                _animator.Apply(blend, shift, _footwork.Lean, null, reaction, punch: punch);
            }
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
