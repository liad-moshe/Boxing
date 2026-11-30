using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Idle bounce values (fractions of height H; frame counts are physics ticks).</summary>
public sealed record IdleTuning(double BounceH, int BouncePeriodFrames, int OpponentPhaseOffsetFrames);

/// <summary>Shuffle step values: distances in metres, lift and bob as fractions of H, settle in ticks.</summary>
public sealed record StepTuning(double CycleDistanceM, double MaxGapWideningM, double LiftH, double WalkBobH, int SettleFrames);

/// <summary>Guard sink (fraction of H) and the share of the idle bounce kept while guarding (0..1).</summary>
public sealed record GuardTuning(double CrouchH, double BounceShare);

/// <summary>Jab weight shift: hips toward the opponent and down (fractions of H).</summary>
public sealed record JabTuning(double HipShiftForwardH, double HipDropH);

/// <summary>Cross: hip shift and drop (fractions of H), rear foot pivot and heel lift (degrees), pelvis turn share of the torso turn (0..1).</summary>
public sealed record CrossTuning(double HipShiftForwardH, double HipDropH, double RearFootPivotDeg, double RearHeelLiftDeg, double HipTurnShare);

/// <summary>Slip: hips sideways (fraction of W) and down (fraction of H).</summary>
public sealed record SlipTuning(double HipShiftSideW, double HipDropH);

/// <summary>Transition smoothing: ticks a full-scale hip and foot swing takes, and (shorter) the upper-body lean swing (issue #14 playtest fixes).</summary>
public sealed record SmoothingTuning(int TransitionFrames, int UpperBodyFrames);

/// <summary>Thrown when footwork data is invalid; the message names the bad key.</summary>
public sealed class FootworkDataException : Exception
{
    public FootworkDataException(string message)
        : base(message)
    {
    }
}

/// <summary>Footwork animation tuning, parsed and validated from data/balance/footwork.json text.</summary>
public sealed record FootworkTuning(IdleTuning Idle, StepTuning Step, GuardTuning Guard, JabTuning Jab, CrossTuning Cross, SlipTuning Slip, SmoothingTuning Smoothing)
{
    public static FootworkTuning Parse(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FootworkDataException($"footwork data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var idle = Require(root, "idle", "root");
            var step = Require(root, "step", "root");
            var guard = Require(root, "guard", "root");
            var jab = Require(root, "jab", "root");
            var cross = Require(root, "cross", "root");
            var slip = Require(root, "slip", "root");
            var smoothing = Require(root, "smoothing", "root");

            var cycle = Positive(step, "cycleDistanceM", "step");
            var gap = Positive(step, "maxGapWideningM", "step");
            if (gap > cycle)
            {
                throw new FootworkDataException($"step.maxGapWideningM ({gap}) must not be larger than step.cycleDistanceM ({cycle})");
            }

            return new FootworkTuning(
                new IdleTuning(NonNegative(idle, "bounceH", "idle"), Whole(idle, "bouncePeriodFrames", "idle", 1), Whole(idle, "opponentPhaseOffsetFrames", "idle", 0)),
                new StepTuning(cycle, gap, NonNegative(step, "liftH", "step"), NonNegative(step, "walkBobH", "step"), Whole(step, "settleFrames", "step", 1)),
                new GuardTuning(NonNegative(guard, "crouchH", "guard"), Share(guard, "bounceShare", "guard")),
                new JabTuning(NonNegative(jab, "hipShiftForwardH", "jab"), NonNegative(jab, "hipDropH", "jab")),
                new CrossTuning(
                    NonNegative(cross, "hipShiftForwardH", "cross"),
                    NonNegative(cross, "hipDropH", "cross"),
                    NonNegative(cross, "rearFootPivotDeg", "cross"),
                    NonNegative(cross, "rearHeelLiftDeg", "cross"),
                    Share(cross, "hipTurnShare", "cross")),
                new SlipTuning(NonNegative(slip, "hipShiftSideW", "slip"), NonNegative(slip, "hipDropH", "slip")),
                new SmoothingTuning(Whole(smoothing, "transitionFrames", "smoothing", 1), Whole(smoothing, "upperBodyFrames", "smoothing", 1)));
        }
    }

    private static JsonElement Require(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new FootworkDataException($"missing '{name}' in {where}");
        }

        return value;
    }

    private static double Number(JsonElement parent, string name, string where)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new FootworkDataException($"{where}.{name} must be a number");
        }

        return value;
    }

    private static double Positive(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value > 0 ? value : throw new FootworkDataException($"{where}.{name} must be greater than 0, got {value}");
    }

    private static double NonNegative(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value >= 0 ? value : throw new FootworkDataException($"{where}.{name} must be 0 or more, got {value}");
    }

    private static double Share(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value is >= 0 and <= 1 ? value : throw new FootworkDataException($"{where}.{name} must be between 0 and 1, got {value}");
    }

    private static int Whole(JsonElement parent, string name, string where, int min)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out var value) || value < min)
        {
            throw new FootworkDataException($"{where}.{name} must be a whole number of at least {min}, got {el}");
        }

        return value;
    }
}
