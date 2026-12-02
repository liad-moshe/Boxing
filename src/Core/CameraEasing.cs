using System;

namespace Boxing.Core;

/// <summary>Easing curves allowed for the intro zoom (data/balance/camera.json intro.easing).</summary>
public enum CameraEasing
{
    /// <summary>1 - (1 - u)^3: fast start, soft landing.</summary>
    EaseOutCubic,

    /// <summary>3u^2 - 2u^3.</summary>
    Smoothstep,

    Linear,
}

public static class CameraEasingExtensions
{
    /// <summary>Eased progress for u in 0..1 (clamped); exactly 0 at 0 and exactly 1 at 1.</summary>
    public static double Apply(this CameraEasing easing, double u)
    {
        if (u <= 0)
        {
            return 0;
        }

        if (u >= 1)
        {
            return 1;
        }

        return easing switch
        {
            CameraEasing.EaseOutCubic => 1 - Math.Pow(1 - u, 3),
            CameraEasing.Smoothstep => (3 * u * u) - (2 * u * u * u),
            _ => u,
        };
    }

    /// <summary>The steepest slope of the curve (3 for easeOutCubic, 1.5 for smoothstep, 1 for linear).</summary>
    public static double MaxSlope(this CameraEasing easing) => easing switch
    {
        CameraEasing.EaseOutCubic => 3.0,
        CameraEasing.Smoothstep => 1.5,
        _ => 1.0,
    };
}
