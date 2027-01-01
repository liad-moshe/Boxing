using Boxing.Core;
using Godot;

namespace Boxing.Game;

/// <summary>Static hand-off of the select screen's choices to the ring, plus the loaded roster.</summary>
public static class GameSession
{
    public const string RosterPath = "res://data/balance/fighters.json";

    public const string MovesPath = "res://data/balance/player-moves.json";

    public const string FootworkPath = "res://data/balance/footwork.json";

    public const string CameraPath = "res://data/balance/camera.json";

    public const string HitReactionPath = "res://data/balance/hit-reaction.json";

    public const string AiPath = "res://data/balance/ai-opponent.json";

    public const string FightFeelPath = "res://data/balance/fight-feel.json";

    private static FighterRoster? _roster;
    private static MoveSet? _moves;
    private static FootworkTuning? _footwork;
    private static CameraTuning? _camera;
    private static HitReactionTuning? _hitReaction;
    private static AiTuning? _ai;
    private static StaminaTuning? _stamina;
    private static HealthRules? _rules;
    private static RangeTuning? _range;
    private static OvercommitTuning? _overcommit;

    public static string? PlayerId { get; set; }

    public static string? OpponentId { get; set; }

    /// <summary>Stance picked in Character Select; null on a direct launch (the ring falls back to stance.default).</summary>
    public static Stance? PlayerStance { get; set; }

    public static Stance? OpponentStance { get; set; }

    /// <summary>The item the next main menu starts on (set when leaving Licenses). Not a pick, so <c>Clear</c> leaves it.</summary>
    public static MenuStart MenuStart { get; } = new();

    /// <summary>The roster, loaded once from the data file (works in the editor and in exports).</summary>
    public static FighterRoster Roster => _roster ??= FighterRoster.Parse(FileAccess.GetFileAsString(RosterPath));

    /// <summary>The player's move data, loaded once; validated against the ring positions of the roster.</summary>
    public static MoveSet Moves => _moves ??= MoveSet.Parse(FileAccess.GetFileAsString(MovesPath), Roster.PlayerX, Roster.OpponentX);

    /// <summary>The footwork animation tuning, loaded once (animation only; changes no rule).</summary>
    public static FootworkTuning Footwork => _footwork ??= FootworkTuning.Parse(FileAccess.GetFileAsString(FootworkPath));

    /// <summary>The dynamic fight camera tuning and ring size, loaded once (presentation only; changes no rule).</summary>
    public static CameraTuning Camera => _camera ??= CameraTuning.Parse(FileAccess.GetFileAsString(CameraPath));

    /// <summary>The landed-punch contact and hit-reaction tuning, loaded once (animation only; changes no rule).</summary>
    public static HitReactionTuning HitReaction => _hitReaction ??= HitReactionTuning.Parse(FileAccess.GetFileAsString(HitReactionPath));

    /// <summary>The AI opponent tuning, loaded once and validated against the move data (issue #35). The smoke can replace it for the rings it builds next (<see cref="AiOverride"/>).</summary>
    public static AiTuning Ai => AiOverride ?? (_ai ??= AiTuning.Parse(FileAccess.GetFileAsString(AiPath), Moves));

    /// <summary>Smoke hook only: a tuning used instead of the shipped file until set back to null.</summary>
    public static AiTuning? AiOverride { get; set; }

    /// <summary>The stamina tuning (slice F1, the stamina block of fight-feel.json), loaded once and validated against the roster's stat ceiling. The smoke can replace it for the rings it builds next (<see cref="StaminaOverride"/>).</summary>
    public static StaminaTuning Stamina => StaminaOverride ?? (_stamina ??= StaminaTuning.Parse(FileAccess.GetFileAsString(FightFeelPath), Roster.StatMax));

    /// <summary>Smoke hook only: a tuning used instead of the shipped file until set back to null.</summary>
    public static StaminaTuning? StaminaOverride { get; set; }

    /// <summary>The health, scoring and round-length blocks (slice F2, fight-feel.json), loaded once and validated against the roster's stat ceiling and the tick rate. The smoke can replace them for the rings it builds next (<see cref="RulesOverride"/>).</summary>
    public static HealthRules Rules => RulesOverride ?? (_rules ??= HealthRules.Parse(FileAccess.GetFileAsString(FightFeelPath), Roster.StatMax, Moves.TickRate));

    /// <summary>Smoke hook only: rules used instead of the shipped file until set back to null.</summary>
    public static HealthRules? RulesOverride { get; set; }

    /// <summary>The range bands and live reach blocks (slice F3, fight-feel.json), loaded once and validated against the move data and the roster's stat ceiling. The smoke can replace it for the rings it builds next (<see cref="RangeOverride"/>).</summary>
    public static RangeTuning Range => RangeOverride ?? (_range ??= RangeTuning.Parse(FileAccess.GetFileAsString(FightFeelPath), Moves, Roster.StatMax));

    /// <summary>Smoke hook only: a tuning used instead of the shipped file until set back to null.</summary>
    public static RangeTuning? RangeOverride { get; set; }

    /// <summary>The overcommit and counter blocks (slice F4, fight-feel.json), loaded once. The game always uses them; see <see cref="OvercommitEnabled"/>.</summary>
    public static OvercommitTuning Overcommit => _overcommit ??= OvercommitTuning.Parse(FileAccess.GetFileAsString(FightFeelPath));

    /// <summary>Smoke hook only: false builds the next rings without overcommit (exactly as before F4), for the older checks.</summary>
    public static bool OvercommitEnabled { get; set; } = true;

    public static void Clear()
    {
        PlayerId = null;
        OpponentId = null;
        PlayerStance = null;
        OpponentStance = null;
    }
}
