namespace Boxing.Game;

/// <summary>
/// Global switch for the AI opponent (issue #35). Off builds the bout without a brain: the opponent stands and bounces exactly as before the feature (every
/// older smoke check runs that way). <see cref="Seed"/> fixes the AI's random source (smoke and tests); null picks a new seed per fight.
/// </summary>
public static class AiSwitch
{
    public static bool Enabled { get; set; } = true;

    public static int? Seed { get; set; }
}
