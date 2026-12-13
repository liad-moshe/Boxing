namespace Boxing.Core;

/// <summary>The brain's own deterministic random numbers (SplitMix64, written out here on purpose: no System.Random, rule B5). Numbers are in [0, 1).</summary>
public sealed class AiRandom
{
    private ulong _state;

    public AiRandom(int seed)
    {
        _state = (ulong)(long)seed;
    }

    /// <summary>How many numbers have been drawn (tests count the brain's draws with it).</summary>
    public int Draws { get; private set; }

    public double Next()
    {
        Draws++;
        _state += 0x9E3779B97F4A7C15UL;
        var z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }
}
