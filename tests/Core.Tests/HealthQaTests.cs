using Xunit;

namespace Boxing.Core.Tests;

/// <summary>QA acceptance test for AC-F2-4 (issue #51): with health disabled a seeded 3-minute bout under the real brain matches a bout built without any health setup, on every tick.</summary>
public class HealthQaTests
{
    [Fact]
    public void AC_F2_4_QA_HealthDisabledGivesTheSameFullTraceAsABoutWithNoHealthSetupOverThreeMinutes()
    {
        var moves = TestData.Moves();
        var roster = TestData.Roster();
        var stamina = TestData.Stamina();
        var rules = TestData.Health();
        var offRules = rules with { Health = rules.Health with { Enabled = false } };
        var ticks = rules.BoutEnd.RoundTicks(moves.TickRate);
        var plain = new Bout(moves, TestData.Ai(), roster.PlayerX, roster.OpponentX, null, new StaminaSetup(stamina, 5, 5));
        var off = new Bout(moves, TestData.Ai(), roster.PlayerX, roster.OpponentX, null, new StaminaSetup(stamina, 5, 5), new HealthSetup(offRules, 9, 3, 4, 8));
        for (var t = 0; t < ticks; t++)
        {
            var input = BoutTests.Script(t);
            plain.Tick(input);
            off.Tick(input);
            Assert.Equal(
                (plain.Player.State, plain.Player.Phase, plain.Player.PhaseFrame, plain.Player.X, plain.Cpu.State, plain.Cpu.Phase, plain.Cpu.PhaseFrame, plain.CpuX, plain.PlayerStrike, plain.CpuStrike, plain.Player.Stamina!.Current, plain.Cpu.Stamina!.Current, plain.Brain.Random.Draws),
                (off.Player.State, off.Player.Phase, off.Player.PhaseFrame, off.Player.X, off.Cpu.State, off.Cpu.Phase, off.Cpu.PhaseFrame, off.CpuX, off.PlayerStrike, off.CpuStrike, off.Player.Stamina!.Current, off.Cpu.Stamina!.Current, off.Brain.Random.Draws));
            Assert.Null(off.Result);
            Assert.Null(off.PlayerHealth);
        }
    }
}
