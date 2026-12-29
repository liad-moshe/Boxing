using System;
using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Thin adapter for the playable fight: once per physics tick it reads the fight keys, calls
/// <see cref="PlayerFighter.Tick"/> in Boxing.Core, moves the player's root along X, poses the boxer and
/// shows the contact text and controls hint. All rules live in Boxing.Core. The CPU is ticked with it by the bout (issue #35); with AiSwitch off it stands still.
/// </summary>
public partial class FightController : Node
{
    public const string HintText = "A / D  move    J / K  jab / cross    U / I  hook    M / ,  uppercut    L  body (hold)    S  guard    Q / E  slip    Esc  menu";

    /// <summary>The aim label texts (issue #24): what the next punch would aim at, from the live state of the body key.</summary>
    public const string AimHeadText = "Target: HEAD";
    public const string AimBodyText = "Target: BODY";

    private static readonly Color AimHeadColor = new(1f, 1f, 1f);
    private static readonly Color AimBodyColor = new(1f, 0.82f, 0.2f);

    /// <summary>The warm red of the "Hit by CPU: ..." text (issue #35 step 1b), so it never reads as the player's own white Contact text.</summary>
    public static readonly Color HitTakenColor = new(1f, 0.35f, 0.25f);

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
    private GloveSquashTracker _squash = null!;
    private HitOutcome _playerOutcome = HitOutcome.Landed;
    private ContactBanner _banner = null!;
    private Label _contactLabel = null!;
    private ContactBanner _comboBanner = null!;
    private Label _comboLabel = null!;
    private Label _hintLabel = null!;
    private Label _aimLabel = null!;
    private HitReaction _hitReaction = null!;
    private ContactBanner _hitTakenBanner = null!;
    private Label _hitTakenLabel = null!;
    private ContactBanner _counterBanner = null!;
    private Label _counterLabel = null!;
    private double _attackerHeight;
    private double _attackerWidth;
    private Vector3 _upperOffset;
    private StaminaHud _staminaHud = null!;
    private HealthHud _healthHud = null!;
    private bool _frozen;

    /// <summary>The player and the CPU with its brain (issue #35), ticked once per physics tick from here; the opponent controller reads it.</summary>
    public Bout Bout { get; private set; } = null!;

    /// <summary>The player's move state machine from Boxing.Core (the bout's player).</summary>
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

    /// <summary>The "Combo: &lt;name&gt;" label (issue #27), directly under the Contact text, visible while the combo banner is.</summary>
    public Label ComboLabel => _comboLabel;

    /// <summary>The "Hit by CPU: ..." label (issue #35 step 1b), directly under the combo text, visible while its banner is.</summary>
    public Label HitTakenLabel => _hitTakenLabel;

    /// <summary>The "Counter!" / "CPU Counter!" label (slice F4 R5), directly under the "Hit by CPU" text, visible while its banner is.</summary>
    public Label CounterLabel => _counterLabel;

    /// <summary>The outcome (Part H) of the player's punch on the latest physics tick; Landed when there was no contact or the AI is off (smoke and tests).</summary>
    public HitOutcome LastPlayerOutcome => _playerOutcome;

    /// <summary>The player's hit reaction amounts of the last physics tick (smoke and tests); all zero unless a CPU punch landed lately.</summary>
    public ReactionPose LastReaction { get; private set; }

    /// <summary>The player's upper body as posed on the last physics tick, in the player's own forward coordinates (what the CPU's landing glove aims at, step 4 X3; the opponent node reads it one tick old).</summary>
    public StruckPose Struck { get; private set; }

    /// <summary>How long the last physics tick of this node took in microseconds (smoke, AC22 of issue #35).</summary>
    public ulong LastTickUsec { get; private set; }

    /// <summary>The two stamina bars (slice F1), drawn from the bout's meters at the end of every physics tick.</summary>
    public StaminaHud StaminaHud => _staminaHud;

    /// <summary>The two health bars, the round clock and the end text (slice F2), drawn from the bout at the end of every physics tick.</summary>
    public HealthHud HealthHud => _healthHud;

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
        Bout = new Bout(moves, GameSession.Ai, roster.PlayerX, roster.OpponentX, null, new StaminaSetup(GameSession.Stamina, player.Stats["stamina"], opponent.Stats["stamina"]),
            new HealthSetup(GameSession.Rules, player.Stats["power"], player.Stats["chin"], opponent.Stats["power"], opponent.Stats["chin"]),
            new RangeSetup(GameSession.Range, player.Stats["reach"], opponent.Stats["reach"]),
            GameSession.OvercommitEnabled ? GameSession.Overcommit : null);
        Fighter = Bout.Player;
        _lastX = Fighter.X;
        _banner = new ContactBanner(moves.ContactTextFrames);
        _comboBanner = new ContactBanner(moves.ComboLabelFrames);
        _hitTakenBanner = new ContactBanner(moves.ContactTextFrames);
        _counterBanner = new ContactBanner(moves.ContactTextFrames);
        _hitReaction = new HitReaction(hit.Reaction);
        _animator = new FighterAnimator(playerRoot, player, roster, moves, 1f, stance);
        _hit = hit;
        _squash = new GloveSquashTracker(hit.Contact);
        Fighter.HeadReach = CanReachHead;
        _opponent = opponentController;
        _attackerHeight = roster.BaseHeight * player.Look.HeightScale;
        _attackerWidth = roster.BaseWidth * player.Look.WidthScale;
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
        _staminaHud = new StaminaHud(hud, GameSession.Stamina);
        _healthHud = new HealthHud(hud);

        _contactLabel = MakeLabel("ContactLabel", string.Empty, 40);
        _contactLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 24 + (int)HealthHud.ClockHeight);
        _contactLabel.Visible = false;
        hud.AddChild(_contactLabel);

        // Directly under the Contact text: a little smaller, the same outlined white style (issue #27).
        _comboLabel = MakeLabel("ComboLabel", string.Empty, 32);
        _comboLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 78 + (int)HealthHud.ClockHeight);
        _comboLabel.Visible = false;
        hud.AddChild(_comboLabel);

        // Directly under the combo text, in warm red: a CPU punch that landed on the player (issue #35 step 1b).
        _hitTakenLabel = MakeLabel("HitTakenLabel", string.Empty, 32);
        _hitTakenLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 120 + (int)HealthHud.ClockHeight);
        _hitTakenLabel.AddThemeColorOverride("font_color", HitTakenColor);
        _hitTakenLabel.Visible = false;
        hud.AddChild(_hitTakenLabel);

        // Directly under the "Hit by CPU" line, the same outlined style and size: a Counter by either boxer (slice F4 R5).
        _counterLabel = MakeLabel("CounterLabel", string.Empty, 32);
        _counterLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 166 + (int)HealthHud.ClockHeight);
        _counterLabel.Visible = false;
        hud.AddChild(_counterLabel);

        _staminaHud.Refresh(Bout.Player.Stamina, Bout.Cpu.Stamina);
        _healthHud.Refresh(AiSwitch.Enabled ? Bout : null);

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
        var startedUsec = Time.GetTicksUsec();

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
        _hitTakenBanner.Tick();
        _counterBanner.Tick();
        // Slice F2 R7: once the bout has ended nothing starts or moves; the strikes and the contact of the end tick are not read a second time.
        _frozen = AiSwitch.Enabled && Bout.Result is not null;
        if (AiSwitch.Enabled)
        {
            Bout.Tick(input);
        }
        else
        {
            Fighter.Tick(input);
        }

        if (!_frozen && Fighter.ComboName is { } comboName)
        {
            _comboBanner.ShowText($"Combo: {comboName}");
        }

        // Part H: the outcome of the player's punch on the CPU. Only a Landed one is a hit (reaction, squash, push-in); Blocked and Slipped only show their text.
        _playerOutcome = AiSwitch.Enabled && Bout.PlayerStrike is { } playerStrike ? playerStrike.Outcome : HitOutcome.Landed;
        if (Fighter.Contact != ContactKind.None && !_frozen)
        {
            _banner.Show(Fighter.Contact, _playerOutcome);
            GD.Print($"{_banner.Text} (gap {Fighter.OpponentX - Fighter.X:0.00} m)");
            if (_playerOutcome == HitOutcome.Landed)
            {
                ContactLanded?.Invoke(Fighter.Contact);
            }
        }

        // A CPU punch reached the player (issue #35): the red text always, and the player's hit reaction only when it landed. No hitstun: the fighter's state is untouched.
        if (Bout.CpuStrike is { } taken)
        {
            _hitTakenBanner.ShowHitTaken(taken.Kind, taken.Outcome);
            GD.Print($"{_hitTakenBanner.Text} ({taken.Target}, gap {Bout.Gap:0.00} m)");
            if (taken.Outcome == HitOutcome.Landed && HitReactionSwitch.Enabled)
            {
                _hitReaction.Register(taken.Kind, taken.Target == PunchTarget.Head ? StruckPart.Head : StruckPart.Torso, StanceRules.PunchSide(Bout.Cpu.State, _opponent.Stance), -1, Bout.ReactionMult(taken));
            }
        }

        // Slice F4 R5: a Counter by either boxer (never both on one tick) shows its own text; a newer one replaces it, other hits do not.
        if (AiSwitch.Enabled && Bout.PlayerStrike is { Counter: true })
        {
            ShowCounter(byPlayer: true);
        }
        else if (AiSwitch.Enabled && Bout.CpuStrike is { Counter: true })
        {
            ShowCounter(byPlayer: false);
        }

        var hitPose = _hitReaction.Step();
        LastReaction = hitPose;
        ReactionPose? reaction = hitPose.HeadPitchDeg != 0 || hitPose.HeadYawDeg != 0 || hitPose.TorsoPitchDeg != 0 || hitPose.RockBackH != 0 ? hitPose : null;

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

        _upperOffset = offset;
        Struck = new StruckPose(offset.X - (hitPose.RockBackH * _attackerHeight), offset.Y, hitPose.TorsoPitchDeg, hitPose.HeadPitchDeg);
        var (landing, squash, missLift, missDip) = LandedPunchLook(offset, blend);
        _animator.Apply(blend, offset, lean, landing, reaction, squash, missLift, Fighter.State, missDip);

        _tick++;
        _opponent.PoseAfterTick();

        _contactLabel.Text = _banner.Text;
        _contactLabel.Visible = _banner.IsVisible;
        _comboLabel.Text = _comboBanner.Text;
        _comboLabel.Visible = _comboBanner.IsVisible;
        _hitTakenLabel.Text = _hitTakenBanner.Text;
        _hitTakenLabel.Visible = _hitTakenBanner.IsVisible;
        _counterLabel.Text = _counterBanner.Text;
        _counterLabel.Visible = _counterBanner.IsVisible;
        _staminaHud.Refresh(Bout.Player.Stamina, Bout.Cpu.Stamina);
        _healthHud.Refresh(AiSwitch.Enabled ? Bout : null);
        LastTickUsec = Time.GetTicksUsec() - startedUsec;
    }

    /// <summary>Starts the Counter text: white for the player's, the warm red of the "Hit by CPU" text for the CPU's.</summary>
    private void ShowCounter(bool byPlayer)
    {
        _counterBanner.ShowCounter(byPlayer);
        _counterLabel.AddThemeColorOverride("font_color", byPlayer ? AimHeadColor : HitTakenColor);
        GD.Print(_counterBanner.Text);
    }

    /// <summary>
    /// The landed-punch look of this tick (issue #21): while the current punch will land, the plan that stops the glove on the struck boxer as it is
    /// posed right now (its reaction included) at the player's chosen target (issue #24); from the contact tick, the glove squash. A punch that will
    /// not land only gets the vertical glove move toward the height it would have aimed at. Nothing when the look is off.
    /// </summary>
    private (LandingPunch? Landing, GloveSquashState? Squash, double MissLift, UppercutShape? MissDip) LandedPunchLook(Vector3 offset, PoseBlend blend)
    {
        if (!HitReactionSwitch.Enabled)
        {
            LastPlan = null;
            _squash.Stop();
            return (null, null, 0.0, null);
        }

        LandingPunch? landing = null;
        var missLift = 0.0;
        UppercutShape? missDip = null;
        LastPlan = null;
        if (Fighter.Target is { } target && !Fighter.PunchInReach)
        {
            missLift = _contact.MissLiftM(_animator.RestArm(StanceRules.PunchSide(Fighter.State, _stance)), _opponent.Struck, target, _attackerHeight, IsUppercut(Fighter.State));
            missDip = HookStyleOf(Fighter.State, StanceRules.PunchSide(Fighter.State, _stance), 0.0)?.Up;
        }

        if (Fighter.PunchInReach)
        {
            var side = StanceRules.PunchSide(Fighter.State, _stance);
            var yaw = PoseBlend.FullTurnDeg(Fighter.State, _moves.Visual, _stance);
            var hook = HookStyleOf(Fighter.State, side, blend.HookArc);
            var plan = _contact.Plan(_animator.RestArm(side), Fighter.OpponentX - Fighter.X, _opponent.Struck, new UpperState(yaw, new Vec3(offset.X, offset.Y, offset.Z)), Fighter.Target ?? PunchTarget.Head, hook);
            hook = hook?.WithPlan(plan);
            landing = new LandingPunch(_contact, plan, new Clearance(Fighter.OpponentX - Fighter.X, _opponent.Struck), hook);
            LastPlan = plan;
            if (Fighter.Contact != ContactKind.None && !_frozen && Fighter.PunchWillLand && _playerOutcome == HitOutcome.Landed)
            {
                _squash.Start(side);
                var peakMult = AiSwitch.Enabled && Bout.PlayerStrike is { } landed ? Bout.ReactionMult(landed) : 1.0;
                ImpactLanded?.Invoke(new ContactImpact(Fighter.Contact, plan.Part, side, 1, peakMult));
            }
        }

        return (landing, _squash.Step(), missLift, missDip);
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
        var yaw = PoseBlend.FullTurnDeg(move, _moves.Visual, _stance);
        var side = StanceRules.PunchSide(move, _stance);
        return _contact.HeadReachLimit(
            _animator.RestArm(side),
            _opponent.Struck,
            new UpperState(yaw, new Vec3(_upperOffset.X, _upperOffset.Y, _upperOffset.Z)),
            _moves.MinSeparationM,
            Fighter.EffectiveReachM(move),
            HookStyleOf(move, side, 0.0));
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
            return HookStyle.ForUppercut(_moves.Visual, _attackerHeight, arm.UpperLength, _contact.LegalFloorY(arm, _opponent.Struck), move == Fighter.State && Fighter.Phase == MovePhase.Startup);
        }

        return move is FighterState.LeadHook or FighterState.RearHook
            ? HookStyle.For(_moves.Visual, _attackerHeight, _attackerWidth, arcShare, _animator.RestArm(side).UpperLength)
            : null;
    }

    private static bool IsUppercut(FighterState move) => move is FighterState.LeadUppercut or FighterState.RearUppercut;

    internal static Label MakeLabel(string name, string text, int fontSize)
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
