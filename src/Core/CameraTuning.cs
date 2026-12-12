using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>The fixed framing shipped before the dynamic camera (read-only reference).</summary>
public sealed record CameraBaseline(double DistanceM, double HeightM, double LookHeightM, double FovDeg);

/// <summary>Half sizes of the ring floor in metres; the scene builds the floor from these.</summary>
public sealed record CameraRing(double HalfWidthM, double HalfDepthM);

/// <summary>Match start: hold at the start pose, then zoom (dolly) to the end pose. Times in real seconds, distances in metres.</summary>
public sealed record CameraIntro(
    double HoldSeconds,
    double ZoomSeconds,
    CameraEasing Easing,
    double StartDistanceM,
    double EndDistanceM,
    double StartHeightM,
    double EndHeightM,
    double StartLookHeightM,
    double EndLookHeightM,
    double StartFovDeg,
    double EndFovDeg);

/// <summary>Follow rule values: share toward the player, smoothing time constant, limits (metres), frame delta cap (seconds).</summary>
public sealed record CameraFollow(double PlayerShare, double SmoothSeconds, double MaxCameraOffsetM, double EdgeMarginM, double MaxFrameDeltaSeconds);

/// <summary>Contact punch-in: peak push-in per landed jab and cross, the cap (metres), eased ramp, hold at the peak and eased fall times (seconds).</summary>
public sealed record CameraPunchIn(double JabM, double CrossM, double MaxM, double AttackSeconds, double HoldSeconds, double ReturnSeconds);

/// <summary>Thrown when camera data is invalid; the message names the bad key.</summary>
public sealed class CameraDataException : Exception
{
    public CameraDataException(string message)
        : base(message)
    {
    }
}

/// <summary>Dynamic fight camera tuning, parsed and validated from data/balance/camera.json text.</summary>
public sealed record CameraTuning(CameraBaseline Baseline, CameraRing Ring, CameraIntro Intro, CameraFollow Follow, CameraPunchIn PunchIn)
{
    /// <summary>Longest allowed zoom; keeps the intro reading as quick.</summary>
    public const double MaxZoomSeconds = 1.5;

    /// <summary>The push-in cap may be at most this fraction of the zoomed-in distance.</summary>
    public const double MaxPunchInShareOfEndDistance = 0.1;

    public static CameraTuning Parse(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new CameraDataException($"camera data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var baseline = Require(root, "baseline", "root");
            var ring = Require(root, "ring", "root");
            var intro = Require(root, "intro", "root");
            var follow = Require(root, "follow", "root");
            var punch = Require(root, "punchIn", "root");

            var parsedBaseline = new CameraBaseline(
                Positive(baseline, "distanceM", "baseline"),
                Positive(baseline, "heightM", "baseline"),
                Number(baseline, "lookHeightM", "baseline"),
                Fov(baseline, "fovDeg", "baseline"));
            var parsedRing = new CameraRing(Positive(ring, "halfWidthM", "ring"), Positive(ring, "halfDepthM", "ring"));

            var zoom = Positive(intro, "zoomSeconds", "intro");
            if (zoom > MaxZoomSeconds)
            {
                throw new CameraDataException($"intro.zoomSeconds must be at most {MaxZoomSeconds}, got {zoom}");
            }

            var parsedIntro = new CameraIntro(
                NonNegative(intro, "holdSeconds", "intro"),
                zoom,
                Easing(intro),
                Positive(intro, "startDistanceM", "intro"),
                Positive(intro, "endDistanceM", "intro"),
                Positive(intro, "startHeightM", "intro"),
                Positive(intro, "endHeightM", "intro"),
                Number(intro, "startLookHeightM", "intro"),
                Number(intro, "endLookHeightM", "intro"),
                Fov(intro, "startFovDeg", "intro"),
                Fov(intro, "endFovDeg", "intro"));
            if (parsedIntro.EndDistanceM >= parsedIntro.StartDistanceM || parsedIntro.EndDistanceM >= parsedBaseline.DistanceM)
            {
                throw new CameraDataException(
                    $"intro.endDistanceM ({parsedIntro.EndDistanceM}) must be smaller than intro.startDistanceM ({parsedIntro.StartDistanceM}) and baseline.distanceM ({parsedBaseline.DistanceM})");
            }

            var share = Number(follow, "playerShare", "follow");
            if (!(share > 0 && share < 1))
            {
                throw new CameraDataException($"follow.playerShare must be greater than 0 and less than 1, got {share}");
            }

            var parsedFollow = new CameraFollow(
                share,
                Positive(follow, "smoothSeconds", "follow"),
                NonNegative(follow, "maxCameraOffsetM", "follow"),
                NonNegative(follow, "edgeMarginM", "follow"),
                Positive(follow, "maxFrameDeltaSeconds", "follow"));
            if (parsedFollow.MaxCameraOffsetM > parsedRing.HalfWidthM)
            {
                throw new CameraDataException(
                    $"follow.maxCameraOffsetM ({parsedFollow.MaxCameraOffsetM}) must not be larger than ring.halfWidthM ({parsedRing.HalfWidthM})");
            }

            var parsedPunch = new CameraPunchIn(
                NonNegative(punch, "jabM", "punchIn"),
                NonNegative(punch, "crossM", "punchIn"),
                NonNegative(punch, "maxM", "punchIn"),
                Positive(punch, "attackSeconds", "punchIn"),
                NonNegative(punch, "holdSeconds", "punchIn"),
                Positive(punch, "returnSeconds", "punchIn"));
            if (parsedPunch.MaxM < Math.Max(parsedPunch.JabM, parsedPunch.CrossM))
            {
                throw new CameraDataException(
                    $"punchIn.maxM ({parsedPunch.MaxM}) must not be smaller than punchIn.jabM ({parsedPunch.JabM}) or punchIn.crossM ({parsedPunch.CrossM})");
            }

            var cap = MaxPunchInShareOfEndDistance * parsedIntro.EndDistanceM;
            if (parsedPunch.MaxM > cap)
            {
                throw new CameraDataException($"punchIn.maxM ({parsedPunch.MaxM}) must be at most 0.1 x intro.endDistanceM ({cap})");
            }

            return new CameraTuning(parsedBaseline, parsedRing, parsedIntro, parsedFollow, parsedPunch);
        }
    }

    private static CameraEasing Easing(JsonElement intro)
    {
        var el = Require(intro, "easing", "intro");
        var name = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
        return name switch
        {
            "easeOutCubic" => CameraEasing.EaseOutCubic,
            "smoothstep" => CameraEasing.Smoothstep,
            "linear" => CameraEasing.Linear,
            _ => throw new CameraDataException($"intro.easing must be easeOutCubic, smoothstep or linear, got {el}"),
        };
    }

    private static JsonElement Require(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new CameraDataException(where == "root" ? $"missing '{name}'" : $"missing '{where}.{name}'");
        }

        return value;
    }

    private static double Number(JsonElement parent, string name, string where)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new CameraDataException($"{where}.{name} must be a number");
        }

        return value;
    }

    private static double Positive(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value > 0 ? value : throw new CameraDataException($"{where}.{name} must be greater than 0, got {value}");
    }

    private static double NonNegative(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value >= 0 ? value : throw new CameraDataException($"{where}.{name} must be 0 or more, got {value}");
    }

    private static double Fov(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value > 0 && value < 180 ? value : throw new CameraDataException($"{where}.{name} must be greater than 0 and less than 180, got {value}");
    }
}
