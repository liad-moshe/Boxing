using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Boxing.Core.Tests;

/// <summary>Shipped data files, copied next to the test assembly, plus helpers to damage a copy.</summary>
internal static class TestData
{
    public static string MovesText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "player-moves.json"));

    public static string FootworkText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "footwork.json"));

    public static FootworkTuning Footwork() => FootworkTuning.Parse(FootworkText());

    /// <summary>The shipped footwork text with one edit applied to the parsed tree.</summary>
    public static string FootworkEdited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(FootworkText())!;
        edit(root);
        return root.ToJsonString();
    }

    public static string CameraText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "camera.json"));

    public static CameraTuning Camera() => CameraTuning.Parse(CameraText());

    /// <summary>The shipped camera text with one edit applied to the parsed tree.</summary>
    public static string CameraEdited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(CameraText())!;
        edit(root);
        return root.ToJsonString();
    }

    public static string HitReactionText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "hit-reaction.json"));

    public static HitReactionTuning HitReaction() => HitReactionTuning.Parse(HitReactionText());

    /// <summary>The shipped hit-reaction text with one edit applied to the parsed tree.</summary>
    public static string HitReactionEdited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(HitReactionText())!;
        edit(root);
        return root.ToJsonString();
    }

    public static string AiText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "ai-opponent.json"));

    public static AiTuning Ai() => AiTuning.Parse(AiText(), Moves());

    /// <summary>The shipped tuning with the CPU's guard and slip chances at 0: a CPU that never defends, for the tests of steps 1a to 2 (the shipped data file is untouched).</summary>
    public static AiTuning AiNoDefence() => Ai() with { GuardChance = 0, SlipChance = 0 };

    /// <summary>The shipped ai-opponent text with one edit applied to the parsed tree.</summary>
    public static string AiEdited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(AiText())!;
        edit(root);
        return root.ToJsonString();
    }

    public static string FightFeelText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fight-feel.json"));

    /// <summary>The F3 blocks (rangeBands, reach) of the shipped fight-feel.json, parsed against the shipped moves and roster.</summary>
    public static RangeTuning Range() => RangeTuning.Parse(FightFeelText(), Moves(), Roster().StatMax);

    public static StaminaTuning Stamina() => StaminaTuning.Parse(FightFeelText(), Roster().StatMax);

    /// <summary>The F4 blocks (overcommit, counter) of the shipped fight-feel.json.</summary>
    public static OvercommitTuning Overcommit() => OvercommitTuning.Parse(FightFeelText());

    /// <summary>The shipped fight-feel text with one edit applied to its parsed tree (the edit gets the root; use <c>root["stamina"]</c>).</summary>
    public static string FightFeelEdited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(FightFeelText())!;
        edit(root);
        return root.ToJsonString();
    }

    /// <summary>The F2 blocks (health, scoring, boutEnd) of the shipped fight-feel.json, parsed against the shipped roster and tick rate.</summary>
    public static HealthRules Health() => HealthRules.Parse(FightFeelText(), Roster().StatMax, Moves().TickRate);

    public static FighterRoster Roster() => FighterRosterTests.Shipped();

    public static MoveSet Moves()
    {
        var roster = Roster();
        return MoveSet.Parse(MovesText(), roster.PlayerX, roster.OpponentX);
    }

    /// <summary>The shipped moves with <c>combos.list</c> replaced by exactly these entries (name, punches).</summary>
    public static MoveSet MovesWithCombos(params (string Name, string[] Punches)[] entries)
    {
        var text = Edited(r => r["combos"]!["list"] = new JsonArray(entries
            .Select(e => (JsonNode)new JsonObject { ["name"] = e.Name, ["punches"] = new JsonArray(e.Punches.Select(p => (JsonNode)JsonValue.Create(p)!).ToArray()) })
            .ToArray()));
        var roster = Roster();
        return MoveSet.Parse(text, roster.PlayerX, roster.OpponentX);
    }

    /// <summary>The shipped moves with one edit applied.</summary>
    public static MoveSet MovesEdited(Action<JsonNode> edit)
    {
        var roster = Roster();
        return MoveSet.Parse(Edited(edit), roster.PlayerX, roster.OpponentX);
    }

    /// <summary>The shipped moves text with one edit applied to the parsed tree (path of keys, new value or null to remove).</summary>
    public static string Edited(Action<JsonNode> edit)
    {
        var root = JsonNode.Parse(MovesText())!;
        edit(root);
        return root.ToJsonString();
    }
}
