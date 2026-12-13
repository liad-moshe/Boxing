using System;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 1a, AC4: the opponent position may change every tick (rule B1).</summary>
public class MovingOpponentTests
{
    private static readonly MoveSet Moves = TestData.Moves();

    [Fact]
    public void WalkBoundAndReachFollowTheOpponentOfEachTick()
    {
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        var start = TestData.Roster().PlayerX;
        var fixedFighter = new PlayerFighter(Moves, start, start + jabReach + 0.4);
        var moving = new PlayerFighter(Moves, start, start + jabReach + 0.4);
        var opponent = start + jabReach + 0.4;
        var contactTick = 0;
        for (var tick = 1; tick <= 30; tick++)
        {
            var input = tick == 1 ? Sim.Press(FighterState.Jab) : default;
            opponent = tick <= 6 ? opponent - 0.4 / 6 : opponent;
            fixedFighter.Tick(input);
            moving.Tick(input, opponent);
            Assert.Equal(opponent, moving.OpponentX);
            Assert.InRange(moving.X, Moves.MinX, opponent - Moves.MinSeparationM);
            Assert.Equal(moving.PunchInReach, opponent - moving.X <= jabReach + 1e-9 && MoveSet.IsPunch(moving.State));
            if (moving.Contact != ContactKind.None)
            {
                contactTick = tick;
            }
        }

        Assert.Equal(1 + Moves.Get(FighterState.Jab).StartupFrames, contactTick);
        Assert.Equal(ContactKind.None, fixedFighter.Contact);
    }

    [Fact]
    public void AnOpponentWalkingInPushesTheBoundBackSoTheFighterNeverStaysTooClose()
    {
        var f = new PlayerFighter(Moves, TestData.Roster().PlayerX, TestData.Roster().OpponentX);
        for (var tick = 0; tick < 200; tick++)
        {
            var opponent = Math.Max(f.X + 0.2, f.OpponentX - 0.05);
            f.Tick(new FighterInput(MoveAxis: 1), opponent);
            Assert.True(opponent - f.X >= Moves.MinSeparationM - 1e-9);
        }
    }
}
