using System;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>Thrown when ai-opponent data is invalid; the message names the bad key.</summary>
public sealed class AiDataException : Exception
{
    public AiDataException(string message)
        : base(message)
    {
    }
}

/// <summary>The AI opponent's tuning (docs/specs/ai-opponent.md Balance values), parsed and validated from data/balance/ai-opponent.json text. Frame counts are ticks, distances metres.</summary>
public sealed record AiTuning(
    int IdleFrames,
    int DelayFrames,
    double InsideReachM,
    double RangeSlackM,
    int MeasureMinFrames,
    int MeasureMaxFrames,
    double MeasureGuardChance,
    int TellFrames,
    double JabWeight,
    double CrossWeight,
    double OneTwoWeight,
    double BodyChance,
    int BackOffMinFrames,
    int BackOffMaxFrames,
    int PauseMinFrames,
    int PauseMaxFrames,
    int GuardFrames,
    double DefendGuardChance,
    double DefendSlipChance,
    int DefendGuardHoldFrames,
    double DefendMaxGapOverReachM,
    int CpuTextFrames)
{
    public static AiTuning Parse(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new AiDataException($"ai-opponent data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var r = doc.RootElement;
            var measureMin = Frames(r, "measure", "minFrames", 15, 120);
            var backOffMin = Frames(r, "recover", "backOffMinFrames", 0, 60);
            var pauseMin = Frames(r, "recover", "pauseMinFrames", 10, 90);
            var jab = Number(r, "attack", "jabWeight", 0, 10);
            var cross = Number(r, "attack", "crossWeight", 0, 10);
            var oneTwo = Number(r, "attack", "oneTwoWeight", 0, 10);
            if (jab + cross + oneTwo <= 0)
            {
                throw new AiDataException("attack.jabWeight, attack.crossWeight and attack.oneTwoWeight are all 0; at least one must be above 0");
            }

            var guardChance = Number(r, "defend", "guardChance", 0, 1);
            var slipChance = Number(r, "defend", "slipChance", 0, 1);
            if (guardChance + slipChance > 1)
            {
                throw new AiDataException($"defend.guardChance + defend.slipChance must be at most 1, got {guardChance + slipChance}");
            }

            return new AiTuning(
                Frames(r, "start", "idleFrames", 0, 180),
                Frames(r, "perception", "delayFrames", 6, 30),
                Number(r, "approach", "insideReachM", 0, 0.30),
                Number(r, "approach", "rangeSlackM", 0.05, 0.40),
                measureMin,
                Frames(r, "measure", "maxFrames", measureMin, 180),
                Number(r, "measure", "guardChance", 0, 1),
                Frames(r, "measure", "tellFrames", 6, measureMin),
                jab,
                cross,
                oneTwo,
                Number(r, "attack", "bodyChance", 0, 0.6),
                backOffMin,
                Frames(r, "recover", "backOffMaxFrames", backOffMin, 90),
                pauseMin,
                Frames(r, "recover", "pauseMaxFrames", pauseMin, 120),
                Frames(r, "recover", "guardFrames", 0, Math.Min(30, pauseMin)),
                guardChance,
                slipChance,
                Frames(r, "defend", "guardHoldFrames", 10, 90),
                Number(r, "defend", "maxGapOverReachM", 0, 0.5),
                Frames(r, "feedback", "cpuTextFrames", 20, 120));
        }
    }

    private static double Number(JsonElement root, string block, string key, double min, double max)
    {
        var name = $"{block}.{key}";
        if (!root.TryGetProperty(block, out var b) || b.ValueKind != JsonValueKind.Object || !b.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Number)
        {
            throw new AiDataException($"{name} is missing or not a number");
        }

        var d = v.GetDouble();
        return d >= min && d <= max ? d : throw new AiDataException($"{name} must be between {min} and {max}, got {d}");
    }

    private static int Frames(JsonElement root, string block, string key, int min, int max)
    {
        var d = Number(root, block, key, min, max);
        return d == Math.Floor(d) ? (int)d : throw new AiDataException($"{block}.{key} must be a whole number of ticks, got {d}");
    }
}
