using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #35 step 4 (extra X1, docs/specs/ai-opponent.md Part X, AC31 to AC34), written independently of the developer's HeadReachTableTests:
/// the limits are checked against the plan's own Capped flag (not against HeadReachLimit), the call counters span a whole bout, the seeds and the brain are varied,
/// and the brain is inspected by reflection over every member. Every number comes from the shipped data files.
/// </summary>
public class QaStep4AiAcceptanceTests
{
    private const int ThreeMinutes = 10800;
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly AiTuning Shipped = TestData.Ai();
    private static readonly Stance[] Stances = { Stance.Orthodox, Stance.Southpaw };
    private readonly ITestOutputHelper _output;

    public QaStep4AiAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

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

    private static FighterDef Def(string id) => Roster.Fighters.First(f => f.Id == id);

    private static PunchContact ContactOn(FighterDef player, double pivot) =>
        new(Tuning.Contact, Tuning.Aim, BodySurface.Build(Roster.Body, player.Look, Roster.BaseHeight, Roster.BaseWidth), 1, pivot);

    private static UpperState Upper(FighterState kind, Stance stance) => new(PoseBlend.FullTurnDeg(kind, Moves.Visual, stance), default);

    /// <summary>Builds the table as the adapter does (the CPU's rest arm for the kind's glove, the player's rest pose), counting every geometry scan in <paramref name="counter"/>.</summary>
    private static HeadReachTable Build(FighterDef cpu, FighterDef player, Stance stance, int[] counter) =>
        HeadReachTable.Build(HeadReachTable.CpuHeadKinds, kind =>
        {
            counter[0]++;
            var (arm, pivot) = PunchContactTests.Rest(cpu, StanceRules.PunchSide(kind, stance));
            return ContactOn(player, pivot).HeadReachLimit(arm, default, Upper(kind, stance), Moves.MinSeparationM, Moves.Get(kind).ReachM);
        });

    // ------------------------------------------------------------------ AC31

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Qa_AC31_TheLimitIsTheLastGapWhereTheHeadPlanStillTouchesAndTheEngageGapIsInsideEveryFirstHeadPunchLimit(string cpuId, string playerId, Stance stance)
    {
        var (cpu, player) = (Def(cpuId), Def(playerId));
        var counter = new[] { 0 };
        var table = Build(cpu, player, stance, counter);
        Assert.Equal(2, counter[0]);
        Assert.Equal(2, table.Count);
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            var limit = table.LimitOf(kind);
            var reach = Moves.Get(kind).ReachM;
            Assert.InRange(limit, Moves.MinSeparationM, reach);

            // Independent of HeadReachLimit: the plan at the limit touches, one centimetre further it is capped (unless the whole reach touches).
            var (arm, pivot) = PunchContactTests.Rest(cpu, StanceRules.PunchSide(kind, stance));
            var contact = ContactOn(player, pivot);
            Assert.False(contact.Plan(arm, limit, default, Upper(kind, stance), PunchTarget.Head).Capped, $"{kind} plan capped at its own limit {limit:0.000}");
            if (limit < reach - 1e-9)
            {
                Assert.True(contact.Plan(arm, Math.Round(limit + 0.01, 2), default, Upper(kind, stance), PunchTarget.Head).Capped, $"{kind} plan not capped one cm beyond the limit {limit:0.000}");
            }

            _output.WriteLine($"{cpuId}->{playerId} {stance} {kind}: limit {limit:0.00} m of reach {reach:0.00} m (engage gap {Shipped.EngageGapM:0.00})");
        }

        // Every plan that opens with a Head punch can land from the engage gap; a body opener is not table-checked.
        foreach (var plan in Shipped.Plans.Where(p => p.Punches[0].Target == PunchTarget.Head))
        {
            Assert.True(table.LimitOf(plan.Punches[0].Move) >= Shipped.EngageGapM, $"plan {plan.Name}: {cpuId}->{playerId} {stance}");
        }

        Assert.True(Shipped.EngageGapM > Moves.MinSeparationM);
    }

    [Fact]
    public void Qa_AC31_ATableHoldsPlainDataAndANewGameBuildsAgain()
    {
        var counter = new[] { 0 };
        var first = Build(Def("anvil"), Def("ghost"), Stance.Orthodox, counter);
        var second = Build(Def("anvil"), Def("ghost"), Stance.Orthodox, counter);
        Assert.Equal(4, counter[0]);
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            Assert.Equal(first.LimitOf(kind), second.LimitOf(kind));
        }

        // Querying never calls back: the table keeps numbers only (no delegate, fighter or surface).
        var fields = typeof(HeadReachTable).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.All(fields, f => Assert.False(typeof(Delegate).IsAssignableFrom(f.FieldType) || f.FieldType == typeof(PlayerFighter) || f.FieldType == typeof(PunchContact) || f.FieldType == typeof(BodySurface), f.Name));
        for (var i = 0; i < 10000; i++)
        {
            first.CanReach(FighterState.Jab, 0.5 + (i * 1e-4));
        }

        Assert.Equal(4, counter[0]);

        // Body and hook kinds are not in the table: they always reach, whatever the gap, and report NaN.
        foreach (var kind in new[] { FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut })
        {
            Assert.True(first.CanReach(kind, 50));
            Assert.True(double.IsNaN(first.LimitOf(kind)));
        }
    }

    // ------------------------------------------------------------------ AC32

    /// <summary>A scripted player who throws head and body jabs and crosses, hooks, guards, slips and walks both ways (different from the developer's script).</summary>
    private static FighterInput Script(int tick)
    {
        var first = tick % 30 == 0;
        return (tick / 30 % 16) switch
        {
            0 or 1 or 9 => new FighterInput(MoveAxis: 1),
            2 => first ? Sim.Press(FighterState.Jab) : default,
            3 => first ? Sim.Press(FighterState.Cross) : default,
            4 or 10 or 11 => new FighterInput(MoveAxis: -1),
            5 => new FighterInput(GuardHeld: true),
            6 => first ? Sim.Press(FighterState.Jab, body: true) : default,
            7 => first ? Sim.Press(FighterState.SlipLeft) : default,
            8 => first ? Sim.Press(FighterState.RearHook) : default,
            12 => first ? Sim.Press(FighterState.Cross, body: true) : default,
            13 => first ? Sim.Press(FighterState.SlipRight) : default,
            _ => default,
        };
    }

    private static bool IsStart(PlayerFighter f, FighterState prevState, MovePhase prevPhase) =>
        MoveSet.IsPunch(f.State) && f.Phase == MovePhase.Startup && !(prevState == f.State && prevPhase == MovePhase.Startup);

    [Theory]
    [InlineData("anvil", "ghost", Stance.Orthodox, 1)]
    [InlineData("ghost", "anvil", Stance.Southpaw, 4242)]
    [InlineData("anvil", "anvil", Stance.Southpaw, 99)]
    public void Qa_AC32_ThreeMinutesNeverScanGeometryAndAskTheTableOncePerInReachCpuHeadPunch(string cpuId, string playerId, Stance stance, int seed)
    {
        var setup = new[] { 0 };
        var table = Build(Def(cpuId), Def(playerId), stance, setup);
        Assert.Equal(2, setup[0]);
        var ai = Shipped with { RandomSeed = seed };
        var probes = 0;
        var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, (p, c) =>
        {
            probes++;
            return c - p;
        });
        var lookups = 0;
        var lookupsForBody = 0;
        bout.Cpu.HeadReach = (move, gap) =>
        {
            lookups++;
            lookupsForBody += bout.Cpu.Target == PunchTarget.Body ? 1 : 0;
            return table.CanReach(move, gap);
        };
        var (inReachHead, allHead, body, lookupExpectedAtStart) = (0, 0, 0, 0);
        var (prevState, prevPhase) = (FighterState.Idle, MovePhase.None);
        var lookupsBefore = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            lookupsBefore = lookups;
            bout.Tick(Script(tick));
            if (IsStart(bout.Cpu, prevState, prevPhase))
            {
                if (bout.Cpu.Target == PunchTarget.Head)
                {
                    allHead++;
                    var inReach = bout.Cpu.OpponentX - bout.Cpu.X <= Moves.Get(bout.Cpu.State).ReachM + 1e-9;
                    inReachHead += inReach ? 1 : 0;
                    lookupExpectedAtStart = inReach ? 1 : 0;
                    Assert.Equal(lookupExpectedAtStart, lookups - lookupsBefore);
                }
                else
                {
                    body++;
                    Assert.Equal(0, lookups - lookupsBefore);
                }
            }
            else
            {
                Assert.Equal(0, lookups - lookupsBefore);
            }

            (prevState, prevPhase) = (bout.Cpu.State, bout.Cpu.Phase);
        }

        _output.WriteLine($"{cpuId}->{playerId} {stance} seed {seed}: {allHead} head starts ({inReachHead} in reach), {body} body starts, {lookups} lookups, {probes} probes, setup scans {setup[0]}");
        Assert.True(allHead > 10, "too few CPU head punches to mean anything");
        Assert.Equal(inReachHead, lookups);
        Assert.Equal(0, lookupsForBody);
        Assert.Equal(2, setup[0]);
        Assert.Equal(ThreeMinutes, probes);
    }

    // ------------------------------------------------------------------ AC33

    private readonly record struct Outcome(bool InReach, bool WillLand, bool Contact, bool Hit, int Lookups);

    private static Outcome Throw(HeadReachTable? table, FighterState kind, bool body, double gap)
    {
        var bout = new Bout(Moves, Shipped with { AttackChance = 0 }, Roster.PlayerX, Roster.PlayerX + gap);
        var lookups = 0;
        if (table is not null)
        {
            bout.Cpu.HeadReach = (move, g) =>
            {
                lookups++;
                return table.CanReach(move, g);
            };
        }

        var ticks = 0;
        bout.CpuInputOverride = _ => ticks++ == 0 ? Sim.Press(kind, body) : default;
        bool inReach = false, willLand = false, contact = false, hit = false;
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

        return new Outcome(inReach, willLand, contact, hit, lookups);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Qa_AC33_TheFarEndOfReachIsAShortMissForHeadPunchesOnly(string cpuId, string playerId, Stance stance)
    {
        var table = Build(Def(cpuId), Def(playerId), stance, new[] { 0 });
        foreach (var kind in HeadReachTable.CpuHeadKinds)
        {
            var limit = table.LimitOf(kind);
            var reach = Moves.Get(kind).ReachM;

            // g1: exactly the limit lands, and the lookup was asked once.
            var g1 = Throw(table, kind, false, limit);
            Assert.True(g1.InReach && g1.WillLand && g1.Contact && g1.Hit, $"{kind} at limit {limit:0.000}");
            Assert.Equal(1, g1.Lookups);

            if (limit >= reach - 1e-9)
            {
                continue;
            }

            // Just beyond the limit (one cm: where the plan is capped) and the very edge of reach: in reach, short miss, nothing hits.
            foreach (var gap in new[] { Math.Round(limit + 0.01, 2), (limit + reach) / 2, reach })
            {
                var head = Throw(table, kind, false, gap);
                Assert.True(head.InReach && !head.WillLand && !head.Contact && !head.Hit, $"{cpuId}->{playerId} {stance} {kind} head at {gap:0.000}: expected a short miss");
                Assert.Equal(1, head.Lookups);
                var bodyPunch = Throw(table, kind, true, gap);
                Assert.True(bodyPunch.InReach && bodyPunch.WillLand && bodyPunch.Contact && bodyPunch.Hit, $"{kind} body at {gap:0.000}: expected a hit");
                Assert.Equal(0, bodyPunch.Lookups);
            }

            // Past the reach nothing is in reach, and nothing is asked.
            var out1 = Throw(table, kind, false, reach + 0.02);
            Assert.False(out1.InReach || out1.Contact || out1.Hit);
            Assert.Equal(0, out1.Lookups);

            // Without a table (steps 1b to 3, or AI-off bouts built with no table) the far end lands on the root gap alone.
            var none = Throw(null, kind, false, reach);
            Assert.True(none.WillLand && none.Hit);
        }
    }

    // ------------------------------------------------------------------ AC34

    private readonly record struct Frame(AiState Brain, FighterInput Input, FighterState State, MovePhase Phase, int PhaseFrame, double CpuX, double Gap, bool InReach, bool WillLand, ContactKind Contact, CpuHit? Hit, Strike? Strike);

    private static List<Frame> Run(int seed, HeadReachTable? table)
    {
        var bout = new Bout(Moves, Shipped with { RandomSeed = seed }, Roster.PlayerX, Roster.OpponentX);
        if (table is not null)
        {
            bout.Cpu.HeadReach = table.CanReach;
        }

        var frames = new List<Frame>(ThreeMinutes);
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(Script(tick));
            frames.Add(new Frame(bout.Brain.State, bout.CpuInput, bout.Cpu.State, bout.Cpu.Phase, bout.Cpu.PhaseFrame, bout.CpuX, bout.Gap, bout.Cpu.PunchInReach, bout.Cpu.PunchWillLand, bout.Cpu.Contact, bout.CpuHit, bout.CpuStrike));
        }

        return frames;
    }

    [Fact]
    public void Qa_AC34_TheBoutWithTheTableIsDeterministicForEverySeedAndOnlyTheTableDecidesWhetherAHeadPunchLands()
    {
        var table = Build(Def("ghost"), Def("anvil"), Stance.Southpaw, new[] { 0 });
        var anyDifference = false;
        foreach (var seed in new[] { 1, 17, 2026 })
        {
            var a = Run(seed, table);
            var b = Run(seed, table);
            Assert.Equal(a, b);
            var without = Run(seed, null);

            // The brain, the inputs and the CPU's world position never depend on the table.
            Assert.Equal(without.Select(f => (f.Brain, f.Input, f.CpuX, f.Gap)), a.Select(f => (f.Brain, f.Input, f.CpuX, f.Gap)));
            anyDifference |= !without.SequenceEqual(a);

            // A table can only take a hit away, never add one.
            for (var i = 0; i < a.Count; i++)
            {
                Assert.True(!a[i].WillLand || without[i].WillLand, $"tick {i}: the table made a punch land");
            }
        }

        _output.WriteLine($"the table changed an outcome somewhere in the script: {anyDifference} (the decision itself is tested in Qa_AC33)");

        // Different seeds really are different bouts.
        Assert.NotEqual(Run(1, table).Select(f => f.Brain), Run(17, table).Select(f => f.Brain));
    }

    [Fact]
    public void Qa_AC34_TheBrainHoldsNoGeometryNoTableAndNoDelegate()
    {
        var forbidden = new[] { typeof(PlayerFighter), typeof(PunchContact), typeof(BodySurface), typeof(HeadReachTable), typeof(StruckPose), typeof(ArmRest) };
        bool Bad(Type t) => forbidden.Contains(t) || typeof(Delegate).IsAssignableFrom(t);
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        foreach (var type in new[] { typeof(AiBrain), typeof(AiView), typeof(AiTuning) })
        {
            Assert.All(type.GetFields(All), f => Assert.False(Bad(f.FieldType), $"{type.Name}.{f.Name}"));
            Assert.All(type.GetProperties(All), p => Assert.False(Bad(p.PropertyType), $"{type.Name}.{p.Name}"));
            Assert.All(type.GetConstructors(All), c => Assert.All(c.GetParameters(), p => Assert.False(Bad(p.ParameterType), $"{type.Name} ctor {p.Name}")));
            Assert.All(type.GetMethods(All), m =>
            {
                Assert.False(Bad(m.ReturnType), $"{type.Name}.{m.Name} returns a forbidden type");
                Assert.All(m.GetParameters(), p => Assert.False(Bad(p.ParameterType), $"{type.Name}.{m.Name}({p.Name})"));
            });
        }

        // The brain is built from tuning only and decides from a view of plain numbers and enums.
        Assert.All(Assert.Single(typeof(AiBrain).GetConstructors()).GetParameters(), p => Assert.Equal(typeof(AiTuning), p.ParameterType));
        Assert.All(typeof(AiView).GetProperties(), p => Assert.True(p.PropertyType.IsPrimitive || p.PropertyType.IsEnum || Nullable.GetUnderlyingType(p.PropertyType) is { IsEnum: true }, $"AiView.{p.Name} is {p.PropertyType}"));
    }

    [Fact]
    public void Qa_AC34_AiOffNeverBuildsATableSoTheCpuLandsOnTheRootGapAlone()
    {
        // The adapter builds the table only with the AI on; a bout without one (HeadReach null) must behave as in step 3: no lookups possible.
        var bout = new Bout(Moves, Shipped, Roster.PlayerX, Roster.OpponentX);
        Assert.Null(bout.Cpu.HeadReach);
        for (var tick = 0; tick < 2000; tick++)
        {
            bout.Tick(Script(tick));
        }

        Assert.Null(bout.Cpu.HeadReach);
    }
}
