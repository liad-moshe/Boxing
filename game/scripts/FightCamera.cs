using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>
/// Thin adapter for the dynamic fight camera (issue #16). Every rendered frame it hands the elapsed time, both boxers'
/// root X values and the window aspect to <see cref="FightCameraRig"/> in Boxing.Core and applies the returned pose to
/// this Camera3D. It reads the fight; nothing in the fight ever reads it. All rules live in Boxing.Core.
/// </summary>
public partial class FightCamera : Camera3D
{
    private CameraTuning _tuning = null!;
    private FightCameraRig _rig = null!;
    private Node3D _player = null!;
    private Node3D _opponent = null!;
    private FightController? _fight;

    /// <summary>The script phase the rig is in (smoke and tests).</summary>
    public CameraPhase Phase => _rig.Pose.Phase;

    /// <summary>The rig's last pose (smoke and tests).</summary>
    public CameraPose Pose => _rig.Pose;

    /// <summary>The camera tuning this camera runs on.</summary>
    public CameraTuning Tuning => _tuning;

    /// <summary>The largest push-in (metres) the camera showed on any rendered frame since <see cref="ResetPeak"/> (smoke and tests).</summary>
    public double PeakPushInM { get; private set; }

    /// <summary>When true the camera holds the old fixed framing (baseline in camera.json) and ignores contacts. For the smoke comparison only.</summary>
    public bool Frozen { get; set; }

    /// <summary>
    /// Smoke only (issue #31). False in the game: the camera follows render-frame time. When true every camera ticks from the physics step with the
    /// fixed physics delta and ignores render frames, so a headless run (render frames timed by the wall clock, with hitches) measures the same
    /// camera every time. Set it before the cameras are created.
    /// </summary>
    public static bool PhysicsDriven { get; set; }

    /// <summary>Call before adding the node to the tree. <paramref name="fight"/> feeds contacts; it may be null.</summary>
    public void Setup(CameraTuning tuning, Node3D player, Node3D opponent, FightController? fight)
    {
        _tuning = tuning;
        _rig = new FightCameraRig(tuning);
        _player = player;
        _opponent = opponent;
        _fight = fight;
    }

    /// <summary>Forgets the recorded peak push-in.</summary>
    public void ResetPeak() => PeakPushInM = 0;

    public override void _Ready()
    {
        Current = true;
        if (_fight is not null)
        {
            _fight.ContactLanded += OnContactLanded;
        }

        // Frame zero already shows the start pose: a zero delta seeds the rig without advancing the intro.
        Apply(_rig.Tick(0, _player.Position.X, _opponent.Position.X, Aspect()));
    }

    public override void _ExitTree()
    {
        if (_fight is not null)
        {
            _fight.ContactLanded -= OnContactLanded;
        }
    }

    public override void _Process(double delta)
    {
        if (!PhysicsDriven)
        {
            Step(delta);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (PhysicsDriven)
        {
            Step(delta);
        }
    }

    private void Step(double delta)
    {
        if (Frozen)
        {
            var b = _tuning.Baseline;
            Apply(new CameraPose(0, b.HeightM, b.LookHeightM, b.DistanceM, b.FovDeg, CameraPhase.Follow));
            return;
        }

        Apply(_rig.Tick(delta, _player.Position.X, _opponent.Position.X, Aspect()));
    }

    // Called in the physics tick where the fight reports contact; the rig applies it on its next render Tick.
    private void OnContactLanded(ContactKind kind)
    {
        if (!Frozen)
        {
            _rig.RegisterContact(kind);
        }
    }

    private double Aspect()
    {
        var size = GetViewport().GetVisibleRect().Size;
        return size.Y > 0f ? size.X / size.Y : 16.0 / 9.0;
    }

    private void Apply(CameraPose pose)
    {
        if (pose.Phase == CameraPhase.Follow && !Frozen)
        {
            PeakPushInM = System.Math.Max(PeakPushInM, _tuning.Intro.EndDistanceM - pose.Distance);
        }

        Fov = (float)pose.FovDeg;
        LookAtFromPosition(
            new Vector3((float)pose.X, (float)pose.Height, (float)pose.Distance),
            new Vector3((float)pose.LookX, (float)pose.LookHeight, 0f),
            Vector3.Up);
    }
}
