using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 1b: the opponent attacks (docs/specs/ai-opponent.md AC13 to AC19). Every number comes from the shipped data files.</summary>
public class AiAttackTests
{
    private const int ThreeMinutes = 10800;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.AiNoDefence();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly double Step = Moves.WalkSpeedMps / Moves.TickRate;
    private readonly ITestOutputHelper _output;

    public AiAttackTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public static IEnumerable<object[]> PlanNames => TestData.Ai().Plans.Select(p => new object[] { p.Name });

    /// <summary>The shipped tuning where the CPU attacks on every think roll and may only choose the named plans.</summary>
    private static AiTuning Always(params string[] plans) =>
        Ai with { AttackChance = 1, Plans = plans.Select(n => Ai.Plans.First(p => p.Name == n)).ToList() };

    private static Bout NewBout(AiTuning ai) => new(Moves, ai, Roster.PlayerX, Roster.OpponentX);

    private static AiPlan Pick(IReadOnlyList<AiPlan> plans, double r)
    {
        var target = r * plans.Sum(p => p.Weight);
        var sum = 0.0;
        foreach (var plan in plans)
        {
            sum += plan.Weight;
            if (target < sum)
            {
                return plan;
            }
        }

        return plans[^1];
    }

    /// <summary>Drives a brain with hand-made views (numbers only), one tick per call.</summary>
    private sealed class Rig
    {
        public Rig(AiTuning ai)
        {
            Brain = new AiBrain(ai);
        }

        public AiBrain Brain { get; }

        public int Tick { get; private set; }

        public FighterInput Step(bool landed = false, double? gap = null, FighterState cpu = FighterState.Idle, MovePhase phase = MovePhase.None, int frame = 0, FighterState player = FighterState.Idle)
        {
            Tick++;
            return Brain.Decide(new AiView(gap ?? Ai.EngageGapM, cpu, phase, frame, player, MovePhase.None, 0, null, Tick, landed));
        }

        public void Until(AiState state, double? gap = null)
        {
            for (var guard = 0; Brain.State != state; guard++)
            {
                Assert.True(guard < 3000, $"never reached {state}");
                Step(gap: gap);
            }
        }
    }

    // ---------------------------------------------------------------- AC13

    [Fact]
    public void AC13_OneDrawOnEveryThinkTickCountedFromEnteringStalkAndTellOnTheNextTickWhenBelowTheChance()
    {
        var rig = new Rig(Ai);
        var shadow = new AiRandom(Ai.RandomSeed);
        rig.Until(AiState.Stalk);
        var entered = rig.Tick;
        var tellTick = -1;
        for (var t = entered + 1; t < entered + 1000; t++)
        {
            var before = rig.Brain.Random.Draws;
            rig.Step();
            var drew = rig.Brain.Random.Draws - before;
            if (t == tellTick)
            {
                Assert.Equal(AiState.Tell, rig.Brain.State);
                Assert.Equal(1, drew);
                shadow.Next();
                return;
            }

            Assert.Equal(AiState.Stalk, rig.Brain.State);
            var think = (t - entered) % Ai.ThinkIntervalFrames == 0;
            Assert.Equal(think ? 1 : 0, drew);
            if (think && shadow.Next() < Ai.AttackChance)
            {
                tellTick = t + 1;
            }
        }

        Assert.Fail("the CPU never started a tell");
    }

    [Fact]
    public void AC13_AChanceOfZeroNeverAttacksInThreeMinutesAndAChanceOfOneTellsOnTheFirstThinkTickAfterTheCooldown()
    {
        var never = NewBout(Ai with { AttackChance = 0 });
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            never.Tick(default);
            Assert.True(never.Brain.State is AiState.Wait or AiState.Approach or AiState.Stalk, $"tick {tick}: {never.Brain.State}");
            Assert.Equal(FighterState.Idle, never.Cpu.State);
        }

        // Chance 1: the first think tick starts a tell; after a landed player punch (Recover) no draw is made until the cooldown is over.
        var rig = new Rig(Ai with { AttackChance = 1 });
        rig.Until(AiState.Stalk);
        var stalk = rig.Tick;
        for (var t = 1; t <= Ai.ThinkIntervalFrames + 1; t++)
        {
            rig.Step();
        }

        Assert.Equal(AiState.Tell, rig.Brain.State);
        Assert.Equal(stalk + Ai.ThinkIntervalFrames + 1, rig.Tick);

        rig.Step(landed: true);
        var recover = rig.Tick;
        Assert.Equal(AiState.Recover, rig.Brain.State);
        var stalkAgain = recover + Ai.BackOffFrames;
        var tellTick = -1;
        for (var t = recover + 1; t < recover + 600; t++)
        {
            var before = rig.Brain.Random.Draws;
            rig.Step();
            if (t == tellTick)
            {
                Assert.Equal(AiState.Tell, rig.Brain.State);
                return;
            }

            var think = t > stalkAgain && (t - stalkAgain) % Ai.ThinkIntervalFrames == 0 && t - recover >= Ai.CooldownFrames;
            Assert.Equal(think ? 1 : 0, rig.Brain.Random.Draws - before);
            if (think)
            {
                tellTick = t + 1;
            }
        }

        Assert.Fail("no tell after the cooldown");
    }

    // ---------------------------------------------------------------- AC14

    [Fact]
    public void AC14_TheTellDrawsOnePlanByWeightHoldsStillForTellFramesAndThePlansFirstPunchComesOnTheNextTick()
    {
        var seen = new HashSet<string>();
        for (var seed = 0; seed < 150; seed++)
        {
            var ai = Ai with { AttackChance = 1, RandomSeed = seed };
            var shadow = new AiRandom(seed);
            shadow.Next();
            var expected = Pick(ai.Plans, shadow.Next());
            var rig = new Rig(ai);
            rig.Until(AiState.Tell);
            Assert.Equal(2, rig.Brain.Random.Draws);
            Assert.Equal(expected.Name, rig.Brain.Plan!.Name);
            seen.Add(expected.Name);

            // The tick the tell was entered is its first of tellFrames ticks.
            for (var i = 1; i < ai.TellFrames; i++)
            {
                var input = rig.Step();
                Assert.Equal(AiState.Tell, rig.Brain.State);
                Assert.Equal(default, input);
            }

            var press = rig.Step();
            var first = expected.Punches[0];
            Assert.Equal(AiState.Attack, rig.Brain.State);
            Assert.Equal(new FighterInput(JabPressed: first.Move == FighterState.Jab, CrossPressed: first.Move == FighterState.Cross, BodyHeld: first.Target == PunchTarget.Body), press);
            Assert.Equal(2, rig.Brain.Random.Draws);
        }

        Assert.Equal(Ai.Plans.Select(p => p.Name).Order(), seen.Order());
    }

    [Fact]
    public void AC14_TenThousandDrawsGiveEachPlanItsShareOfTheWeightWithinTwoPercent()
    {
        var random = new AiRandom(Ai.RandomSeed);
        var counts = Ai.Plans.ToDictionary(p => p.Name, _ => 0);
        for (var i = 0; i < 10000; i++)
        {
            counts[AiBrain.ChoosePlan(Ai.Plans, random.Next()).Name]++;
        }

        var total = Ai.Plans.Sum(p => p.Weight);
        foreach (var plan in Ai.Plans)
        {
            Assert.InRange(counts[plan.Name] / 10000.0, (plan.Weight / total) - 0.02, (plan.Weight / total) + 0.02);
        }
    }

    // ---------------------------------------------------------------- AC15

    /// <summary>Throws one plan from a standing start; returns what the CPU's fighter did, tick by tick, and checks it against a separate PlayerFighter.</summary>
    private static (int FirstRecovery, int SecondStart) Throw(AiTuning ai)
    {
        var bout = NewBout(ai);
        var reference = new PlayerFighter(Moves, -Roster.OpponentX, -Roster.PlayerX);
        var plan = ai.Plans[0];
        var first = plan.Punches[0].Move;
        var firstRecovery = -1;
        var secondStart = -1;
        var attacked = false;
        for (var tick = 1; tick < 600; tick++)
        {
            bout.Tick(default);
            reference.Tick(bout.CpuInput, -bout.Player.X);
            var cpu = bout.Cpu;
            Assert.Equal((reference.State, reference.Phase, reference.PhaseFrame, reference.Target, reference.ChainLength, reference.ComboName, reference.Contact), (cpu.State, cpu.Phase, cpu.PhaseFrame, cpu.Target, cpu.ChainLength, cpu.ComboName, cpu.Contact));
            attacked |= bout.Brain.State == AiState.Attack;
            if (firstRecovery < 0 && cpu.State == first && cpu.Phase == MovePhase.Active && cpu.PhaseFrame == 1)
            {
                firstRecovery = tick + Moves.Get(first).ActiveFrames;
            }

            if (plan.Punches.Count == 2 && secondStart < 0 && cpu.State == plan.Punches[1].Move)
            {
                secondStart = tick;
                Assert.Equal(1 + Moves.FlowSkipFrames, cpu.PhaseFrame);
                Assert.Equal(2, cpu.ChainLength);
            }

            if (plan.Punches.Count == 2 && cpu.State == plan.Punches[1].Move && cpu.Phase == MovePhase.Active && cpu.PhaseFrame == 1)
            {
                Assert.Equal(plan.Name, cpu.ComboName);
            }

            if (attacked && bout.Brain.State == AiState.Recover)
            {
                return (firstRecovery, secondStart);
            }
        }

        throw new Xunit.Sdk.XunitException("the plan never ended");
    }

    [Theory]
    [MemberData(nameof(PlanNames))]
    public void AC15_EveryShippedPlanIsThrownByTheSameRulesAsAPlayersAndTheSecondPunchIsANamedFollowUp(string name)
    {
        var (firstRecovery, secondStart) = Throw(Always(name));
        if (Ai.Plans.First(p => p.Name == name).Punches.Count == 2)
        {
            Assert.Equal(firstRecovery + Ai.FollowUpDelayFrames, secondStart);
        }
        else
        {
            Assert.Equal(-1, secondStart);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public void AC15_TheFollowUpDelayIsHonouredFromZeroToSix(int delay)
    {
        var (firstRecovery, secondStart) = Throw(Always("One-Two") with { FollowUpDelayFrames = delay });
        Assert.True(firstRecovery > 0);
        Assert.Equal(firstRecovery + delay, secondStart);
    }

    // ---------------------------------------------------------------- AC16

    [Fact]
    public void AC16_AJabInReachOnItsFirstActiveTickReportsContactAndAPlayerWhoWalkedBackIsMissed()
    {
        var jabReach = Moves.Get(FighterState.Jab).ReachM;
        var standing = NewBout(Always("Jab"));
        var contacts = 0;
        for (var tick = 0; tick < 400 && standing.Brain.State != AiState.Recover; tick++)
        {
            standing.Tick(default);
            if (standing.Cpu.Contact != ContactKind.None)
            {
                contacts++;
                Assert.Equal(ContactKind.Jab, standing.Cpu.Contact);
                Assert.Equal(new CpuHit(ContactKind.Jab, PunchTarget.Head), standing.CpuHit);
                Assert.Equal(MovePhase.Active, standing.Cpu.Phase);
                Assert.Equal(1, standing.Cpu.PhaseFrame);
                Assert.True(standing.Gap <= jabReach + 1e-9);
            }
            else
            {
                Assert.Null(standing.CpuHit);
            }
        }

        Assert.Equal(1, contacts);

        var walker = NewBout(Always("Jab"));
        var tellSeen = false;
        for (var tick = 0; tick < 400 && !(tellSeen && walker.Brain.State == AiState.Recover); tick++)
        {
            tellSeen |= walker.Brain.State == AiState.Tell;
            walker.Tick(new FighterInput(MoveAxis: tellSeen ? -1 : 0));
            Assert.Equal(ContactKind.None, walker.Cpu.Contact);
            Assert.Null(walker.CpuHit);
        }

        Assert.True(tellSeen);
    }

    // ---------------------------------------------------------------- AC17

    [Fact]
    public void AC17_AfterThePlanTheBrainRecoversBacksOffForBackOffFramesWaitsOutTheCooldownAndPlansAreSpaced()
    {
        var bout = NewBout(Always("Jab"));
        var tells = new List<int>();
        var recovers = new List<int>();
        var axes = new List<int>();
        var xs = new List<double>();
        var cpuStates = new List<FighterState>();
        var previous = AiState.Wait;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(default);
            tells.AddRange(previous != AiState.Tell && bout.Brain.State == AiState.Tell ? new[] { tick } : Array.Empty<int>());
            recovers.AddRange(previous != AiState.Recover && bout.Brain.State == AiState.Recover ? new[] { tick } : Array.Empty<int>());
            previous = bout.Brain.State;
            axes.Add(bout.CpuInput.MoveAxis);
            xs.Add(bout.CpuX);
            cpuStates.Add(bout.Cpu.State);
        }

        Assert.True(tells.Count > 20 && recovers.Count > 20);
        for (var n = 0; n < recovers.Count - 1; n++)
        {
            var r = recovers[n];
            Assert.Equal(FighterState.Idle, cpuStates[r - 1]);
            Assert.True(MoveSet.IsPunch(cpuStates[r - 2]), "Recover did not start on the first tick after the punch ended");
            for (var i = 0; i < Ai.BackOffFrames; i++)
            {
                Assert.Equal(-1, axes[r + i]);
                Assert.Equal(xs[r + i - 1] + Step, xs[r + i], 9);
            }

            var nextTell = tells.First(t => t > r);
            Assert.True(nextTell - r >= Ai.CooldownFrames + 1, $"a tell started {nextTell - r} ticks after Recover");
        }

        // The shipped chance: a player who stands in range sees a plan every few seconds, never closer than cooldown + tell.
        var shipped = NewBout(Ai);
        var starts = new List<int>();
        var was = AiState.Wait;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            shipped.Tick(default);
            if (was != AiState.Tell && shipped.Brain.State == AiState.Tell)
            {
                starts.Add(tick);
            }

            was = shipped.Brain.State;
        }

        var gaps = starts.Zip(starts.Skip(1), (a, b) => b - a).ToList();
        Assert.True(gaps.Min() >= Ai.CooldownFrames + Ai.TellFrames, $"two plans only {gaps.Min()} ticks apart");
        _output.WriteLine($"average plan start to start: {gaps.Average() / Moves.TickRate:0.00} s over {starts.Count} plans (min {gaps.Min()} ticks)");
    }

    [Fact]
    public void AC17_TheBackOffIsFrozenOnTicksOfAPlayerPunchStillCountsItsTicksAndStopsAtTheWall()
    {
        var rig = new Rig(Ai with { AttackChance = 1 });
        rig.Until(AiState.Tell);
        rig.Step(landed: true);
        var recover = rig.Tick;
        for (var i = 1; i < Ai.BackOffFrames + 2; i++)
        {
            var frozen = i % 2 == 1;
            var input = rig.Step(player: frozen ? FighterState.Jab : FighterState.Idle);
            if (i < Ai.BackOffFrames)
            {
                Assert.Equal(AiState.Recover, rig.Brain.State);
                Assert.Equal(frozen ? 0 : -1, input.MoveAxis);
            }
        }

        Assert.NotEqual(AiState.Recover, rig.Brain.State);
        Assert.Equal(recover + Ai.BackOffFrames + 1, rig.Tick);

        // At the wall the CPU's X stops at its bound while the brain still counts the back-off.
        var bout = new Bout(Moves, Always("Jab"), -Moves.MinX - 1.2, -Moves.MinX - 0.2);
        var farthest = double.MinValue;
        for (var tick = 0; tick < 900; tick++)
        {
            bout.Tick(default);
            Assert.True(bout.CpuX <= -Moves.MinX + 1e-9);
            farthest = Math.Max(farthest, bout.CpuX);
        }

        Assert.Equal(-Moves.MinX, farthest, 9);
    }

    // ---------------------------------------------------------------- AC18

    [Fact]
    public void AC18_ALandedPlayerPunchSendsApproachStalkAndTellToRecoverOnTheNextTickAndATellThrowsNothing()
    {
        var approach = new Rig(Ai);
        approach.Until(AiState.Approach, gap: 3.0);
        approach.Step(gap: 3.0);
        approach.Step(gap: 3.0, landed: true);
        Assert.Equal(AiState.Recover, approach.Brain.State);

        var stalk = new Rig(Ai);
        stalk.Until(AiState.Stalk);
        stalk.Step(landed: true);
        Assert.Equal(AiState.Recover, stalk.Brain.State);

        var tell = new Rig(Ai with { AttackChance = 1 });
        tell.Until(AiState.Tell);
        tell.Step();
        var landedTick = tell.Step(landed: true);
        Assert.Equal(AiState.Recover, tell.Brain.State);
        Assert.Equal(-1, landedTick.MoveAxis);
        for (var i = 0; i < Ai.BackOffFrames + 20; i++)
        {
            Assert.Equal(default, tell.Step() with { MoveAxis = 0 });
        }
    }

    [Fact]
    public void AC18_ALandedPlayerPunchChangesNothingInAttackOrRecover()
    {
        var attack = new Rig(Ai with { AttackChance = 1 });
        attack.Until(AiState.Attack);
        attack.Step(landed: true, cpu: FighterState.Jab, phase: MovePhase.Startup, frame: 1);
        Assert.Equal(AiState.Attack, attack.Brain.State);

        var recover = new Rig(Ai with { AttackChance = 1 });
        recover.Until(AiState.Tell);
        recover.Step(landed: true);
        var entered = recover.Tick;
        for (var i = 1; i < Ai.BackOffFrames; i++)
        {
            var input = recover.Step(landed: true);
            Assert.Equal(AiState.Recover, recover.Brain.State);
            Assert.Equal(-1, input.MoveAxis);
        }

        recover.Step();
        Assert.NotEqual(AiState.Recover, recover.Brain.State);
        Assert.Equal(entered + Ai.BackOffFrames, recover.Tick);
    }

    // ---------------------------------------------------------------- AC19 and AC3

    private static FighterInput PlayerScript(int tick)
    {
        var first = tick % 45 == 0;
        return (tick / 45 % 12) switch
        {
            0 or 8 => new FighterInput(MoveAxis: 1),
            1 => first ? Sim.Press(FighterState.Jab) : default,
            2 => first ? Sim.Press(FighterState.Cross) : default,
            3 or 10 => new FighterInput(MoveAxis: -1),
            4 => new FighterInput(GuardHeld: true),
            5 => first ? Sim.Press(FighterState.SlipLeft) : default,
            6 => first ? Sim.Press(FighterState.Jab, body: true) : default,
            7 => first ? Sim.Press(FighterState.SlipRight) : default,
            9 => first ? Sim.Press(FighterState.LeadHook) : default,
            _ => default,
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AC19_TheCpuNeverGuardsOrSlipsPressesOnlyDuringAnAttackAndNeverHoldsAKeyForTwoTicks(bool scripted)
    {
        var bout = NewBout(Ai);
        var previous = default(FighterInput);
        var previousState = FighterState.Idle;
        var presses = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(scripted ? PlayerScript(tick) : default);
            var input = bout.CpuInput;
            Assert.False(input.GuardHeld || input.SlipLeftPressed || input.SlipRightPressed);
            Assert.False(input.LeadHookPressed || input.RearHookPressed || input.LeadUppercutPressed || input.RearUppercutPressed);
            var pressed = input.JabPressed || input.CrossPressed;
            if (pressed)
            {
                presses++;
                Assert.Equal(AiState.Attack, bout.Brain.State);
                Assert.False(previous.JabPressed || previous.CrossPressed, "a press was held for two ticks");
                Assert.True(previousState == FighterState.Idle || (MoveSet.IsPunch(previousState) && bout.Cpu.State != previousState), $"pressed while {previousState}");
            }

            Assert.True(!input.BodyHeld || pressed);
            previous = input;
            previousState = bout.Cpu.State;
        }

        Assert.True(presses > 10, "the CPU never attacked");
    }

    [Fact]
    public void AC3_TwoRunsWithTheSameSeedGiveTheSamePlansInputsAndFightersTickForTick()
    {
        List<(string?, AiState, FighterInput, FighterState, MovePhase, double)> Run()
        {
            var bout = NewBout(Ai);
            var list = new List<(string?, AiState, FighterInput, FighterState, MovePhase, double)>();
            for (var tick = 0; tick < ThreeMinutes; tick++)
            {
                bout.Tick(PlayerScript(tick));
                list.Add((bout.Brain.Plan?.Name, bout.Brain.State, bout.CpuInput, bout.Cpu.State, bout.Cpu.Phase, bout.CpuX));
            }

            return list;
        }

        var a = Run();
        Assert.Equal(a, Run());
        Assert.True(a.Select(s => s.Item1).Distinct().Count() > 2, "too few plans chosen to prove anything");
    }
}
