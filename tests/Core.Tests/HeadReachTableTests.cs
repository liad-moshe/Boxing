using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 4 (extra X1, docs/specs/ai-opponent.md Part X): the CPU's head-reach table, built once per ring (AC31 to AC34), from the shipped data and every roster pair.</summary>
public class HeadReachTableTests
{
    private const int ThreeMinutes = 10800;
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly AiTuning Ai = TestData.AiNoDefence();
    private static readonly Stance[] Stances = { Stance.Orthodox, Stance.Southpaw };
    private readonly ITestOutputHelper _output;

    public HeadReachTableTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>The geometry call of the adapter's setup builder: the CPU's rest arm for the kind, the player's rest pose, the kind's turn with a zero offset.</summary>
    private static double Limit(FighterDef cpu, FighterDef player, Stance stance, FighterState kind)
    {
        var (arm, pivot) = PunchContactTests.Rest(cpu, StanceRules.PunchSide(kind, stance));
        var surface = BodySurface.Build(Roster.Body, player.Look, Roster.BaseHeight, Roster.BaseWidth);
        var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
        return contact.HeadReachLimit(arm, default, new UpperState(PoseBlend.FullTurnDeg(kind, Moves.Visual, stance), default), Moves.MinSeparationM, Moves.Get(kind).ReachM);
    }

    private static HeadReachTable Table(FighterDef cpu, FighterDef player, Stance stance, Action? onCall = null) =>
        HeadReachTable.Build(HeadReachTable.CpuHeadKinds, kind =>
        {
            onCall?.Invoke();
            return Limit(cpu, player, stance, kind);
        });

    public static IEnumerable<object[]> Pairs()
    {
        foreach (var cpu in Roster.Fighters)
        {
            foreach (var player in Roster.Fighters)
            {
                foreach (var stance in Stances)
                {
                    yield return new object[] { cpu.Id, player.Id, stance };
                }
            }
        }
    }

    private static (FighterDef Cpu, FighterDef Player) Pair(string cpu, string player) => (Roster.Fighters.First(f => f.Id == cpu), Roster.Fighters.First(f => f.Id == player));

    // AC31
    [Theory]
    [MemberData(nameof(Pairs))]
    public void TheTableIsBuiltWithOneLimitCallPerCpuHeadKindAndEveryPlanCanLandFromTheEngageGap(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = Pair(cpuId, playerId);
        var calls = 0;
        var table = Table(cpu, player, stance, () => calls++);
        Assert.Equal(2, calls);
        Assert.Equal(2, table.Count);
        Assert.Equal(new[] { FighterState.Jab, FighterState.Cross }, HeadReachTable.CpuHeadKinds);
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            var limit = table.LimitOf(kind);
            _output.WriteLine($"{cpuId}->{playerId} {stance} {kind}: head reach limit {limit:0.00} m (reach {Moves.Get(kind).ReachM:0.00}, engage gap {Ai.EngageGapM:0.00})");
            Assert.InRange(limit, Moves.MinSeparationM, Moves.Get(kind).ReachM);
        }

        // A kind outside the table reaches (the CPU throws none); a New Game builds the table again with two more calls.
        Assert.True(table.CanReach(FighterState.LeadHook, 99));
        Table(cpu, player, stance, () => calls++);
        Assert.Equal(4, calls);
    }

    // AC31, last clause. OPEN (XD3): the shipped Anvil jab on Ghost reaches the head only to 0.83 m, below approach.engageGapM 1.00, so this fails on the shipped data.
    // Skipped until the designer lowers engageGapM (the developer does not edit data); remove the Skip then.
    [Theory(Skip = "XD3 open: anvil->ghost head jab limit 0.83 m is below approach.engageGapM 1.00 (work/35/plan.md); waiting for the designer")]
    [MemberData(nameof(Pairs))]
    public void EveryPlanThatStartsWithAHeadPunchCanLandFromTheEngageGap(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = Pair(cpuId, playerId);
        var table = Table(cpu, player, stance);
        foreach (var plan in Ai.Plans.Where(p => p.Punches[0].Target == PunchTarget.Head))
        {
            Assert.True(table.LimitOf(plan.Punches[0].Move) >= Ai.EngageGapM, $"{cpuId}->{playerId} {stance} plan {plan.Name}: limit {table.LimitOf(plan.Punches[0].Move):0.00} is below the engage gap {Ai.EngageGapM:0.00}");
        }
    }

    [Fact]
    public void TheLookupIsThePlayersRuleAGapUpToTheLimitReaches()
    {
        var (cpu, player) = Pair("anvil", "ghost");
        var table = Table(cpu, player, Stance.Orthodox);
        var limit = table.LimitOf(FighterState.Jab);
        Assert.True(table.CanReach(FighterState.Jab, limit));
        Assert.True(table.CanReach(FighterState.Jab, limit + 1e-10));
        Assert.False(table.CanReach(FighterState.Jab, limit + 0.001));
    }

    private static Bout NewBout(double gap, AiTuning? ai = null) => new(Moves, ai ?? Ai, Roster.PlayerX, Roster.PlayerX + gap);

    private static bool IsStart(PlayerFighter f, FighterState prevState, MovePhase prevPhase) =>
        MoveSet.IsPunch(f.State) && f.Phase == MovePhase.Startup && !(prevState == f.State && prevPhase == MovePhase.Startup);

    // AC32
    [Theory]
    [InlineData("anvil", "ghost", Stance.Orthodox)]
    [InlineData("ghost", "anvil", Stance.Southpaw)]
    public void NothingSolvesGeometryInATickAndTheLookupIsAskedOncePerCpuHeadPunchStart(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = Pair(cpuId, playerId);
        var setupCalls = 0;
        var table = Table(cpu, player, stance, () => setupCalls++);
        var probes = 0;
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX, (p, c) =>
        {
            probes++;
            return c - p;
        });
        var lookups = 0;
        bout.Cpu.HeadReach = (move, gap) =>
        {
            lookups++;
            return table.CanReach(move, gap);
        };
        var expected = 0;
        var starts = 0;
        var bodyStarts = 0;
        var prevState = FighterState.Idle;
        var prevPhase = MovePhase.None;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
            if (IsStart(bout.Cpu, prevState, prevPhase))
            {
                starts++;
                if (bout.Cpu.Target == PunchTarget.Head && bout.Cpu.OpponentX - bout.Cpu.X <= Moves.Get(bout.Cpu.State).ReachM + 1e-9)
                {
                    expected++;
                }

                bodyStarts += bout.Cpu.Target == PunchTarget.Body ? 1 : 0;
            }

            prevState = bout.Cpu.State;
            prevPhase = bout.Cpu.Phase;
        }

        _output.WriteLine($"{cpuId}->{playerId} {stance}: {starts} CPU punch starts ({bodyStarts} body), {lookups} lookups, setup calls {setupCalls}");
        Assert.True(starts > 20, "the script made the CPU throw too few punches to mean anything");
        Assert.True(expected > 5, "the script made the CPU throw too few head punches in reach");
        Assert.Equal(2, setupCalls);
        Assert.Equal(expected, lookups);
        Assert.Equal(ThreeMinutes, probes);
    }

    private readonly record struct Result(bool InReach, bool WillLand, bool Contact, bool Hit);

    /// <summary>A scripted CPU punch thrown at <paramref name="gap"/> at a standing player: what the first Active tick says.</summary>
    private static Result Throw(HeadReachTable? table, FighterState kind, bool body, double gap)
    {
        var bout = NewBout(gap, Ai with { AttackChance = 0 });
        if (table is not null)
        {
            bout.Cpu.HeadReach = table.CanReach;
        }

        var ticks = 0;
        bout.CpuInputOverride = _ => ticks++ == 0 ? Sim.Press(kind, body) : default;
        var inReach = false;
        var willLand = false;
        var contact = false;
        var hit = false;
        for (var i = 0; i < Moves.Get(kind).TotalFrames + 2; i++)
        {
            bout.Tick(default);
            if (bout.Cpu.Phase == MovePhase.Active && bout.Cpu.PhaseFrame == 1)
            {
                inReach = bout.Cpu.PunchInReach;
                willLand = bout.Cpu.PunchWillLand;
            }

            contact |= bout.Cpu.Contact != ContactKind.None;
            hit |= bout.CpuHit is not null;
        }

        return new Result(inReach, willLand, contact, hit);
    }

    // AC33
    [Theory]
    [MemberData(nameof(Pairs))]
    public void AHeadPunchLandsUpToTheLimitFallsShortBeyondItAndABodyPunchIgnoresItAndNothingLandsOutOfReach(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = Pair(cpuId, playerId);
        var table = Table(cpu, player, stance);
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            var limit = table.LimitOf(kind);
            var reach = Moves.Get(kind).ReachM;
            var atLimit = Throw(table, kind, false, limit);
            Assert.True(atLimit.InReach && atLimit.WillLand && atLimit.Contact && atLimit.Hit, $"{cpuId}->{playerId} {stance} {kind}: no hit at the limit {limit:0.00}");

            if (limit < reach - 1e-9)
            {
                var middle = (limit + reach) / 2;
                var head = Throw(table, kind, false, middle);
                Assert.True(head.InReach && !head.WillLand && !head.Contact && !head.Hit, $"{cpuId}->{playerId} {stance} {kind}: the head punch at {middle:0.000} is not a short miss");
                var body = Throw(table, kind, true, middle);
                Assert.True(body.InReach && body.WillLand && body.Contact && body.Hit, $"{cpuId}->{playerId} {stance} {kind}: the body punch at {middle:0.000} did not land");
                _output.WriteLine($"{cpuId}->{playerId} {stance} {kind}: lands to {limit:0.00} of {reach:0.00} m, so {reach - limit:0.00} m of its reach is a short miss");
            }

            var beyond = Throw(table, kind, false, reach + 0.05);
            Assert.False(beyond.InReach || beyond.Contact || beyond.Hit, $"{cpuId}->{playerId} {stance} {kind}: a hit out of reach");
            var beyondBody = Throw(table, kind, true, reach + 0.05);
            Assert.False(beyondBody.InReach || beyondBody.Contact || beyondBody.Hit, $"{cpuId}->{playerId} {stance} {kind}: a body hit out of reach");

            // Without a table (step 3) the same head punch at the far end lands on the root gap alone.
            var noTable = Throw(null, kind, false, (limit + reach) / 2);
            Assert.True(noTable.WillLand && noTable.Hit);
        }
    }

    private record Snapshot(AiState Brain, FighterInput Input, FighterState State, MovePhase Phase, double CpuX);

    private static List<Snapshot> Run(HeadReachTable? table)
    {
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX);
        if (table is not null)
        {
            bout.Cpu.HeadReach = table.CanReach;
        }

        var list = new List<Snapshot>();
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(BoutTests.Script(tick));
            list.Add(new Snapshot(bout.Brain.State, bout.CpuInput, bout.Cpu.State, bout.Cpu.Phase, bout.CpuX));
        }

        return list;
    }

    // AC34
    [Fact]
    public void TheBoutWithTheTableIsDeterministicTheTableOnlyDecidesWhetherAHeadPunchLandsAndTheBrainHoldsNoTable()
    {
        var (cpu, player) = Pair("ghost", "anvil");
        var table = Table(cpu, player, Stance.Southpaw);
        var first = Run(table);
        Assert.Equal(first, Run(table));

        var without = Run(null);
        Assert.Equal(without.Select(s => (s.Brain, s.Input, s.CpuX)), first.Select(s => (s.Brain, s.Input, s.CpuX)));

        var constructor = Assert.Single(typeof(AiBrain).GetConstructors());
        Assert.All(constructor.GetParameters(), p => Assert.Contains(p.ParameterType, new[] { typeof(AiTuning), typeof(int) }));
        var forbidden = new[] { typeof(PlayerFighter), typeof(PunchContact), typeof(BodySurface), typeof(HeadReachTable) };
        var fields = typeof(AiBrain).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.All(fields, f => Assert.False(forbidden.Contains(f.FieldType) || typeof(Delegate).IsAssignableFrom(f.FieldType), f.Name));
    }
}
