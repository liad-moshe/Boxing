using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Boxing.Core;

/// <summary>Attacker side of a landed punch: touch and penetration tolerances (m), reach caps and the glove squash (frame counts are physics ticks).</summary>
public sealed record ContactTuning(
    double TouchToleranceM,
    double PenetrationToleranceM,
    double LeanInMaxDeg,
    double MaxArmStretch,
    double SquashShare,
    int SquashAttackFrames,
    int SquashHoldFrames,
    int SquashReturnFrames);

/// <summary>The struck boxer's peak amounts for one punch kind: degrees, a fraction of H, and the envelope frame counts.</summary>
public sealed record PunchReaction(double HeadPitchDeg, double HeadYawDeg, double TorsoPitchDeg, double RockBackH, int AttackFrames, int HoldFrames, int ReturnFrames);

/// <summary>Struck boxer side: jab and cross peaks, the head share of a torso hit, the stack cap (share of the cross peak) and a test ceiling.</summary>
public sealed record ReactionTuning(PunchReaction Jab, PunchReaction Cross, double BodyHitHeadShare, double StackCapShare, double MaxHeadDisplacementM);

/// <summary>
/// Player-chosen target aim (issue #24): where on the head and on the torso the glove centre aims (shares of the part's height span), the test
/// thresholds, and the cap of a missed punch's vertical glove move (fraction of the attacker's height).
/// </summary>
public sealed record AimTuning(
    double HeadHeightShare,
    double BodyHeightShare,
    double HeightToleranceM,
    double MinHeadBodyGapM,
    double MaxShortfallM,
    double MissMaxOffsetH,
    double MaxDrawBackM,
    double MinHeadWindowM,
    double MaxClampStepM)
{
    public double Share(PunchTarget target) => target == PunchTarget.Head ? HeadHeightShare : BodyHeightShare;
}

/// <summary>The open guard pose for one struck part (issue #22): glove moves as fractions of the struck boxer's W (outward) and H (up, back); the elbow hint follows by its shares.</summary>
public sealed record GuardOpenPose(double OutwardW, double UpH, double BackH, double ElbowOutwardShare, double ElbowUpShare);

/// <summary>Guard-open envelope frame counts for one punch kind (physics ticks).</summary>
public sealed record GuardOpenTiming(int AttackFrames, int HoldFrames, int ReturnFrames);

/// <summary>Extra X3 (issue #22): the struck boxer's guard parts on a landing punch. Head and Body are the two open poses; ClearToleranceM and OpeningOverlapM are test thresholds.</summary>
public sealed record GuardOpenTuning(GuardOpenPose Head, GuardOpenPose Body, GuardOpenTiming Jab, GuardOpenTiming Cross, double ClearToleranceM, double OpeningOverlapM)
{
    public GuardOpenTiming Timing(ContactKind kind) => kind == ContactKind.Cross ? Cross : Jab;
}

/// <summary>One punch kind's puff: sphere and ray sizes as shares of the attacker's glove radius, and the grow and fade frame counts.</summary>
public sealed record PuffSize(double CoreRadiusGloveShare, double RayLengthGloveShare, int GrowFrames, int FadeFrames);

/// <summary>Extra X1 (issue #22): the impact puff. Colour is #RRGGBB.</summary>
public sealed record PuffTuning(PuffSize Jab, PuffSize Cross, double RayThicknessGloveShare, int RayCount, string Color)
{
    public PuffSize Size(ContactKind kind) => kind == ContactKind.Cross ? Cross : Jab;
}

/// <summary>Thrown when hit-reaction data is invalid; the message names the bad key.</summary>
public sealed class HitReactionDataException : Exception
{
    public HitReactionDataException(string message)
        : base(message)
    {
    }
}

/// <summary>Landed-punch contact and hit-reaction tuning, parsed and validated from data/balance/hit-reaction.json text (issue #21). Animation only.</summary>
public sealed record HitReactionTuning(ContactTuning Contact, ReactionTuning Reaction, AimTuning Aim, GuardOpenTuning GuardOpen, PuffTuning Puff)
{
    public static HitReactionTuning Parse(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new HitReactionDataException($"hit-reaction data is not valid JSON: {ex.Message}");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var c = Require(root, "contact", "root");
            var contact = new ContactTuning(
                Positive(c, "touchToleranceM", "contact"),
                Positive(c, "penetrationToleranceM", "contact"),
                Range(c, "leanInMaxDeg", "contact", 0, 35),
                Range(c, "maxArmStretch", "contact", 0, 0.3),
                Range(c, "squashShare", "contact", 0.5, 1),
                Whole(c, "squashAttackFrames", "contact", 1),
                Whole(c, "squashHoldFrames", "contact", 0),
                Whole(c, "squashReturnFrames", "contact", 1));

            var r = Require(root, "reaction", "root");
            var jab = ParsePunch(r, "jab");
            var cross = ParsePunch(r, "cross");
            AtLeastJab("headPitchDeg", cross.HeadPitchDeg, jab.HeadPitchDeg);
            AtLeastJab("headYawDeg", cross.HeadYawDeg, jab.HeadYawDeg);
            AtLeastJab("torsoPitchDeg", cross.TorsoPitchDeg, jab.TorsoPitchDeg);
            AtLeastJab("rockBackH", cross.RockBackH, jab.RockBackH);
            AtLeastJab("attackFrames", cross.AttackFrames, jab.AttackFrames);
            AtLeastJab("holdFrames", cross.HoldFrames, jab.HoldFrames);
            AtLeastJab("returnFrames", cross.ReturnFrames, jab.ReturnFrames);

            return new HitReactionTuning(
                contact,
                new ReactionTuning(
                    jab,
                    cross,
                    Range(r, "bodyHitHeadShare", "reaction", 0, 1),
                    AtLeast(r, "stackCapShare", "reaction", 1),
                    Positive(r, "maxHeadDisplacementM", "reaction")),
                ParseAim(Require(root, "aim", "root")),
                ParseGuardOpen(Require(root, "guardOpen", "root")),
                ParsePuff(Require(root, "puff", "root")));
        }
    }

    private static GuardOpenTuning ParseGuardOpen(JsonElement g) => new(
        ParseOpenPose(g, "head", -0.2, 0),
        ParseOpenPose(g, "body", 0, 0.15),
        ParseOpenTiming(g, "jab"),
        ParseOpenTiming(g, "cross"),
        Positive(g, "clearToleranceM", "guardOpen"),
        Positive(g, "openingOverlapM", "guardOpen"));

    private static GuardOpenPose ParseOpenPose(JsonElement g, string part, double minUp, double maxUp)
    {
        var el = Require(g, part, "guardOpen");
        var where = "guardOpen." + part;
        return new GuardOpenPose(
            Range(el, "outwardW", where, 0, 0.5),
            Range(el, "upH", where, minUp, maxUp),
            Range(el, "backH", where, 0, 0.1),
            Range(el, "elbowOutwardShare", where, 0, 1.5),
            Range(el, "elbowUpShare", where, 0, 1.5));
    }

    private static GuardOpenTiming ParseOpenTiming(JsonElement g, string kind)
    {
        var el = Require(g, kind, "guardOpen");
        var where = "guardOpen." + kind;
        return new GuardOpenTiming(Whole(el, "attackFrames", where, 1), Whole(el, "holdFrames", where, 0), Whole(el, "returnFrames", where, 1));
    }

    private static PuffTuning ParsePuff(JsonElement p)
    {
        var jab = ParsePuffSize(p, "jab");
        var cross = ParsePuffSize(p, "cross");
        AtLeastJab("coreRadiusGloveShare", cross.CoreRadiusGloveShare, jab.CoreRadiusGloveShare, "puff");
        AtLeastJab("rayLengthGloveShare", cross.RayLengthGloveShare, jab.RayLengthGloveShare, "puff");
        AtLeastJab("growFrames", cross.GrowFrames, jab.GrowFrames, "puff");
        AtLeastJab("fadeFrames", cross.FadeFrames, jab.FadeFrames, "puff");
        var thickness = Range(p, "rayThicknessGloveShare", "puff", 1e-9, 0.5);
        var rayCount = Whole(p, "rayCount", "puff", 0);
        if (rayCount > 16 || rayCount % 2 != 0)
        {
            throw new HitReactionDataException($"puff.rayCount must be an even whole number from 0 to 16, got {rayCount}");
        }

        var color = Require(p, "color", "puff");
        var text = color.ValueKind == JsonValueKind.String ? color.GetString() ?? string.Empty : string.Empty;
        if (!Regex.IsMatch(text, "^#[0-9a-fA-F]{6}$"))
        {
            throw new HitReactionDataException($"puff.color must be # plus 6 hex digits, got '{text}'");
        }

        return new PuffTuning(jab, cross, thickness, rayCount, text);
    }

    private static PuffSize ParsePuffSize(JsonElement p, string kind)
    {
        var el = Require(p, kind, "puff");
        var where = "puff." + kind;
        return new PuffSize(Range(el, "coreRadiusGloveShare", where, 1e-9, 1.5), Range(el, "rayLengthGloveShare", where, 0, 3), Whole(el, "growFrames", where, 1), Whole(el, "fadeFrames", where, 1));
    }

    private static PunchReaction ParsePunch(JsonElement reaction, string kind)
    {
        var el = Require(reaction, kind, "reaction");
        var where = "reaction." + kind;
        return new PunchReaction(
            AtLeast(el, "headPitchDeg", where, 0),
            AtLeast(el, "headYawDeg", where, 0),
            AtLeast(el, "torsoPitchDeg", where, 0),
            AtLeast(el, "rockBackH", where, 0),
            Whole(el, "attackFrames", where, 1),
            Whole(el, "holdFrames", where, 0),
            Whole(el, "returnFrames", where, 1));
    }

    private static AimTuning ParseAim(JsonElement aim) => new(
        Share(aim, "headHeightShare"),
        Share(aim, "bodyHeightShare"),
        Positive(aim, "heightToleranceM", "aim"),
        Positive(aim, "minHeadBodyGapM", "aim"),
        Positive(aim, "maxShortfallM", "aim"),
        Positive(aim, "missMaxOffsetH", "aim"),
        Positive(aim, "maxDrawBackM", "aim"),
        Positive(aim, "minHeadWindowM", "aim"),
        Positive(aim, "maxClampStepM", "aim"));

    private static double Share(JsonElement parent, string name)
    {
        var value = Number(parent, name, "aim");
        return value > 0 && value < 1 ? value : throw new HitReactionDataException($"aim.{name} must be strictly between 0 and 1, got {value}");
    }

    private static void AtLeastJab(string key, double cross, double jab, string block = "reaction")
    {
        if (cross < jab)
        {
            throw new HitReactionDataException($"{block}.cross.{key} ({cross}) must be at least {block}.jab.{key} ({jab}): the cross is the harder punch");
        }
    }

    private static JsonElement Require(JsonElement parent, string name, string where)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            throw new HitReactionDataException($"missing '{name}' in {where} ({where}.{name})");
        }

        return value;
    }

    private static double Number(JsonElement parent, string name, string where)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetDouble(out var value) || double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new HitReactionDataException($"{where}.{name} must be a number");
        }

        return value;
    }

    private static double Positive(JsonElement parent, string name, string where)
    {
        var value = Number(parent, name, where);
        return value > 0 ? value : throw new HitReactionDataException($"{where}.{name} must be greater than 0, got {value}");
    }

    private static double AtLeast(JsonElement parent, string name, string where, double min)
    {
        var value = Number(parent, name, where);
        return value >= min ? value : throw new HitReactionDataException($"{where}.{name} must be {min} or more, got {value}");
    }

    private static double Range(JsonElement parent, string name, string where, double min, double max)
    {
        var value = Number(parent, name, where);
        return value >= min && value <= max ? value : throw new HitReactionDataException($"{where}.{name} must be between {min} and {max}, got {value}");
    }

    private static int Whole(JsonElement parent, string name, string where, int min)
    {
        var el = Require(parent, name, where);
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out var value) || value < min)
        {
            throw new HitReactionDataException($"{where}.{name} must be a whole number of at least {min}, got {el}");
        }

        return value;
    }
}
