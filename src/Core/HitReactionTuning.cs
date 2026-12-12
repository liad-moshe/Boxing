using System;
using System.Text.Json;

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
public sealed record ReactionTuning(PunchReaction Jab, PunchReaction Cross, PunchReaction Hook, PunchReaction Uppercut, double BodyHitHeadShare, double StackCapShare, double MaxHeadDisplacementM);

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
    double MaxClampStepM,
    double UppercutHeadHeightShare)
{
    /// <summary>The aim share of the target's span; an uppercut aims its Head punches lower, at the chin and jaw (issue #27 step 3).</summary>
    public double Share(PunchTarget target, bool uppercut = false) =>
        target == PunchTarget.Body ? BodyHeightShare : uppercut ? UppercutHeadHeightShare : HeadHeightShare;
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
public sealed record HitReactionTuning(ContactTuning Contact, ReactionTuning Reaction, AimTuning Aim)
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

            // Issue #27 step 2: a hook never reacts harder than the cross in any amount, so the stack cap (a share of the cross's peak) stays valid.
            var hook = ParsePunch(r, "hook");
            AtMostCross("headPitchDeg", hook.HeadPitchDeg, cross.HeadPitchDeg);
            AtMostCross("headYawDeg", hook.HeadYawDeg, cross.HeadYawDeg);
            AtMostCross("torsoPitchDeg", hook.TorsoPitchDeg, cross.TorsoPitchDeg);
            AtMostCross("rockBackH", hook.RockBackH, cross.RockBackH);

            // Issue #27 step 3: an uppercut is held to the same rule (it mostly tips the head back; every amount is at most the cross's).
            var uppercut = ParsePunch(r, "uppercut");
            AtMostCross("headPitchDeg", uppercut.HeadPitchDeg, cross.HeadPitchDeg, "uppercut");
            AtMostCross("headYawDeg", uppercut.HeadYawDeg, cross.HeadYawDeg, "uppercut");
            AtMostCross("torsoPitchDeg", uppercut.TorsoPitchDeg, cross.TorsoPitchDeg, "uppercut");
            AtMostCross("rockBackH", uppercut.RockBackH, cross.RockBackH, "uppercut");

            return new HitReactionTuning(
                contact,
                new ReactionTuning(
                    jab,
                    cross,
                    hook,
                    uppercut,
                    Range(r, "bodyHitHeadShare", "reaction", 0, 1),
                    AtLeast(r, "stackCapShare", "reaction", 1),
                    Positive(r, "maxHeadDisplacementM", "reaction")),
                ParseAim(Require(root, "aim", "root")));
        }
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
        Positive(aim, "maxClampStepM", "aim"),
        Share(aim, "uppercutHeadHeightShare"));

    private static double Share(JsonElement parent, string name)
    {
        var value = Number(parent, name, "aim");
        return value > 0 && value < 1 ? value : throw new HitReactionDataException($"aim.{name} must be strictly between 0 and 1, got {value}");
    }

    private static void AtLeastJab(string key, double cross, double jab)
    {
        if (cross < jab)
        {
            throw new HitReactionDataException($"reaction.cross.{key} ({cross}) must be at least reaction.jab.{key} ({jab}): the cross is the harder punch");
        }
    }

    private static void AtMostCross(string key, double amount, double cross, string kind = "hook")
    {
        if (amount > cross)
        {
            throw new HitReactionDataException($"reaction.{kind}.{key} ({amount}) must be at most reaction.cross.{key} ({cross}): a {kind} is never harder than the cross");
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
