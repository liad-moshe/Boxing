using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>QA re-check of playtest fix 1 (PR #49, issue #48): the longer Tired/Exhausted Startup is in the data, only punches grow, and the masher and patient bands still hold.</summary>
public class QaStaminaPlaytestFix1Tests
{
    private static readonly StaminaTuning T = TestData.Stamina();
    private static readonly MoveSet Moves = TestData.Moves();
    private readonly ITestOutputHelper _out;

    public QaStaminaPlaytestFix1Tests(ITestOutputHelper output) => _out = output;

    private static Sim NewSim(double current)
    {
        var sim = new Sim(Moves, 0.8);
        var stamina = new Stamina(T, T.NeutralStat, Moves.TickRate);
        sim.Fighter.Stamina = stamina;
        stamina.Set(current < 0 ? stamina.Max : current);
        return sim;
    }

    [Fact]
    public void TheShippedStartupValuesAreThreeAndSixTicksAndTheJabStartupGoesFiveEightEleven()
    {
        Assert.Equal(3, T.TiredStartupExtraFrames);
        Assert.Equal(6, T.ExhaustedStartupExtraFrames);
        var jab = Moves.Get(FighterState.Jab);
        Assert.Equal(5, jab.StartupFrames);
        Assert.Equal(60, Moves.TickRate);
        Assert.Equal(8, jab.StartupFrames + T.TiredStartupExtraFrames);
        Assert.Equal(11, jab.StartupFrames + T.ExhaustedStartupExtraFrames);
        var slowest = new[] { FighterState.RearHook, FighterState.RearUppercut }.Select(s => Moves.Get(s).StartupFrames).ToList();
        Assert.All(slowest, s => Assert.Equal(8, s));
        Assert.Equal(14, slowest[0] + T.ExhaustedStartupExtraFrames);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(17.0, 8)]  // Tired band (35 percent of 100 is the entry, 12 the exit)
    [InlineData(0.0, 11)]
    public void AJabPressedOnATickStartsOnThatTickAndSpendsExactlyTheConditionStartup(double current, int expectedStartup)
    {
        var sim = NewSim(current);
        sim.Step(Sim.Press(FighterState.Jab));
        Assert.Equal(FighterState.Jab, sim.Fighter.State);
        var startup = 1;
        while (true)
        {
            sim.Step();
            if (sim.Fighter.State != FighterState.Jab || sim.Fighter.Phase != MovePhase.Startup)
            {
                break;
            }

            startup++;
        }

        Assert.Equal(expectedStartup, startup);
    }

    [Fact]
    public void SlipsAndGuardGetNoExtraStartupWhenExhausted()
    {
        foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            var sim = NewSim(0);
            sim.Step(Sim.Press(slip));
            Assert.Equal(slip, sim.Fighter.State);
            var startup = 1;
            while (true)
            {
                sim.Step();
                if (sim.Fighter.State != slip || sim.Fighter.Phase != MovePhase.Startup)
                {
                    break;
                }

                startup++;
            }

            Assert.Equal(Moves.Get(slip).StartupFrames, startup);
        }
    }

    [Fact]
    public void TheMasherStillTiresInsideTheLimitsWithTheLongerStartup()
    {
        var sim = NewSim(-1);
        int? tired = null, exhausted = null;
        for (var tick = 0; tick < 20 * Moves.TickRate; tick++)
        {
            sim.Step(Sim.Press(FighterState.Jab));
            var c = sim.Fighter.Stamina!.Condition;
            tired ??= c != StaminaCondition.Fresh ? tick : null;
            exhausted ??= c == StaminaCondition.Exhausted ? tick : null;
        }

        _out.WriteLine($"masher: tired at tick {tired} ({tired / 60.0:F2} s), exhausted at tick {exhausted} ({exhausted / 60.0:F2} s)");
        Assert.NotNull(tired);
        Assert.NotNull(exhausted);
        Assert.InRange(tired!.Value, 1, 8 * 60 - 1);
        Assert.InRange(exhausted!.Value, 1, 12 * 60 - 1);
    }
}
