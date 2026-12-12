using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Thin adapter for the playable fight: once per physics tick it reads the fight keys, calls
/// <see cref="PlayerFighter.Tick"/> in Boxing.Core, moves the player's root along X, poses the boxer and
/// shows the contact text and controls hint. All rules live in Boxing.Core (the <see cref="Bout" /> ticks both fighters). The opponent is driven by <see cref="OpponentController" />.
/// </summary>
public partial class FightController : Node
{
    public const string HintText = "A / D  move    J / K  jab / cross    U / I  hook    M / ,  uppercut    L  body (hold)    S  guard    Q / E  slip    Esc  menu";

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
    private AttackLook _look = null!;
    private Bout _bout = null!;
    private HitReaction _reaction = null!;
    private ContactImpact? _pendingReaction;
    private float _height;
    private StruckPose _struck;
    private ContactBanner _cpuBanner = null!;
    private Label _cpuLabel = null!;
    private ContactBanner _banner = null!;
    private Label _contactLabel = null!;
    private ContactBanner _comboBanner = null!;
    private Label _comboLabel = null!;
    private Label _hintLabel = null!;
    private Label _aimLabel = null!;

    /// <summary>The player's move state machine from Boxing.Core (the bout's player).</summary>
    public PlayerFighter Fighter { get; private set; } = null!;

    /// <summary>The player's upper body as posed on the last physics tick, in its own forward coordinates (what the CPU's glove aims at).</summary>
    public StruckPose Struck => _struck;

    /// <summary>The hit reaction amounts of the last physics tick (smoke and tests).</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>Raised in the physics tick where a player punch lands (the same tick the "Contact:" text appears). Presentation hooks only.</summary>
    public event Action<ContactKind>? ContactLanded;

    /// <summary>
    /// Raised in the physics tick where a player punch lands, after the contact plan has chosen the part struck (issue #21): the struck boxer's
    /// hit reaction listens. Raised in the same tick as <see cref="ContactLanded"/>, only while <see cref="HitReactionSwitch"/> is on.
    /// </summary>
    public event Action<ContactImpact>? ImpactLanded;

    /// <summary>The contact plan of the last physics tick, or null when the punch is out of reach or the look is off; a short head miss has a (capped) plan too (smoke and tests).</summary>
    public PunchPlan? LastPlan => _look.LastPlan;

    /// <summary>The "Contact: ..." label, visible while the banner is.</summary>
    public Label ContactLabel => _contactLabel;

    /// <summary>The "Combo: &lt;name&gt;" label (issue #27), directly under the Contact text, visible while the combo banner is.</summary>
    public Label ComboLabel => _comboLabel;

    /// <summary>The "CPU &lt;punch&gt;: &lt;outcome&gt;" label (issue #35), directly under the Combo label, visible while its banner is.</summary>
    public Label CpuLabel => _cpuLabel;

    /// <summary>The controls hint label at the bottom of the screen.</summary>
    public Label HintLabel => _hintLabel;

    /// <summary>The "Target: HEAD / BODY" label above the controls hint (issue #24).</summary>
    public Label AimLabel => _aimLabel;

    /// <summary>The tick number the footwork bounce used on the last physics tick (smoke and tests).</summary>
    public int LastFootworkTick { get; private set; }

    /// <summary>Call before adding the node to the tree.</summary>
    public void Setup(Node3D playerRoot, FighterDef player, FighterRoster roster, MoveSet moves, Stance stance, FootworkTuning footwork, FighterDef opponent, HitReactionTuning hit, OpponentController opponentController, Bout bout, int cpuTextFrames)
    {
        _footwork = new FighterFootwork(playerRoot, player, roster, moves, footwork, stance, 1f);
        _moves = moves;
        _stance = stance;
        _playerRoot = playerRoot;
        _bout = bout;
        Fighter = bout.Player;
        _lastX = Fighter.X;
        _banner = new ContactBanner(moves.ContactTextFrames);
        _comboBanner = new ContactBanner(moves.ComboLabelFrames);
        _animator = new FighterAnimator(playerRoot, player, roster, moves, 1f, stance);
        _reaction = new HitReaction(hit.Reaction);
        _cpuBanner = new ContactBanner(cpuTextFrames);
        _height = (float)(roster.BaseHeight * player.Look.HeightScale);
        var contact = new PunchContact(hit.Contact, hit.Aim, BodySurface.Build(roster.Body, opponent.Look, roster.BaseHeight, roster.BaseWidth), 1.0, _animator.PivotY);
        _look = new AttackLook(Fighter, _animator, contact, moves, stance, _height, roster.BaseWidth * player.Look.WidthScale, hit, () => opponentController.Struck, 1);
        _look.ImpactLanded += impact => ImpactLanded?.Invoke(impact);
        Fighter.HeadReach = _look.CanReachHead;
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

        // Directly under the Contact text: a little smaller, the same outlined white style (issue #27).
        _comboLabel = MakeLabel("ComboLabel", string.Empty, 32);
        _comboLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 78);
        _comboLabel.Visible = false;
        hud.AddChild(_comboLabel);

        // Under the Combo text: what the CPU's last punch did (issue #35), the same outlined white style.
        _cpuLabel = MakeLabel("CpuLabel", string.Empty, 32);
        _cpuLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 120);
        _cpuLabel.Visible = false;
        hud.AddChild(_cpuLabel);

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
            LeadHookPressed: Input.IsActionJustPressed(InputActions.FightLeadHook),
            RearHookPressed: Input.IsActionJustPressed(InputActions.FightRearHook),
            LeadUppercutPressed: Input.IsActionJustPressed(InputActions.FightLeadUppercut),
            RearUppercutPressed: Input.IsActionJustPressed(InputActions.FightRearUppercut),
            SlipLeftPressed: Input.IsActionJustPressed(InputActions.FightSlipLeft),
            SlipRightPressed: Input.IsActionJustPressed(InputActions.FightSlipRight),
            BodyHeld: Input.IsActionPressed(InputActions.FightBody));

        // The label shows the live state of the body key (what the next punch would aim at), on the tick it changes.
        _aimLabel.Text = input.BodyHeld ? AimBodyText : AimHeadText;
        _aimLabel.AddThemeColorOverride("font_color", input.BodyHeld ? AimBodyColor : AimHeadColor);

        _banner.Tick();
        _comboBanner.Tick();
        _cpuBanner.Tick();
        _bout.Tick(input);
        if (Fighter.ComboName is { } comboName)
        {
            _comboBanner.ShowText($"Combo: {comboName}");
        }

        if (Fighter.Contact != ContactKind.None)
        {
            // Landed shows "Contact: <punch>" as before; a punch the guard stopped shows "Blocked: <punch>" and nobody reacts (issue #35).
            var landed = _bout.PlayerOutcome == PunchOutcome.Landed;
            _banner.Show(Fighter.Contact, landed ? "Contact" : _bout.PlayerOutcome.ToString()!);
            GD.Print($"Contact: {Fighter.Contact} {_bout.PlayerOutcome} (gap {Fighter.OpponentX - Fighter.X:0.00} m)");
            if (landed)
            {
                ContactLanded?.Invoke(Fighter.Contact);
            }
        }

        if (_bout.OpponentOutcome is { } cpu)
        {
            _cpuBanner.ShowText($"CPU {_bout.Opponent.State}: {cpu}");
            GD.Print($"CPU {_bout.Opponent.State}: {cpu}");
        }

        // A CPU punch that Landed on the previous tick reacts now (one tick of latency, as for the opponent); feet, legs and root never move from it.
        if (_pendingReaction is { } impact)
        {
            _reaction.Register(impact.Kind, impact.Part, impact.GloveSide, impact.AttackerFacing);
            _pendingReaction = null;
        }

        var hit = _reaction.Step();
        ReactionPose? reaction = hit.HeadPitchDeg != 0 || hit.HeadYawDeg != 0 || hit.TorsoPitchDeg != 0 || hit.RockBackH != 0 ? hit : null;
        LastReaction = hit;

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

        var (landing, squash, missLift, missDip) = _look.Tick(offset, blend, _bout.PlayerOutcome == PunchOutcome.Landed);
        _animator.Apply(blend, offset, lean, landing, reaction, squash, missLift, Fighter.State, missDip);
        _struck = new StruckPose(offset.X - (hit.RockBackH * _height), offset.Y, hit.TorsoPitchDeg, hit.HeadPitchDeg);

        _tick++;

        _contactLabel.Text = _banner.Text;
        _contactLabel.Visible = _banner.IsVisible;
        _comboLabel.Text = _comboBanner.Text;
        _comboLabel.Visible = _comboBanner.IsVisible;
        _cpuLabel.Text = _cpuBanner.Text;
        _cpuLabel.Visible = _cpuBanner.IsVisible;
    }

    /// <summary>Called by the opponent's controller on the tick after a CPU punch landed on the player (not when the look is off).</summary>
    public void OnCpuImpact(ContactImpact impact)
    {
        if (HitReactionSwitch.Enabled)
        {
            _pendingReaction = impact;
        }
    }

    /// <summary>The root gap up to which a Head punch of this kind can touch the opponent's head right now (head-body-punches.md Design 3a; smoke and tests).</summary>
    public double HeadReachLimit(FighterState move) => _look.HeadReachLimit(move);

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
