using System;

namespace Boxing.Core;

/// <summary>Which part of the camera script the rig is in.</summary>
public enum CameraPhase
{
    /// <summary>Intro, zoomed out: the whole ring is in frame.</summary>
    IntroHold,

    /// <summary>Intro, dollying in to the fight framing.</summary>
    IntroZoom,

    /// <summary>Following the human player; stays here until Reset.</summary>
    Follow,
}

/// <summary>
/// Where the side-on camera is. It sits on +Z at <see cref="Distance"/> from the fight plane (world Z = 0) at
/// <see cref="Height"/>, and looks at (<see cref="X"/>, <see cref="LookHeight"/>, 0). It never yaws or rolls.
/// </summary>
public readonly record struct CameraPose(double X, double Height, double LookHeight, double Distance, double FovDeg, CameraPhase Phase)
{
    /// <summary>X of the look-at point: always the camera's own X, so the view direction never yaws.</summary>
    public double LookX => X;

    public double YawDeg => 0;

    public double RollDeg => 0;
}

/// <summary>Pinhole projection of a world point into a <see cref="CameraPose"/>'s frame (vertical FOV, like Godot's default).</summary>
public static class CameraProjection
{
    /// <summary>Width of the fight plane the frame shows straight ahead: 2 x tan(fov / 2) x distance x aspect.</summary>
    public static double VisibleWidth(double distance, double fovDeg, double aspect) =>
        2 * Math.Tan(fovDeg * Math.PI / 360.0) * distance * aspect;

    /// <summary>
    /// The point in normalised frame coordinates (x to the right, y up, both -1..1 inside the frame), or null when it is behind the camera.
    /// </summary>
    public static (double X, double Y)? Project(CameraPose pose, double aspect, double wx, double wy, double wz)
    {
        // Camera at (X, Height, Distance) looking at (X, LookHeight, 0): forward has no X part, so right is always +X.
        var fy = pose.LookHeight - pose.Height;
        var fz = -pose.Distance;
        var length = Math.Sqrt((fy * fy) + (fz * fz));
        fy /= length;
        fz /= length;
        var uy = -fz; // up = right x forward = (0, -fz, fy)
        var uz = fy;

        var vx = wx - pose.X;
        var vy = wy - pose.Height;
        var vz = wz - pose.Distance;
        var depth = (vy * fy) + (vz * fz);
        if (depth <= 1e-9)
        {
            return null;
        }

        var tan = Math.Tan(pose.FovDeg * Math.PI / 360.0);
        var x = vx / depth / (tan * aspect);
        var y = ((vy * uy) + (vz * uz)) / depth / tan;
        return (x, y);
    }

    /// <summary>True when the world point is inside the frame (edges count as inside).</summary>
    public static bool IsInFrame(CameraPose pose, double aspect, double wx, double wy, double wz)
    {
        var p = Project(pose, aspect, wx, wy, wz);
        return p is { } v && Math.Abs(v.X) <= 1 && Math.Abs(v.Y) <= 1;
    }
}
