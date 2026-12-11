using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Boxing.Core;

/// <summary>One punch of a chain as the combo table sees it: which punch, aimed where (the target of the press tick).</summary>
public readonly record struct ChainPunch(FighterState Move, PunchTarget Target);

/// <summary>
/// One punch of a combo entry. <see cref="State"/> is null when this build cannot throw that punch yet (hooks and uppercuts before steps 2 and 3),
/// so the entry never matches. <see cref="Target"/> is null when either target matches.
/// </summary>
public sealed record ComboStep(string Punch, FighterState? State, PunchTarget? Target);

/// <summary>A named combination from player-moves.json <c>combos.list</c>.</summary>
public sealed record ComboEntry(string Name, IReadOnlyList<ComboStep> Steps)
{
    /// <summary>How many steps name a target (:head / :body); more is more specific.</summary>
    public int Specificity
    {
        get
        {
            var count = 0;
            foreach (var step in Steps)
            {
                if (step.Target is not null)
                {
                    count++;
                }
            }

            return count;
        }
    }
}

/// <summary>The named combinations and the rules that match a chain of punches against them (spec docs/specs/punch-variety-and-pace.md C3 to C5).</summary>
public sealed class ComboTable
{
    private static readonly string[] KnownPunches = { "jab", "cross", "leadHook", "rearHook", "leadUppercut", "rearUppercut" };

    private ComboTable(IReadOnlyList<ComboEntry> entries)
    {
        Entries = entries;
    }

    public IReadOnlyList<ComboEntry> Entries { get; }

    /// <summary>
    /// The entry whose punches equal the chain exactly. When several do, the most specific wins (more :head / :body suffixes), then the earlier one.
    /// Null when none matches.
    /// </summary>
    public ComboEntry? Match(IReadOnlyList<ChainPunch> chain)
    {
        ComboEntry? best = null;
        foreach (var entry in Entries)
        {
            if (entry.Steps.Count == chain.Count && StartsWith(entry, chain) && (best is null || entry.Specificity > best.Specificity))
            {
                best = entry;
            }
        }

        return best;
    }

    /// <summary>True when the chain is the start (a prefix, possibly the whole entry) of at least one entry.</summary>
    public bool IsPrefix(IReadOnlyList<ChainPunch> chain)
    {
        foreach (var entry in Entries)
        {
            if (entry.Steps.Count >= chain.Count && StartsWith(entry, chain))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the chain followed by <paramref name="next"/> is the start of at least one entry (the named-follow-up test of rule C7).</summary>
    public bool IsPrefix(IReadOnlyList<ChainPunch> chain, ChainPunch next)
    {
        foreach (var entry in Entries)
        {
            if (entry.Steps.Count > chain.Count && StartsWith(entry, chain) && StepMatches(entry.Steps[chain.Count], next))
            {
                return true;
            }
        }

        return false;
    }

    private static bool StepMatches(ComboStep step, ChainPunch punch) =>
        step.State == punch.Move && (step.Target is not { } target || target == punch.Target);

    private static bool StartsWith(ComboEntry entry, IReadOnlyList<ChainPunch> chain)
    {
        for (var i = 0; i < chain.Count; i++)
        {
            if (!StepMatches(entry.Steps[i], chain[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Parses <c>combos</c>; throws <see cref="MoveDataException"/> naming the entry (or the key) on anything invalid.</summary>
    internal static ComboTable Parse(JsonElement combos, int maxChainLength)
    {
        if (combos.ValueKind != JsonValueKind.Object || !combos.TryGetProperty("list", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new MoveDataException("missing 'list' (an array of combos) in combos");
        }

        var entries = new List<ComboEntry>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var lists = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var item in list.EnumerateArray())
        {
            index++;
            var name = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new MoveDataException($"combos.list entry {index} has no 'name'");
            }

            var where = $"combos.list entry '{name}'";
            if (!item.TryGetProperty("punches", out var punches) || punches.ValueKind != JsonValueKind.Array)
            {
                throw new MoveDataException($"{where} has no 'punches' list");
            }

            var steps = new List<ComboStep>();
            var key = new List<string>();
            foreach (var p in punches.EnumerateArray())
            {
                steps.Add(ParseStep(p, where));
                key.Add(p.GetString()!);
            }

            if (steps.Count < 2 || steps.Count > maxChainLength)
            {
                throw new MoveDataException($"{where} must have 2 to combo.maxChainLength ({maxChainLength}) punches, got {steps.Count}");
            }

            if (!names.Add(name))
            {
                throw new MoveDataException($"{where} has the same name as an earlier entry");
            }

            if (!lists.Add(string.Join(",", key)))
            {
                throw new MoveDataException($"{where} has the same punch list as an earlier entry");
            }

            entries.Add(new ComboEntry(name, steps));
        }

        return new ComboTable(entries);
    }

    private static ComboStep ParseStep(JsonElement item, string where)
    {
        var text = item.ValueKind == JsonValueKind.String ? item.GetString()! : throw new MoveDataException($"{where}: every punch must be a string");
        var parts = text.Split(':');
        var punch = parts[0];
        if (Array.IndexOf(KnownPunches, punch) < 0 || parts.Length > 2)
        {
            throw new MoveDataException($"{where}: unknown punch '{text}'");
        }

        PunchTarget? target = null;
        if (parts.Length == 2)
        {
            target = parts[1] switch
            {
                "head" => PunchTarget.Head,
                "body" => PunchTarget.Body,
                _ => throw new MoveDataException($"{where}: unknown suffix in '{text}' (use :head or :body)"),
            };
        }

        // A punch the build has no state for yet (hooks and uppercuts) parses but never matches.
        FighterState? state = Enum.TryParse<FighterState>(punch, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : null;
        return new ComboStep(punch, state, target);
    }
}
