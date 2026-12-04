using Xunit;

namespace Boxing.Core.Tests;

/// <summary>AC2 of docs/specs/punch-contact.md: PunchWillLand is read-only and agrees with the Contact rule at every gap.</summary>
public class PunchWillLandTests
{
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    public void Is_true_on_startup_tick_one_exactly_when_a_contact_is_later_reported(FighterState punch)
    {
        var landed = 0;
        for (var cm = (int)System.Math.Round(Moves.MinSeparationM * 100); cm <= 200; cm++)
        {
            var gap = cm / 100.0;
            var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
            Assert.False(f.PunchWillLand);
            var input = punch == FighterState.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true);
            f.Tick(input);
            Assert.Equal(punch, f.State);
            var first = f.PunchWillLand;
            var contacts = 0;
            var contactKind = ContactKind.None;
            var contactTickOk = true;
            for (var i = 0; i < Moves.Get(punch).TotalFrames + 2; i++)
            {
                if (f.State == punch)
                {
                    contactTickOk &= f.PunchWillLand == first;
                }
                else
                {
                    contactTickOk &= !f.PunchWillLand;
                }

                if (f.Contact != ContactKind.None)
                {
                    contacts++;
                    contactKind = f.Contact;
                    Assert.Equal(MovePhase.Active, f.Phase);
                    Assert.Equal(1, f.PhaseFrame);
                }

                f.Tick(default);
            }

            Assert.True(contactTickOk, $"gap {gap}: PunchWillLand changed during the punch");
            Assert.Equal(first ? 1 : 0, contacts);
            if (first)
            {
                landed++;
                Assert.Equal(punch == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, contactKind);
                Assert.True(gap <= Moves.Get(punch).ReachM + 1e-9);
            }
        }

        Assert.True(landed > 10);
    }

    [Fact]
    public void Is_false_outside_a_jab_or_cross()
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - Moves.MinSeparationM, Roster.OpponentX);
        Assert.False(f.PunchWillLand);
        f.Tick(new FighterInput(GuardHeld: true));
        Assert.False(f.PunchWillLand);
        f.Tick(default);
        f.Tick(new FighterInput(SlipLeftPressed: true));
        Assert.Equal(FighterState.SlipLeft, f.State);
        Assert.False(f.PunchWillLand);
    }
}
