namespace Boxing.Core;

/// <summary>Where the player aims a jab or a cross (issue #24): the opponent's head (the default) or its body.</summary>
public enum PunchTarget
{
    Head,
    Body,
}

public static class PunchTargets
{
    /// <summary>The part of the struck boxer a target means: Head gives the head, Body the torso (the neck is never aimed at).</summary>
    public static StruckPart Part(this PunchTarget target) => target == PunchTarget.Head ? StruckPart.Head : StruckPart.Torso;
}
