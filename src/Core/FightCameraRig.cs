using System;

namespace Boxing.Core;

/// <summary>
/// The dynamic fight camera: a three-phase script (IntroHold, IntroZoom, Follow) plus a short contact punch-in.
/// Pure logic, driven by elapsed render time; no Godot types. The adapter calls <see cref="Tick"/> once per rendered
/// frame and <see cref="RegisterContact"/> from the physics tick where a punch lands (it is applied on the next Tick).
/// The camera is side-on: only X, distance, height, look height and fov ever change (never yaw or roll).
/// </summary>
public sealed class FightCameraRig
{
    private const double Epsilon = 1e-9;

    private readonly CameraTuning _tuning;
    private double _elapsed;
    private double _smoothedX;
    private bool _seeded;
    private int _pendingJabs;
    private int _pendingCrosses;
    private double _pushStart;
    private double _pushStartVelocity;
    private double _pushPeak;
    private double _pushTime;

    public FightCameraRig(CameraTuning tuning)
    {
        _tuning = tuning;
        Pose = StartPose();
    }

    /// <summary>The pose returned by the last <see cref="Tick"/> (the start pose before the first one).</summary>
    public CameraPose Pose { get; private set; }

    /// <summary>The current punch-in amount in metres (0 when idle): phase distance minus the effective distance.</summary>
    public double PushInM => Amount(_pushTime);

    /// <summary>Back to IntroHold at elapsed 0 with no push-in; the next Tick re-seeds the smoothed X from the target.</summary>
    public void Reset()
    {
        _elapsed = 0;
        _seeded = false;
        _smoothedX = 0;
        _pendingJabs = 0;
        _pendingCrosses = 0;
        _pushStart = 0;
        _pushStartVelocity = 0;
        _pushPeak = 0;
        _pushTime = double.MaxValue;
        Pose = StartPose();
    }

    /// <summary>
    /// A landed player punch (a hook pushes in like the cross). Only landed punches count, and only once the rig is in Follow: contacts during the intro
    /// are ignored. Latched until the next <see cref="Tick"/>; never lost and never applied twice.
    /// </summary>
    public void RegisterContact(ContactKind kind)
    {
        if (Pose.Phase != CameraPhase.Follow)
        {
            return;
        }

        switch (kind)
        {
            case ContactKind.Jab:
                _pendingJabs++;
                break;
            case ContactKind.Cross:
            case ContactKind.LeadHook:
            case ContactKind.RearHook:
            case ContactKind.LeadUppercut:
            case ContactKind.RearUppercut:
                _pendingCrosses++;
                break;
        }
    }

    /// <summary>
    /// Advances by <paramref name="dt"/> real seconds (capped at follow.maxFrameDeltaSeconds; zero or negative changes nothing)
    /// and returns the pose for the given root X positions and window aspect (width / height).
    /// </summary>
    public CameraPose Tick(double dt, double playerX, double opponentX, double aspect)
    {
        if (dt <= 0 && _seeded)
        {
            return Pose;
        }

        dt = Math.Clamp(dt, 0, _tuning.Follow.MaxFrameDeltaSeconds);

        // Contacts latched since the last frame happened at the start of this frame's interval.
        ApplyPendingContacts();

        _elapsed += dt;
        _pushTime += dt;

        var target = (_tuning.Follow.PlayerShare * playerX) + ((1 - _tuning.Follow.PlayerShare) * opponentX);
        if (!_seeded)
        {
            _smoothedX = target;
            _seeded = true;
        }
        else if (dt > 0)
        {
            _smoothedX += (target - _smoothedX) * (1 - Math.Exp(-dt / _tuning.Follow.SmoothSeconds));
        }

        var intro = _tuning.Intro;
        CameraPhase phase;
        double e;
        if (_elapsed < intro.HoldSeconds + Epsilon)
        {
            phase = CameraPhase.IntroHold;
            e = 0;
        }
        else if ((_elapsed - intro.HoldSeconds) / intro.ZoomSeconds < 1 - Epsilon)
        {
            phase = CameraPhase.IntroZoom;
            e = intro.Easing.Apply((_elapsed - intro.HoldSeconds) / intro.ZoomSeconds);
        }
        else
        {
            phase = CameraPhase.Follow;
            e = 1;
        }

        double distance, height, lookHeight, fov;
        switch (phase)
        {
            case CameraPhase.IntroHold:
                distance = intro.StartDistanceM;
                height = intro.StartHeightM;
                lookHeight = intro.StartLookHeightM;
                fov = intro.StartFovDeg;
                break;
            case CameraPhase.Follow:
                distance = intro.EndDistanceM - Amount(_pushTime);
                height = intro.EndHeightM;
                lookHeight = intro.EndLookHeightM;
                fov = intro.EndFovDeg;
                break;
            default:
                distance = Lerp(intro.StartDistanceM, intro.EndDistanceM, e);
                height = Lerp(intro.StartHeightM, intro.EndHeightM, e);
                lookHeight = Lerp(intro.StartLookHeightM, intro.EndLookHeightM, e);
                fov = Lerp(intro.StartFovDeg, intro.EndFovDeg, e);
                break;
        }

        var x = ApplyLimits(_smoothedX * e, playerX, opponentX, distance, fov, aspect);
        Pose = new CameraPose(x, height, lookHeight, distance, fov, phase);
        return Pose;
    }

    private CameraPose StartPose() => new(
        0,
        _tuning.Intro.StartHeightM,
        _tuning.Intro.StartLookHeightM,
        _tuning.Intro.StartDistanceM,
        _tuning.Intro.StartFovDeg,
        CameraPhase.IntroHold);

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);

    private double ApplyLimits(double x, double playerX, double opponentX, double distance, double fov, double aspect)
    {
        var follow = _tuning.Follow;

        // (a) Both boxers in frame. lo and hi are the camera X range that keeps both roots edgeMarginM inside the frame; it is empty
        // (lo > hi) when the frame cannot hold the gap plus both margins (narrow windows). lo and hi are always symmetric about the
        // middle of the two boxers, so widening each bound to include that middle makes the range collapse onto it when it is empty:
        // the camera centres on the two boxers instead of dropping the limit. The result is continuous where lo meets hi, and it is
        // exactly clamp(x, lo, hi) whenever the limit is feasible (then lo <= mid <= hi).
        if (aspect > 0)
        {
            var width = CameraProjection.VisibleWidth(distance, fov, aspect);
            var left = Math.Min(playerX, opponentX);
            var right = Math.Max(playerX, opponentX);
            var mid = (left + right) / 2;
            var lo = right + follow.EdgeMarginM - (width / 2);
            var hi = left - follow.EdgeMarginM + (width / 2);
            x = Math.Clamp(x, Math.Min(lo, mid), Math.Max(hi, mid));
        }

        // (b) The camera never leaves the ring area; this wins over (a).
        return Math.Clamp(x, -follow.MaxCameraOffsetM, follow.MaxCameraOffsetM);
    }

    private void ApplyPendingContacts()
    {
        var punch = _tuning.PunchIn;
        for (var i = 0; i < _pendingJabs; i++)
        {
            StartPush(punch.JabM);
        }

        for (var i = 0; i < _pendingCrosses; i++)
        {
            StartPush(punch.CrossM);
        }

        _pendingJabs = 0;
        _pendingCrosses = 0;
    }

    private void StartPush(double magnitude)
    {
        // The new ramp starts from where the camera is AND at the speed it has now, so a contact never changes the speed in a single instant.
        var current = Amount(_pushTime);
        _pushStartVelocity = Velocity(_pushTime);
        _pushStart = current;
        _pushPeak = Math.Min(current + magnitude, _tuning.PunchIn.MaxM);
        _pushTime = 0;
    }

    /// <summary>
    /// Push-in amount t seconds after the last contact (issue #33: no kink in the speed, so a landing reads as one smooth push). An eased ramp (a cubic
    /// Hermite curve that starts at the current amount and speed and ends at the peak at rest), then a hold at the peak, then a smoothstep fall
    /// peak x (1 - smoothstep(u)) down to exactly 0. A contact during the hold only restarts the ramp, so punches that land less than
    /// attackSeconds + holdSeconds apart make one push, not one pulse per punch.
    /// </summary>
    private double Amount(double t)
    {
        var punch = _tuning.PunchIn;
        if (_pushPeak <= 0)
        {
            return 0;
        }

        if (t < punch.AttackSeconds)
        {
            var s = t / punch.AttackSeconds;
            var s2 = s * s;
            var s3 = s2 * s;
            var amount = (((2 * s3) - (3 * s2) + 1) * _pushStart)
                + (((s3 - (2 * s2)) + s) * punch.AttackSeconds * _pushStartVelocity)
                + (((-2 * s3) + (3 * s2)) * _pushPeak);
            return Math.Clamp(amount, 0, _tuning.PunchIn.MaxM);
        }

        var u = (t - punch.AttackSeconds - punch.HoldSeconds) / punch.ReturnSeconds;
        if (u <= 0)
        {
            return _pushPeak;
        }

        if (u >= 1 - Epsilon)
        {
            return 0;
        }

        return _pushPeak * (1 - (u * u * (3 - (2 * u))));
    }

    /// <summary>The speed of <see cref="Amount"/> in metres per second (the derivative; 0 when idle, at the hold and after the fall).</summary>
    private double Velocity(double t)
    {
        var punch = _tuning.PunchIn;
        if (_pushPeak <= 0)
        {
            return 0;
        }

        if (t < punch.AttackSeconds)
        {
            var s = t / punch.AttackSeconds;
            var s2 = s * s;
            var perS = (((6 * s2) - (6 * s)) * _pushStart)
                + (((3 * s2) - (4 * s) + 1) * punch.AttackSeconds * _pushStartVelocity)
                + (((-6 * s2) + (6 * s)) * _pushPeak);
            return perS / punch.AttackSeconds;
        }

        var u = (t - punch.AttackSeconds - punch.HoldSeconds) / punch.ReturnSeconds;
        return u <= 0 || u >= 1 - Epsilon ? 0 : -_pushPeak * 6 * u * (1 - u) / punch.ReturnSeconds;
    }
}
