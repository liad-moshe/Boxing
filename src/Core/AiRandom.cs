namespace Boxing.Core;

/// <summary>The AI's only source of chance: one number in [0, 1) per call. An interface so tests can script every roll.</summary>
public interface IRandomSource
{
    double Next();
}

/// <summary>A small deterministic generator (splitmix64): the same seed always gives the same sequence on every platform.</summary>
public sealed class SeededRandom : IRandomSource
{
    private ulong _state;

    public SeededRandom(int seed)
    {
        _state = (ulong)(uint)seed;
    }

    public double Next()
    {
        _state += 0x9E3779B97F4A7C15UL;
        var z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }
}
