using System.Linq;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 1a, AC2.</summary>
public class AiRandomTests
{
    private const int Seed = 35017;

    private static double[] Draw(int seed, int count)
    {
        var random = new AiRandom(seed);
        return Enumerable.Range(0, count).Select(_ => random.Next()).ToArray();
    }

    [Fact]
    public void TheSameSeedGivesTheSameThousandNumbersAllInZeroToOne()
    {
        var a = Draw(Seed, 1000);
        Assert.Equal(a, Draw(Seed, 1000));
        Assert.All(a, n => Assert.InRange(n, 0.0, 1.0 - 1e-12));
        Assert.True(a.Distinct().Count() > 990);
    }

    [Fact]
    public void TheFirstFiveNumbersOfTheShippedSeedArePinned()
    {
        // Recorded once from this implementation (SplitMix64, seed 35017).
        var expected = new[] { 0.787836782383, 0.254128178034, 0.788460340828, 0.365500813425, 0.084404349805 };
        Assert.Equal(expected, Draw(Seed, 5).Select(n => System.Math.Round(n, 12)).ToArray());
    }

    [Fact]
    public void ADifferentSeedGivesADifferentFirstFive()
    {
        Assert.NotEqual(Draw(Seed, 5), Draw(Seed + 1, 5));
    }

    [Fact]
    public void TheGeneratorDoesNotUseSystemRandom()
    {
        var type = typeof(AiRandom);
        Assert.DoesNotContain(type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public), f => f.FieldType == typeof(System.Random));
    }
}
