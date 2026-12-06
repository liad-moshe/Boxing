using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Thin adapter for the playable fight: once per physics tick it reads the fight keys, calls
/// <see cref="PlayerFighter.Tick"/> in Boxing.Core, moves the player's root along X, poses the boxer and
/// shows the contact text and controls hint. All rules live in Boxing.Core. The opponent stays idle.
/// </summary>
public partial class FightController : Node
{
    public const string HintText = "A / D  move    J  jab    K  cross    L  body (hold)    S  guard (hold)    Q / E  slip left / right    Esc  menu";

    /// <summary>The aim label texts (issue #24): what the next punch would aim at, from the live state of the body key.</summary>
    public const string AimHeadText = "Target: HEAD";
    public const string AimBodyText = "Target: BODY";

    private static readonly Color AimHeadColor = new(1f, 1f, 1f);
    private static readonly Color AimBodyColor = new(1f, 0.82f, 0.2f);

    private MoveSet _moves = null!;
    private Stance _stance;
    private Node3D _playerRoot = null!;
    private FighterAnimator _animator = null!;
    private FighterFootwork _footwork = null!;
    private double _lastX;
    private int _tick;
    private bool _footworkShown;
    private PunchContact _contact = null!;
    private HitReactionTuning _hit = null!;
    private OpponentController _opponent = null!;
    private int _ticksSinceContact = -1;
    private BodySide _squashSide;
    private ContactBanner _banner = null!;
    private Label _contactLabel = null!;
    private Label _hintLabel = null!;
    private Label _aimLabel = null!;
    private double _attackerHeight;
    private Vector3 _upperOffset;
    private PuffTuning _puffTuning = null!;
    private (ContactKind Kind, BodySide Side)? _puffSpawn;

    /// <summary>The player's move state machine from Boxing.Core.</summary>
    public PlayerFighter Fighter { get; private set; } = null!;

    /// <summary>Raised in the physics tick where a player punch lands (the same tick the "Contact:" text appears). Presentation hooks only.</summary>
    public event Action<ContactKind>? ContactLanded;

    /// <summary>
    /// Raised in the physics tick where a player punch lands, after the contact plan has chosen the part struck (issue #21): the struck boxer's
    /// hit reaction listens. Raised in the same tick as <see cref="ContactLanded"/>, only while <see cref="HitReactionSwitch"/> is on.
    /// </summary>
    public event Action<ContactImpact>? ImpactLanded;

    /// <summary>The contact plan of the last physics tick, or null when the punch is out of reach or the look is off; a short head miss has a (capped) plan too (smoke and tests).</summary>
    public PunchPlan? LastPlan { get; private set; }

    /// <summary>The "Contact: ..." label, visible while the banner is.</summary>
    public Label ContactLabel => _contactLabel;

    /// <summary>The controls hint label at the bottom of the screen.</summary>
    public Label HintLabel => _hintLabel;

    /// <summary>The "Target: HEAD / BODY" label above the controls hint (issue #24).</summary>
    public Label AimLabel => _aimLabel;

    /// <summary>The tick number the footwork bounce used on the last physics tick (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D playerRoot, FighterDef player, FighterRoster roster, MoveSet moves, Stance stance, FootworkTuning footwork, FighterDef opponent, HitReactionTuning hit, OpponentController opponentController)
    {
        _footwork = new FighterFootwork(playerRoot, player, roster, moves, footwork, stance, 1f);
        _moves = moves;
        _stance = stance;
        _playerRoot = playerRoot;
        Fighter = new PlayerFighter(moves, roster.PlayerX, roster.OpponentX);
        _lastX = Fighter.X;
        _banner = new ContactBanner(moves.ContactTextFrames);
        _animator = new FighterAnimator(playerRoot, player, roster, moves, 1f, stance);
        _hit = hit;
        _puffTuning = hit.Puff;
        Fighter.HeadReach = CanReachHead;
        _opponent = opponentController;
        _attackerHeight = roster.BaseHeight * player.Look.HeightScale;
        _contact = new PunchContact(hit.Contact, hit.Aim, BodySurface.Build(roster.Body, opponent.Look, roster.BaseHeight, roster.BaseWidth), 1.0, _animator.PivotY);
    }

    public override void _Ready()
    {
        if (Engine.PhysicsTicksPerSecond != _moves.TickRate)
        {
            GD.PushError($"Physics tick rate {Engine.PhysicsTicksPerSecond} must equal tickRate {_moves.TickRate} in player-moves.json");
        }

        var hud = new CanvasLayer { Name = "Hud" };
        AddChild(hud);

        _contactLabel = MakeLabel("ContactLabel", string.Empty, 40);
        _contactLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 24);
        _contactLabel.Visible = false;
        hud.AddChild(_contactLabel);

        _hintLabel = MakeLabel("ControlsHint", HintText, 20);
        _hintLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide, Control.LayoutPresetMode.Minsize, 16);
        _hintLabel.GrowVertical = Control.GrowDirection.Begin;
        hud.AddChild(_hintLabel);

        // Above the hint: what the next punch aims at. Smaller than the Contact text, same outlined white style.
        _aimLabel = MakeLabel("AimLabel", AimHeadText, 28);
        _aimLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide, Control.LayoutPresetMode.Minsize, 52);
        _aimLabel.GrowVertical = Control.GrowDirection.Begin;
        hud.AddChild(_aimLabel);
    }

    public override void _PhysicsProcess(double delta)
    {
        // Fresh presses only: IsActionJustPressed ignores key repeat and held keys.
        var input = new FighterInput(
            MoveAxis: (Input.IsActionPressed(InputActions.FightForward) ? 1 : 0) - (Input.IsActionPressed(InputActions.FightBack) ? 1 : 0),
            GuardHeld: Input.IsActionPressed(InputActions.FightGuard),
            JabPressed: Input.IsActionJustPressed(InputActions.FightJab),
            CrossPressed: Input.IsActionJustPressed(InputActions.FightCross),
            SlipLeftPressed: Input.IsActionJustPressed(InputActions.FightSlipLeft),
            SlipRightPressed: Input.IsActionJustPressed(InputActions.FightSlipRight),
            BodyHeld: Input.IsActionPressed(InputActions.FightBody));

        // The label shows the live state of the body key (what the next punch would aim at), on the tick it changes.
        _aimLabel.Text = input.BodyHeld ? AimBodyText : AimHeadText;
        _aimLabel.AddThemeColorOverride("font_color", input.BodyHeld ? AimBodyColor : AimHeadColor);

        _banner.Tick();
        Fighter.Tick(input);
        if (Fighter.Contact != ContactKind.None)
        {
            _banner.Show(Fighter.Contact);
            GD.Print($"Contact: {Fighter.Contact} (gap {Fighter.OpponentX - Fighter.X:0.00} m)");
            ContactLanded?.Invoke(Fighter.Contact);
        }

        // Only X changes; the root's Y and Z stay where the ring put them.
        var position = _playerRoot.Position;
        position.X = (float)Fighter.X;
        _playerRoot.Position = position;

        // Footwork is animation only: it reads the fighter's state and distance walked, and never feeds back into the fight.
        StepOpponentGuard();
        var blend = PoseBlend.From(Fighter, _moves, _stance);
        var walked = Fighter.X - _lastX;
        _lastX = Fighter.X;
        LastFootworkTick = _tick;
        var offset = Vector3.Zero;
        UpperBodyPose? lean = null;
        if (FootworkSwitch.Enabled)
        {
            offset = _footwork.Tick(walked, blend, _tick);
            lean = _footwork.Lean;
            _footworkShown = true;
        }
        else if (_footworkShown)
        {
            _footwork.Restore();
            _footworkShown = false;
        }

        _upperOffset = offset;
        var (landing, squash, missLift) = LandedPunchLook(offset);
        _animator.Apply(blend, offset, lean, landing, null, squash, missLift);
        SpawnPuff();

        _tick++;

        _contactLabel.Text = _banner.Text;
        _contactLabel.Visible = _banner.IsVisible;
    }

    /// <summary>
    /// The struck guard of this tick (issue #22, extra X3): right after the player's tick, so the opening is visible on the punch's startup tick 1. A landing
    /// punch (a Jab or Cross whose <see cref="PlayerFighter.PunchWillLand"/> is true) starts the opening on its startup tick 1 and keeps it open while it
    /// lasts. Never anything while the extras or the hit look are off. Animation only: the fight does not read the guard.
    /// </summary>
    private void StepOpponentGuard()
    {
        var landing = ImpactExtrasSwitch.Enabled && HitReactionSwitch.Enabled && Fighter.State is FighterState.Jab or FighterState.Cross && Fighter.PunchWillLand;
        (ContactKind, StruckPart)? start = null;
        if (landing && Fighter.Phase == MovePhase.Startup && Fighter.PhaseFrame == 1)
        {
            start = (Fighter.State == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, (Fighter.Target ?? PunchTarget.Head).Part());
        }

        _opponent.GuardTick(start, landing);
    }

    /// <summary>
    /// On the tick a punch lands (issue #22, extra X1): one <see cref="ImpactPuffNode"/> at the punching glove's front point, posed this tick, added under the
    /// scene root (not under a boxer) so it stays at that world point. Not while the extras are off.
    /// </summary>
    private void SpawnPuff()
    {
        if (_puffSpawn is not { } spawn)
        {
            return;
        }

        _puffSpawn = null;
        if (!ImpactExtrasSwitch.Enabled || GetParent() is not { } scene)
        {
            return;
        }

        var glove = _playerRoot.GetNode<MeshInstance3D>(spawn.Side == BodySide.Left ? "GloveL" : "GloveR");
        var gloveMesh = (SphereMesh)glove.Mesh;
        var axis = glove.GlobalTransform.Basis.Y;
        var front = glove.GlobalPosition + (axis.Normalized() * (gloveMesh.Radius * axis.Length()));
        var puff = new ImpactPuffNode();
        puff.Setup(_puffTuning, spawn.Kind, gloveMesh.Radius);
        scene.AddChild(puff);
        puff.GlobalPosition = front;
    }

    /// <summary>
    /// The landed-punch look of this tick (issue #21): while the current punch will land, the plan that stops the glove on the struck boxer as it is
    /// posed right now (its reaction included) at the player's chosen target (issue #24); from the contact tick, the glove squash. A punch that will
    /// not land only gets the vertical glove move toward the height it would have aimed at. Nothing when the look is off.
    /// </summary>
    private (LandingPunch? Landing, GloveSquashState? Squash, double MissLift) LandedPunchLook(Vector3 offset)
    {
        if (!HitReactionSwitch.Enabled)
        {
            LastPlan = null;
            _ticksSinceContact = -1;
            return (null, null, 0.0);
        }

        LandingPunch? landing = null;
        var missLift = 0.0;
        LastPlan = null;
        if (Fighter.Target is { } target && !Fighter.PunchInReach)
        {
            missLift = _contact.MissLiftM(_animator.RestArm(StanceRules.PunchSide(Fighter.State, _stance)), _opponent.Struck, target, _attackerHeight);
        }

        if (Fighter.PunchInReach)
        {
            var side = StanceRules.PunchSide(Fighter.State, _stance);
            var yaw = Fighter.State == FighterState.Cross ? _moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(_stance) : 0.0;
            var plan = _contact.Plan(_animator.RestArm(side), Fighter.OpponentX - Fighter.X, _opponent.Struck, new UpperState(yaw, new Vec3(offset.X, offset.Y, offset.Z)), Fighter.Target ?? PunchTarget.Head);
            landing = new LandingPunch(_contact, plan, new Clearance(Fighter.OpponentX - Fighter.X, _opponent.Struck));
            LastPlan = plan;
            if (Fighter.Contact != ContactKind.None && Fighter.PunchWillLand)
            {
                _ticksSinceContact = 0;
                _squashSide = side;
                _puffSpawn = (Fighter.Contact, side);
                ImpactLanded?.Invoke(new ContactImpact(Fighter.Contact, plan.Part, side, 1));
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

        return (landing, squash, missLift);
    }

    /// <summary>
    /// The head-reach check of docs/specs/head-body-punches.md Design 3a, asked by <see cref="PlayerFighter"/> once on the tick a Head punch starts:
    /// can the glove still touch the opponent's head at this root gap? Uses the struck boxer's pose of this tick (reaction and bounce included) and the
    /// upper-body offset of the last tick. A rule, not a look: it is supplied whether or not <see cref="HitReactionSwitch"/> is on.
    /// </summary>
    private bool CanReachHead(FighterState move, double gap) => gap <= HeadReachLimit(move) + 1e-9;

    /// <summary>The root gap up to which a Head punch of this kind can touch the opponent's head right now (head-body-punches.md Design 3a; smoke and tests).</summary>
    public double HeadReachLimit(FighterState move)
    {
        var yaw = move == FighterState.Cross ? _moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(_stance) : 0.0;
        return _contact.HeadReachLimit(
            _animator.RestArm(StanceRules.PunchSide(move, _stance)),
            _opponent.Struck,
            new UpperState(yaw, new Vec3(_upperOffset.X, _upperOffset.Y, _upperOffset.Z)),
            _moves.MinSeparationM,
            _moves.Get(move).ReachM);
    }

    private static Label MakeLabel(string name, string text, int fontSize)
    {
        var label = new Label
        {
            Name = name,
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f));
        label.AddThemeConstantOverride("outline_size", 8);
        return label;
    }
}
