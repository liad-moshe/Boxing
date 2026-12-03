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
    public const string HintText = "A / D  move    J  jab    K  cross    S  guard (hold)    Q / E  slip left / right    Esc  menu";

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

    /// <summary>The player's move state machine from Boxing.Core.</summary>
    public PlayerFighter Fighter { get; private set; } = null!;

    /// <summary>Raised in the physics tick where a player punch lands (the same tick the "Contact:" text appears). Presentation hooks only.</summary>
    public event Action<ContactKind>? ContactLanded;

    /// <summary>
    /// Raised in the physics tick where a player punch lands, after the contact plan has chosen the part struck (issue #21): the struck boxer's
    /// hit reaction listens. Raised in the same tick as <see cref="ContactLanded"/>, only while <see cref="HitReactionSwitch"/> is on.
    /// </summary>
    public event Action<ContactImpact>? ImpactLanded;

    /// <summary>The contact plan of the last physics tick, or null when the punch will not land or the look is off (smoke and tests).</summary>
    public PunchPlan? LastPlan { get; private set; }

    /// <summary>The "Contact: ..." label, visible while the banner is.</summary>
    public Label ContactLabel => _contactLabel;

    /// <summary>The controls hint label at the bottom of the screen.</summary>
    public Label HintLabel => _hintLabel;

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
        _opponent = opponentController;
        _contact = new PunchContact(hit.Contact, BodySurface.Build(roster.Body, opponent.Look, roster.BaseHeight, roster.BaseWidth), 1.0, _animator.PivotY);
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
            SlipRightPressed: Input.IsActionJustPressed(InputActions.FightSlipRight));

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

        var (landing, squash) = LandedPunchLook(offset);
        _animator.Apply(blend, offset, lean, landing, null, squash);

        _tick++;

        _contactLabel.Text = _banner.Text;
        _contactLabel.Visible = _banner.IsVisible;
    }

    /// <summary>
    /// The landed-punch look of this tick (issue #21): while the current punch will land, the plan that stops the glove on the struck boxer as it is
    /// posed right now (its reaction included); from the contact tick, the glove squash. Nothing when the punch will not land or the look is off.
    /// </summary>
    private (LandingPunch? Landing, GloveSquashState? Squash) LandedPunchLook(Vector3 offset)
    {
        if (!HitReactionSwitch.Enabled)
        {
            LastPlan = null;
            _ticksSinceContact = -1;
            return (null, null);
        }

        LandingPunch? landing = null;
        LastPlan = null;
        if (Fighter.PunchWillLand)
        {
            var side = StanceRules.PunchSide(Fighter.State, _stance);
            var yaw = Fighter.State == FighterState.Cross ? _moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(_stance) : 0.0;
            var plan = _contact.Plan(_animator.RestArm(side), Fighter.OpponentX - Fighter.X, _opponent.Struck, new UpperState(yaw, new Vec3(offset.X, offset.Y, offset.Z)));
            landing = new LandingPunch(_contact, plan);
            LastPlan = plan;
            if (Fighter.Contact != ContactKind.None)
            {
                _ticksSinceContact = 0;
                _squashSide = side;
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

        return (landing, squash);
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
