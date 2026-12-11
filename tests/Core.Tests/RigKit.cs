using System;

namespace Boxing.Core.Tests;

/// <summary>Helpers shared by the camera rig tests: fixed-step runs and the shipped fight-plane set-up.</summary>
internal static class RigKit
{
    public const double Dt = 1.0 / 60.0;

    public static readonly double Wide = 16.0 / 9.0;
    public static readonly double Standard = 4.0 / 3.0;
    public static readonly double UltraWide = 21.0 / 9.0;

    public static readonly double[] Aspects = { 16.0 / 9.0, 4.0 / 3.0, 21.0 / 9.0 };

    public static CameraTuning Tuning { get; } = TestData.Camera();

    public static double PlayerStartX => TestData.Roster().PlayerX;

    public static double OpponentX => TestData.Roster().OpponentX;

    public static double IntroSeconds => Tuning.Intro.HoldSeconds + Tuning.Intro.ZoomSeconds;

    public static int Ticks(double seconds, double dt) => (int)Math.Round(seconds / dt);

    /// <summary>Runs whole ticks covering <paramref name="seconds"/> with the player and opponent standing still; returns the last pose.</summary>
    public static CameraPose Run(FightCameraRig rig, double seconds, double playerX, double opponentX, double aspect = 16.0 / 9.0, double dt = Dt)
    {
        var pose = rig.Pose;
        for (var i = 0; i < Ticks(seconds, dt); i++)
        {
            pose = rig.Tick(dt, playerX, opponentX, aspect);
        }

        return pose;
    }

    /// <summary>A rig that has finished the intro and stood still for ten smoothing constants: Follow, settled.</summary>
    public static FightCameraRig Settled(double playerX, double opponentX, double aspect = 16.0 / 9.0)
    {
        var rig = new FightCameraRig(Tuning);
        Run(rig, IntroSeconds + (10 * Tuning.Follow.SmoothSeconds), playerX, opponentX, aspect);
        return rig;
    }

    /// <summary>The player X per tick for a walk from <paramref name="current"/> to <paramref name="target"/> at the shipped walk speed (or at <paramref name="speedMps"/> when given).</summary>
    public static double Step(double current, double target, double dt = Dt, double? speedMps = null)
    {
        var speed = (speedMps ?? TestData.Moves().WalkSpeedMps) * dt;
        return Math.Abs(target - current) <= speed ? target : current + (Math.Sign(target - current) * speed);
    }

    /// <summary>Visible width at the fight plane for the pose's effective distance.</summary>
    public static double Width(CameraPose pose, double aspect) => CameraProjection.VisibleWidth(pose.Distance, pose.FovDeg, aspect);

    public static bool AllCornersInFrame(CameraPose pose, double aspect, CameraTuning tuning)
    {
        foreach (var sx in new[] { -1.0, 1.0 })
        {
            foreach (var sz in new[] { -1.0, 1.0 })
            {
                if (!CameraProjection.IsInFrame(pose, aspect, sx * tuning.Ring.HalfWidthM, 0, sz * tuning.Ring.HalfDepthM))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
