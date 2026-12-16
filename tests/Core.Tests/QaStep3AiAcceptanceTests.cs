using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #35 step 3 (docs/specs/ai-opponent.md Part D, AC26 to AC29, with AC3, AC18, AC25 and rule P1 where they meet step 3),
/// written independently of the developer's AiDefenceTests. The expected numbers come from a twin <see cref="AiRandom"/> with the seed (the brain's draw order is
/// r, then the side, then the counter number), the timings from the shipped move data, and the whole of D1 to D3 is also checked by a reference model that
/// replays a 3-minute random player script tick by tick against the real brain inside the real <see cref="Bout"/>.
/// </summary>
public class QaStep3AiAcceptanceTests
{
    private const int ThreeMinutes = 10800;

    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly AiTuning Shipped = TestData.Ai();

    private readonly ITestOutputHelper _output;

    public QaStep3AiAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private enum Choice
    {
        None,
        Guard,
        Slip,
    }

    private readonly record struct Step(FighterInput Input, int Draws, AiState State);

    // ---------------------------------------------------------------- the spec's D1, written once more, independently

    private static double[] Numbers(int seed, int count)
    {
        var g = new AiRandom(seed);
        var a = new double[count];
        for (var i = 0; i < count; i++)
        {
            a[i] = g.Next();
        }

        return a;
    }

    /// <summary>D1: guard if r below guardChance and the target is Head; else slip if r below guardChance + slipChance and the punch is a jab or cross to the Head; else nothing.</summary>
    private static Choice Choose(double r, FighterState kind, PunchTarget target, AiTuning ai)
    {
        var head = target == PunchTarget.Head;
        if (head && r < ai.GuardChance)
        {
            return Choice.Guard;
        }

        if (head && (kind == FighterState.Jab || kind == FighterState.Cross) && r < ai.GuardChance + ai.SlipChance)
        {
            return Choice.Slip;
        }

        return Choice.None;
    }

    private static double ReachOf(FighterState kind) => Moves.Get(kind).ReachM;

    private static bool IsFree(FighterState cpu) => cpu is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding;

    /// <summary>The shipped tuning for a test seed: no attack rolls, think rolls too far apart to fall inside a test, the brain leaves Wait at once.</summary>
    private static AiTuning Quiet(int seed, int delay = -1) => Shipped with
    {
        RandomSeed = seed,
        AttackChance = 0,
        ThinkIntervalFrames = 120,
        StartDelayFrames = 0,
        ReactDelayFrames = delay < 0 ? Shipped.ReactDelayFrames : delay,
    };

    public static IEnumerable<object[]> AllPunches()
    {
        foreach (var kind in new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut })
        {
            foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
            {
                yield return new object[] { kind, target };
            }
        }
    }

    // ---------------------------------------------------------------- brain driven with hand-made views (numbers only)

    private static (FighterState State, MovePhase Phase, int Frame) PlayerAt(FighterState kind, int k)
    {
        var m = Moves.Get(kind);
        if (k < m.StartupFrames)
        {
            return (kind, MovePhase.Startup, k + 1);
        }

        k -= m.StartupFrames;
        if (k < m.ActiveFrames)
        {
            return (kind, MovePhase.Active, k + 1);
        }

        k -= m.ActiveFrames;
        return k < m.RecoveryFrames ? (kind, MovePhase.Recovery, k + 1) : (FighterState.Idle, MovePhase.None, 0);
    }

    private sealed class Rig
    {
        public Rig(AiTuning ai)
        {
            Brain = new AiBrain(ai);
        }

        public AiBrain Brain { get; }

        public int Tick { get; private set; }

        public Step Tick1(
            FighterState player = FighterState.Idle,
            MovePhase phase = MovePhase.None,
            int frame = 0,
            PunchTarget? target = null,
            double? gap = null,
            FighterState cpu = FighterState.Idle,
            bool landed = false)
        {
            Tick++;
            var before = Brain.Random.Draws;
            var cpuPhase = IsFree(cpu) ? MovePhase.None : MovePhase.Active;
            var input = Brain.Decide(new AiView(gap ?? Shipped.EngageGapM, cpu, cpuPhase, cpuPhase == MovePhase.None ? 0 : 1, player, phase, frame, target, Tick, landed));
            return new Step(input, Brain.Random.Draws - before, Brain.State);
        }

        public void Until(AiState state, FighterState cpu = FighterState.Idle)
        {
            for (var guard = 0; Brain.State != state; guard++)
            {
                Assert.True(guard < 3000, $"never reached {state}");
                Tick1(cpu: cpu);
            }
        }

        /// <summary>A player punch of <paramref name="kind"/> that starts on the next tick; one step per tick for <paramref name="ticks"/> ticks (the player is Idle after the punch).</summary>
        public List<Step> Punch(FighterState kind, PunchTarget target, double gap, int ticks, Func<int, FighterState>? cpuAt = null)
        {
            var list = new List<Step>();
            for (var k = 0; k < ticks; k++)
            {
                var (state, phase, frame) = PlayerAt(kind, k);
                list.Add(Tick1(state, phase, frame, state == FighterState.Idle ? null : target, gap, cpuAt?.Invoke(k) ?? FighterState.Idle));
            }

            return list;
        }

        public void Idle(int ticks, double? gap = null, Func<int, FighterState>? cpuAt = null)
        {
            for (var k = 0; k < ticks; k++)
            {
                Tick1(gap: gap, cpu: cpuAt?.Invoke(k) ?? FighterState.Idle);
            }
        }
    }

    private static Rig Stalking(AiTuning ai)
    {
        var rig = new Rig(ai);
        rig.Until(AiState.Stalk);
        Assert.Equal(0, rig.Brain.Random.Draws);
        return rig;
    }

    private static int SeedWhere(Func<double, bool> pick) => Enumerable.Range(0, 5000).First(s => pick(new AiRandom(s).Next()));

    // ---------------------------------------------------------------- AC26: one draw, on tick S + reactDelayFrames, with D1's choice

    [Theory]
    [MemberData(nameof(AllPunches))]
    public void AC26_ExactlyOneDrawOnTickSPlusDelayAndNoneOnAnyOtherTickAndTheChoiceFollowsD1(FighterState kind, PunchTarget target)
    {
        var gap = ReachOf(kind) - 0.005;
        var seen = new Dictionary<Choice, int>();
        foreach (var delay in new[] { 0, 1, 2, 4, 7 })
        {
            for (var seed = 0; seed < 70; seed++)
            {
                var ai = Quiet(seed, delay);
                var nums = Numbers(seed, 3);
                var choice = Choose(nums[0], kind, target, ai);
                seen[choice] = seen.GetValueOrDefault(choice) + 1;
                var rig = Stalking(ai);
                var steps = rig.Punch(kind, target, gap, delay + 16);
                for (var k = 0; k < steps.Count; k++)
                {
                    var s = steps[k];
                    var where = $"{kind} {target} delay {delay} seed {seed} tick {k}";
                    if (k == delay)
                    {
                        Assert.True(s.Draws == (choice == Choice.Slip ? 3 : 1), $"{where}: {s.Draws} draws for {choice}");
                        var expected = choice switch
                        {
                            Choice.Guard => new FighterInput(GuardHeld: true),
                            Choice.Slip => new FighterInput(SlipLeftPressed: nums[1] < 0.5, SlipRightPressed: nums[1] >= 0.5),
                            _ => default,
                        };
                        Assert.True(s.Input with { MoveAxis = 0 } == expected, $"{where}: input {s.Input} but {expected} for {choice}");
                        Assert.True((s.State == AiState.Defend) == (choice != Choice.None), $"{where}: state {s.State} for {choice}");
                    }
                    else
                    {
                        Assert.True(s.Draws == 0, $"{where}: {s.Draws} draws");
                        var held = choice == Choice.Guard && k > delay;
                        Assert.True(s.Input with { MoveAxis = 0 } == (held ? new FighterInput(GuardHeld: true) : default), $"{where}: input {s.Input}");
                    }
                }
            }
        }

        // The kind and the target decide what is possible at all (D1).
        var straight = kind is FighterState.Jab or FighterState.Cross;
        var head = target == PunchTarget.Head;
        Assert.True(seen.GetValueOrDefault(Choice.None) > 0);
        Assert.True(head ? seen.GetValueOrDefault(Choice.Guard) > 0 : seen.GetValueOrDefault(Choice.Guard) == 0, $"{kind} {target} guards: {seen.GetValueOrDefault(Choice.Guard)}");
        Assert.True(head && straight ? seen.GetValueOrDefault(Choice.Slip) > 0 : seen.GetValueOrDefault(Choice.Slip) == 0, $"{kind} {target} slips: {seen.GetValueOrDefault(Choice.Slip)}");
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearHook)]
    [InlineData(FighterState.LeadUppercut)]
    [InlineData(FighterState.RearUppercut)]
    public void AC26_ThePunchsOwnReachDecidesTheGapIsInReachExactlyAtReachAndOutAboveIt(FighterState kind)
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var ai = Quiet(seed);
        var inside = Stalking(ai).Punch(kind, PunchTarget.Head, ReachOf(kind), 12);
        Assert.Equal(1, inside.Sum(s => s.Draws));
        Assert.True(inside[ai.ReactDelayFrames].Input.GuardHeld);

        var outside = Stalking(ai).Punch(kind, PunchTarget.Head, ReachOf(kind) + 0.001, 12);
        Assert.All(outside, s => Assert.Equal(0, s.Draws));
        Assert.All(outside, s => Assert.False(s.Input.GuardHeld || s.Input.SlipLeftPressed || s.Input.SlipRightPressed));
    }

    [Theory]
    [InlineData("wait")]
    [InlineData("tell")]
    [InlineData("attack")]
    [InlineData("defend-guard")]
    public void AC26_NoDrawAndNoDefenceWhileTheBrainItselfIsNotInApproachStalkOrRecover(string brainState)
    {
        var control = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            // The control run (same seed, brain in Stalk) must defend for some seeds, so "no defence" below cannot be luck.
            control += Stalking(Quiet(seed)).Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 8).Count(s => s.State == AiState.Defend) > 0 ? 1 : 0;

            Rig rig;
            FighterState cpu = FighterState.Idle;
            var ai = Quiet(seed);
            switch (brainState)
            {
                case "wait":
                    rig = new Rig(ai with { StartDelayFrames = 60 });
                    break;
                case "tell":
                    rig = new Rig(ai with { AttackChance = 1, ThinkIntervalFrames = 5 });
                    rig.Until(AiState.Tell);
                    break;
                case "attack":
                    // The CPU's fighter is Guarding (free by D1), so only the brain's own state can forbid the read.
                    rig = new Rig(ai with { AttackChance = 1, ThinkIntervalFrames = 5 });
                    rig.Until(AiState.Attack);
                    cpu = FighterState.Guarding;
                    break;
                default:
                    rig = Stalking(ai with { GuardChance = 1, SlipChance = 0 });
                    rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, ai.ReactDelayFrames + 1);
                    Assert.Equal(AiState.Defend, rig.Brain.State);
                    cpu = FighterState.Guarding;
                    break;
            }

            var before = rig.Brain.Random.Draws;
            var steps = rig.Punch(FighterState.Cross, PunchTarget.Head, ReachOf(FighterState.Cross) - 0.3, 8, _ => cpu);
            Assert.Equal(before, rig.Brain.Random.Draws);
            Assert.DoesNotContain(steps, s => s.Input.SlipLeftPressed || s.Input.SlipRightPressed);
            if (brainState != "defend-guard")
            {
                Assert.DoesNotContain(steps, s => s.Input.GuardHeld);
            }
        }

        Assert.True(control >= 5, $"control: {control}");
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    [InlineData(FighterState.SlipLeft)]
    [InlineData(FighterState.SlipRight)]
    [InlineData(FighterState.LeadHook)]
    [InlineData(FighterState.RearHook)]
    [InlineData(FighterState.LeadUppercut)]
    [InlineData(FighterState.RearUppercut)]
    public void AC26_NoDrawWhenTheCpusFighterIsInAMoveAndADrawWhenItIsIdleGuardRaisingOrGuarding(FighterState cpuState)
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var steps = Stalking(Quiet(seed)).Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 12, _ => cpuState);
        Assert.All(steps, s => Assert.Equal(0, s.Draws));
        Assert.All(steps, s => Assert.Equal(default, s.Input));
        foreach (var free in new[] { FighterState.Idle, FighterState.GuardRaising, FighterState.Guarding })
        {
            var drawn = Stalking(Quiet(seed)).Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 12, _ => free);
            Assert.Equal(1, drawn.Sum(s => s.Draws));
        }
    }

    [Fact]
    public void AC26_ARecoveringBrainDefendsToo()
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var rig = Stalking(Quiet(seed));
        rig.Tick1(landed: true);
        Assert.Equal(AiState.Recover, rig.Brain.State);
        var steps = rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 6);
        Assert.Equal(1, steps.Sum(s => s.Draws));
        Assert.True(steps[Shipped.ReactDelayFrames].Input.GuardHeld);
    }

    [Fact]
    public void AC26_ABrainWithBothChancesZeroDrawsNothingForAPlayersPunch()
    {
        var steps = Stalking(Quiet(3) with { GuardChance = 0, SlipChance = 0 }).Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 12);
        Assert.All(steps, s => Assert.Equal(0, s.Draws));
        Assert.All(steps, s => Assert.Equal(default, s.Input));
    }

    [Fact]
    public void AC26_AReadDueWhileTheBrainDefendsIsDroppedWithNoDrawAndIsNotRetriedLater()
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var ai = Quiet(seed);
        var rig = Stalking(ai);
        rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, ai.ReactDelayFrames + 1);
        Assert.Equal(1, rig.Brain.Random.Draws);
        rig.Idle(3, cpuAt: _ => FighterState.Guarding);

        // A second punch, started 4 ticks after the first read, is read while the guard is still held.
        var second = rig.Punch(FighterState.Cross, PunchTarget.Head, Shipped.EngageGapM, ai.ReactDelayFrames + 1, _ => FighterState.Guarding);
        Assert.Equal(AiState.Defend, second[^1].State);
        Assert.Equal(1, rig.Brain.Random.Draws);
        rig.Idle(ai.GuardHoldFrames + ai.DefenceCooldownFrames + 20);
        Assert.Equal(1, rig.Brain.Random.Draws);
    }

    [Fact]
    public void AC26_APunchThatStartsWhileTheBrainIsInTellIsNotReadLaterEither()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var rig = new Rig(Quiet(seed) with { AttackChance = 1, ThinkIntervalFrames = 5 });
            rig.Until(AiState.Tell);
            var before = rig.Brain.Random.Draws;
            rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 4);
            for (var i = 0; i < 60; i++)
            {
                rig.Tick1(cpu: FighterState.Guarding);
            }

            // The fighter is now free: the brain leaves Attack, backs off in Recover, approaches. A catch-up read would draw in Recover or Approach (the brain only rolls in Stalk).
            for (var i = 0; i < 200 && rig.Brain.State != AiState.Stalk; i++)
            {
                rig.Tick1();
            }

            Assert.Equal(AiState.Stalk, rig.Brain.State);
            Assert.Equal(before, rig.Brain.Random.Draws);
        }
    }

    // ---------------------------------------------------------------- AC28: guard hold, slip, counter, cooldown (hand views)

    [Theory]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(90)]
    public void AC28_GuardHeldIsTrueForExactlyGuardHoldFramesTicksFromTheReadTickThenTheBrainIsBackInStalk(int hold)
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var ai = Quiet(seed) with { GuardHoldFrames = hold };
        var delay = ai.ReactDelayFrames;
        var rig = Stalking(ai);
        var steps = rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, delay + hold + 30, _ => FighterState.Guarding);
        Assert.False(steps[delay - 1].Input.GuardHeld);
        for (var k = delay; k < delay + hold; k++)
        {
            Assert.True(steps[k].Input.GuardHeld, $"hold tick {k - delay + 1} of {hold}");
            Assert.Equal(AiState.Defend, steps[k].State);
        }

        Assert.All(steps.Skip(delay + hold), s => Assert.False(s.Input.GuardHeld));
        Assert.Equal(AiState.Stalk, steps[delay + hold].State);
        Assert.Equal(1, steps.Sum(s => s.Draws));
    }

    [Fact]
    public void AC28_ADefenceReturnsToApproachByTheGapRuleWhenTheGapIsAboveEngagePlusMargin()
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        var ai = Quiet(seed);
        var gap = Shipped.EngageGapM + Shipped.ReengageMarginM + 0.05;
        Assert.True(gap < ReachOf(FighterState.Cross));
        var rig = Stalking(ai);
        var steps = rig.Punch(FighterState.Cross, PunchTarget.Head, gap, ai.ReactDelayFrames + ai.GuardHoldFrames + 5, _ => FighterState.Guarding);
        var end = ai.ReactDelayFrames + ai.GuardHoldFrames;
        Assert.True(steps[end - 1].Input.GuardHeld);
        Assert.Equal(AiState.Defend, steps[end - 1].State);
        Assert.Equal(AiState.Approach, steps[end].State);
        Assert.Equal(1, steps[end].Input.MoveAxis);
    }

    [Theory]
    [InlineData(FighterState.Cross, 1.0)]
    [InlineData(FighterState.Cross, 0.0)]
    [InlineData(FighterState.Jab, 1.0)]
    public void AC28_ASlipIsOneFreshPressOnTheReadTickWithTheSideFromTheSecondDrawAndTheCounterIsPressedOnTheFirstCounterTickAsAnotherNumberFromTheThirdDraw(FighterState counterPunch, double counterChance)
    {
        var sides = new HashSet<FighterState>();
        for (var seed = 0; seed < 40; seed++)
        {
            var ai = Quiet(seed) with { GuardChance = 0, SlipChance = 1, CounterChance = counterChance, CounterPunch = counterPunch };
            var delay = ai.ReactDelayFrames;
            var nums = Numbers(seed, 3);
            var left = nums[1] < 0.5;
            var slip = left ? FighterState.SlipLeft : FighterState.SlipRight;
            sides.Add(slip);
            var counterAt = delay + Moves.Get(slip).StartupFrames + Moves.Get(slip).PunchCancelFromActiveFrame - 1;
            Assert.Equal(delay + 9, counterAt);
            var rig = Stalking(ai);
            var steps = rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 60, k => k > delay && k <= delay + 24 ? slip : FighterState.Idle);

            Assert.Equal(new FighterInput(SlipLeftPressed: left, SlipRightPressed: !left), steps[delay].Input);
            Assert.Equal(3, steps[delay].Draws);
            Assert.Equal(3, steps.Sum(s => s.Draws));
            Assert.Equal(1, steps.Count(s => s.Input.SlipLeftPressed || s.Input.SlipRightPressed));

            var presses = steps.Select((s, k) => (s, k)).Where(x => x.s.Input.JabPressed || x.s.Input.CrossPressed).ToList();
            if (counterChance >= 1)
            {
                var press = Assert.Single(presses);
                Assert.Equal(counterAt, press.k);
                Assert.Equal(new FighterInput(JabPressed: counterPunch == FighterState.Jab, CrossPressed: counterPunch == FighterState.Cross), press.s.Input);
                Assert.Equal(AiState.Recover, press.s.State);
                Assert.Equal(AiState.Defend, steps[counterAt - 1].State);
                Assert.All(steps.Skip(counterAt + 1), s => Assert.NotEqual(AiState.Defend, s.State));
            }
            else
            {
                Assert.Empty(presses);
                Assert.Equal(AiState.Stalk, steps[^1].State);
                Assert.Equal(AiState.Defend, steps[delay + 20].State);
            }
        }

        Assert.Equal(2, sides.Count);
    }

    [Fact]
    public void AC28_AGuardNeverCountersEvenWithCounterChanceOne()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var ai = Quiet(seed) with { GuardChance = 1, SlipChance = 0, CounterChance = 1 };
            var steps = Stalking(ai).Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, 60, _ => FighterState.Guarding);
            Assert.Equal(1, steps.Sum(s => s.Draws));
            Assert.DoesNotContain(steps, s => s.Input.JabPressed || s.Input.CrossPressed);
        }
    }

    [Theory]
    [InlineData(33)]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(100)]
    public void AC28_NoNewReadForDefenceCooldownFramesAfterADefenceStartsReadsBlockedJustBeforeAllowedOnTheTick(int cooldown)
    {
        var seed = SeedWhere(r => r < Shipped.GuardChance);
        foreach (var offset in new[] { -1, 0 })
        {
            var ai = Quiet(seed) with { DefenceCooldownFrames = cooldown };
            var delay = ai.ReactDelayFrames;
            var rig = Stalking(ai);
            rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, delay + 1);
            var readTick = rig.Tick;
            Assert.Equal(AiState.Defend, rig.Brain.State);

            // The second punch starts so that its read lands on readTick + cooldown + offset.
            var secondStart = readTick + cooldown + offset - delay;
            rig.Idle(secondStart - 1 - rig.Tick, cpuAt: k => k < ai.GuardHoldFrames ? FighterState.Guarding : FighterState.Idle);
            var draws = rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, delay + 1).Sum(s => s.Draws);
            Assert.Equal(readTick + cooldown + offset, rig.Tick);
            Assert.True(draws == (offset == 0 ? 1 : 0), $"cooldown {cooldown}, read on readTick + {cooldown + offset}: {draws} draws");
        }
    }

    [Fact]
    public void AC28_ANothingRollStartsNoCooldownAndABrainThatNeverDefendedIsNotBlockedAtTheStartOfTheFight()
    {
        // First read: nothing (r at or above guardChance + slipChance). Second read 3 ticks later draws again with the next number.
        var seed = SeedWhere(r => r >= Shipped.GuardChance + Shipped.SlipChance);
        var ai = Quiet(seed);
        var nums = Numbers(seed, 2);
        var rig = Stalking(ai);
        Assert.Equal(1, rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, ai.ReactDelayFrames + 1).Sum(s => s.Draws));
        Assert.Equal(AiState.Stalk, rig.Brain.State);
        rig.Idle(1);
        var second = rig.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, ai.ReactDelayFrames + 1);
        Assert.Equal(1, second.Sum(s => s.Draws));
        Assert.Equal(Choose(nums[1], FighterState.Jab, PunchTarget.Head, ai) != Choice.None, second[^1].State == AiState.Defend);
        Assert.True(rig.Tick < ai.DefenceCooldownFrames, "the whole test must lie inside the cooldown window of a defence that never happened");
    }

    // ---------------------------------------------------------------- AC27, AC28 with the real bout (CPU fighter, outcomes)

    private readonly record struct Rec(
        int Tick,
        AiState Brain,
        FighterInput CpuInput,
        FighterState CpuState,
        MovePhase CpuPhase,
        int CpuFrame,
        int CpuChain,
        string? CpuCombo,
        PunchTarget? CpuTarget,
        bool CpuBlocking,
        bool CpuEvading,
        double Gap,
        double CpuX,
        FighterState PlayerState,
        MovePhase PlayerPhase,
        int PlayerFrame,
        PunchTarget? PlayerTarget,
        HitOutcome? PlayerOutcome,
        HitOutcome? CpuOutcome,
        int Draws,
        string? Plan);

    private static Rec Snap(Bout b, int tick) => new(
        tick,
        b.Brain.State,
        b.CpuInput,
        b.Cpu.State,
        b.Cpu.Phase,
        b.Cpu.PhaseFrame,
        b.Cpu.ChainLength,
        b.Cpu.ComboName,
        b.Cpu.Target,
        b.Cpu.IsBlocking,
        b.Cpu.IsEvading,
        b.Gap,
        b.CpuX,
        b.Player.State,
        b.Player.Phase,
        b.Player.PhaseFrame,
        b.Player.Target,
        b.PlayerStrike?.Outcome,
        b.CpuStrike?.Outcome,
        b.Brain.Random.Draws,
        b.Brain.Plan?.Name);

    /// <summary>A standing CPU in Stalk at its engage gap; the player throws one punch on record 0 and the bout is recorded for <paramref name="ticks"/> ticks.</summary>
    private static List<Rec> LonePunch(AiTuning ai, FighterState kind, bool body, int ticks)
    {
        var g = ai.EngageGapM;
        var bout = new Bout(Moves, ai, -g / 2, g / 2);
        for (var i = 0; i < 12; i++)
        {
            bout.Tick(default);
        }

        Assert.Equal(AiState.Stalk, bout.Brain.State);
        Assert.Equal(0, bout.Brain.Random.Draws);
        var recs = new List<Rec>();
        for (var k = 0; k < ticks; k++)
        {
            bout.Tick(k == 0 ? Sim.Press(kind, body) : default);
            recs.Add(Snap(bout, k));
        }

        return recs;
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    public void AC27_ThePunchIsBlockedWhenTheCpuGuardsSlippedWhenItSlipsAndLandsWhenItDoesNothingAndTheDefenceIsAlreadyUpOnTheContactTick(FighterState kind)
    {
        var counts = new Dictionary<string, int>();
        var margins = new Dictionary<string, int>();
        var startup = Moves.Get(kind).StartupFrames;
        for (var seed = 0; seed < 250; seed++)
        {
            var ai = Quiet(seed);
            var delay = ai.ReactDelayFrames;
            var nums = Numbers(seed, 3);
            var choice = Choose(nums[0], kind, PunchTarget.Head, ai);
            var recs = LonePunch(ai, kind, false, 70);
            var where = $"{kind} seed {seed}";

            var contacts = recs.Where(r => r.PlayerOutcome is not null).ToList();
            var contact = Assert.Single(contacts);
            Assert.True(contact.Tick == startup, $"{where}: contact on tick {contact.Tick}");

            switch (choice)
            {
                case Choice.Guard:
                    Assert.Equal(new FighterInput(GuardHeld: true), recs[delay].CpuInput);
                    Assert.True(contact.CpuBlocking && contact.PlayerOutcome == HitOutcome.Blocked, $"{where}: guard gave {contact.PlayerOutcome}");
                    margins["guard"] = startup - recs.First(r => r.CpuBlocking).Tick;
                    Assert.Equal(Shipped.GuardHoldFrames, recs.Count(r => r.CpuInput.GuardHeld));
                    Assert.Equal(AiState.Defend, recs[delay + Shipped.GuardHoldFrames - 1].Brain);
                    Assert.Equal(AiState.Stalk, recs[delay + Shipped.GuardHoldFrames].Brain);
                    Assert.DoesNotContain(recs, r => r.CpuInput.JabPressed || r.CpuInput.CrossPressed);
                    break;
                case Choice.Slip:
                    var left = nums[1] < 0.5;
                    Assert.Equal(new FighterInput(SlipLeftPressed: left, SlipRightPressed: !left), recs[delay].CpuInput);
                    Assert.Equal(left ? FighterState.SlipLeft : FighterState.SlipRight, recs[delay + 1].CpuState);
                    Assert.True(contact.CpuEvading && contact.PlayerOutcome == HitOutcome.Slipped, $"{where}: slip gave {contact.PlayerOutcome}");
                    margins[left ? "slipLeft" : "slipRight"] = startup - recs.First(r => r.CpuEvading).Tick;
                    break;
                default:
                    Assert.Equal(HitOutcome.Landed, contact.PlayerOutcome);
                    Assert.DoesNotContain(recs, r => r.CpuInput.GuardHeld || r.CpuInput.SlipLeftPressed || r.CpuInput.SlipRightPressed);
                    break;
            }

            var key = choice == Choice.Slip ? (nums[1] < 0.5 ? "slipLeft" : "slipRight") : choice.ToString();
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        foreach (var key in new[] { "Guard", "slipLeft", "slipRight", "None" })
        {
            Assert.True(counts.GetValueOrDefault(key) > 0, $"never saw {key}: {string.Join(", ", counts)}");
        }

        Assert.All(margins.Values, m => Assert.True(m >= 0, "a defence was not up on the contact tick"));
        _output.WriteLine($"{kind}: contact on tick {startup} of the punch; ticks the defence was already up when the punch reached: {string.Join(", ", margins.OrderBy(m => m.Key).Select(m => $"{m.Key} {m.Value}"))}; outcomes over 250 seeds: {string.Join(", ", counts.OrderBy(c => c.Key))}");
    }

    [Theory]
    [InlineData(FighterState.Cross, 1.0)]
    [InlineData(FighterState.Jab, 1.0)]
    [InlineData(FighterState.Cross, 0.0)]
    public void AC28_TheCounterStartsOnTheSlipsFirstCounterTickAsAChainOfOneThroughTheRealFighterAndTheBrainEntersRecover(FighterState counterPunch, double counterChance)
    {
        for (var seed = 0; seed < 25; seed++)
        {
            var ai = Quiet(seed) with { GuardChance = 0, SlipChance = 1, CounterChance = counterChance, CounterPunch = counterPunch };
            var delay = ai.ReactDelayFrames;
            var left = Numbers(seed, 3)[1] < 0.5;
            var slip = left ? FighterState.SlipLeft : FighterState.SlipRight;
            var press = delay + Moves.Get(slip).StartupFrames + Moves.Get(slip).PunchCancelFromActiveFrame - 1;
            var recs = LonePunch(ai, FighterState.Jab, false, 90);
            Assert.Equal(HitOutcome.Slipped, recs.Single(r => r.PlayerOutcome is not null).PlayerOutcome);

            var punches = recs.Where(r => r.CpuInput.JabPressed || r.CpuInput.CrossPressed).ToList();
            if (counterChance == 0)
            {
                Assert.Empty(punches);
                Assert.Equal(AiState.Stalk, recs[^1].Brain);
                Assert.DoesNotContain(recs, r => MoveSet.IsPunch(r.CpuState));
                continue;
            }

            var counter = Assert.Single(punches);
            Assert.Equal(press, counter.Tick);
            Assert.Equal(counterPunch, counter.CpuState);
            Assert.Equal(MovePhase.Startup, counter.CpuPhase);
            Assert.Equal(1, counter.CpuFrame);
            Assert.Equal(1, counter.CpuChain);
            Assert.Null(counter.CpuCombo);
            Assert.Equal(PunchTarget.Head, counter.CpuTarget);
            Assert.Equal(AiState.Recover, counter.Brain);
            Assert.Equal(AiState.Defend, recs[press - 1].Brain);
            Assert.Equal(slip, recs[press - 1].CpuState);
            Assert.Equal(MovePhase.Active, recs[press - 1].CpuPhase);
            Assert.Equal(Moves.Get(slip).PunchCancelFromActiveFrame - 1, recs[press - 1].CpuFrame);
        }
    }

    [Fact]
    public void AC28_TheCpuNeverCountersWithoutASlipThroughTheRealBout()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var recs = LonePunch(Quiet(seed) with { GuardChance = 1, SlipChance = 0, CounterChance = 1 }, FighterState.Jab, false, 80);
            Assert.DoesNotContain(recs, r => MoveSet.IsPunch(r.CpuState));
        }
    }

    // ---------------------------------------------------------------- AC3, AC25, P1, speed, with a random player

    /// <summary>A deterministic random player: walks, punches (head and body, hooks and uppercuts too), guards and slips; one instance per run.</summary>
    private sealed class RandomPlayer
    {
        private ulong _s;
        private int _hold;
        private FighterInput _held;

        public RandomPlayer(ulong seed)
        {
            _s = (seed * 6364136223846793005UL) + 1442695040888963407UL;
        }

        private int Pick(int n)
        {
            _s = (_s * 6364136223846793005UL) + 1442695040888963407UL;
            return (int)((_s >> 33) % (ulong)n);
        }

        public FighterInput Next()
        {
            if (_hold > 0)
            {
                _hold--;
                return _held;
            }

            _hold = 3 + Pick(24);
            var body = Pick(3) == 0;
            _held = default;
            switch (Pick(18))
            {
                case 0:
                case 1:
                    _held = new FighterInput(MoveAxis: 1);
                    return _held;
                case 2:
                case 3:
                    _held = new FighterInput(MoveAxis: -1);
                    return _held;
                case 4:
                    _held = new FighterInput(GuardHeld: true);
                    return _held;
                case 5:
                case 6:
                case 7:
                    return Sim.Press(FighterState.Jab, body);
                case 8:
                case 9:
                    return Sim.Press(FighterState.Cross, body);
                case 10:
                    return Sim.Press(FighterState.SlipLeft);
                case 11:
                    return Sim.Press(FighterState.SlipRight);
                case 12:
                    return Sim.Press(FighterState.LeadHook, body);
                case 13:
                    return Sim.Press(FighterState.RearHook, body);
                case 14:
                    return Sim.Press(FighterState.LeadUppercut, body);
                case 15:
                    return Sim.Press(FighterState.RearUppercut, body);
                default:
                    _hold = 0;
                    return default;
            }
        }
    }

    private static List<Rec> RunRandom(AiTuning ai, int ticks, ulong playerSeed, Func<double, double, double>? probe = null)
    {
        var bout = new Bout(Moves, ai, Roster.PlayerX, Roster.OpponentX, probe);
        var player = new RandomPlayer(playerSeed);
        var recs = new List<Rec>(ticks);
        for (var t = 0; t < ticks; t++)
        {
            bout.Tick(player.Next());
            recs.Add(Snap(bout, t + 1));
        }

        return recs;
    }

    private sealed record Tally(int Reads, int Guards, int Slips, int Counters, int NotInState, int CpuBusy, int OutOfReach, int InCooldown, int Dropped);

    /// <summary>
    /// The reference model of D1 to D3. It replays the recorded run: it spots every player punch start itself, reads the numbers the brain must have used from a twin
    /// generator (indexed by the draws made before the tick) and checks, tick by tick, that the brain defended exactly when D1 says and did exactly what D2 and D3 say.
    /// </summary>
    private static Tally CheckReferenceModel(AiTuning ai, List<Rec> recs)
    {
        var nums = Numbers(ai.RandomSeed, recs[^1].Draws + 5);
        var pending = new List<(int Tick, FighterState Kind, PunchTarget Target)>();
        var prev = new Rec(0, AiState.Wait, default, FighterState.Idle, MovePhase.None, 0, 0, null, null, false, false, 0, 0, FighterState.Idle, MovePhase.None, 0, null, null, null, 0, null);
        var hasDefended = false;
        var lastDefence = 0;
        var mode = Choice.None;
        var guardLast = 0;
        var slip = FighterState.Idle;
        var counterDrawn = false;
        var counterTick = 0;
        int reads = 0, guards = 0, slips = 0, counters = 0, notInState = 0, busy = 0, outOfReach = 0, cooldown = 0, dropped = 0;

        foreach (var r in recs)
        {
            var t = r.Tick;
            var where = $"seed {ai.RandomSeed} tick {t}";
            if (MoveSet.IsPunch(r.PlayerState) && r.PlayerPhase == MovePhase.Startup && !(prev.PlayerState == r.PlayerState && prev.PlayerPhase == MovePhase.Startup))
            {
                pending.Add((t + ai.ReactDelayFrames, r.PlayerState, r.PlayerTarget ?? PunchTarget.Head));
            }

            var due = pending.Where(p => p.Tick == t).ToList();
            pending.RemoveAll(p => p.Tick <= t);
            var delta = r.Draws - prev.Draws;
            var wasDefend = prev.Brain == AiState.Defend;
            var started = false;
            var readHere = due.Count == 1 && !wasDefend;

            if (due.Count == 1 && wasDefend)
            {
                dropped++;
            }
            else if (due.Count == 1)
            {
                var (_, kind, target) = due[0];
                var stateOk = prev.Brain is AiState.Approach or AiState.Stalk or AiState.Recover;
                var cpuOk = IsFree(prev.CpuState);
                var gapOk = r.Gap <= ReachOf(kind) + 1e-9;
                var cooldownOk = !hasDefended || t - lastDefence >= ai.DefenceCooldownFrames;
                notInState += stateOk ? 0 : 1;
                busy += stateOk && !cpuOk ? 1 : 0;
                outOfReach += stateOk && cpuOk && !gapOk ? 1 : 0;
                cooldown += stateOk && cpuOk && gapOk && !cooldownOk ? 1 : 0;
                if (stateOk && cpuOk && gapOk && cooldownOk)
                {
                    reads++;
                    var n = nums[prev.Draws];
                    var choice = Choose(n, kind, target, ai);
                    switch (choice)
                    {
                        case Choice.Guard:
                            Assert.True(r.CpuInput == new FighterInput(GuardHeld: true), $"{where}: guard expected, input {r.CpuInput}");
                            Assert.True(delta == 1 && r.Brain == AiState.Defend, $"{where}: guard with {delta} draws, state {r.Brain}");
                            mode = Choice.Guard;
                            guardLast = t + ai.GuardHoldFrames - 1;
                            guards++;
                            break;
                        case Choice.Slip:
                            var left = nums[prev.Draws + 1] < 0.5;
                            Assert.True(r.CpuInput == new FighterInput(SlipLeftPressed: left, SlipRightPressed: !left), $"{where}: slip expected, input {r.CpuInput}");
                            Assert.True(delta == 3 && r.Brain == AiState.Defend, $"{where}: slip with {delta} draws, state {r.Brain}");
                            mode = Choice.Slip;
                            slip = left ? FighterState.SlipLeft : FighterState.SlipRight;
                            counterDrawn = nums[prev.Draws + 2] < ai.CounterChance;
                            counterTick = t + Moves.Get(slip).StartupFrames + Moves.Get(slip).PunchCancelFromActiveFrame - 1;
                            slips++;
                            break;
                        default:
                            Assert.True(!r.CpuInput.GuardHeld && !r.CpuInput.SlipLeftPressed && !r.CpuInput.SlipRightPressed, $"{where}: no defence expected, input {r.CpuInput}");
                            Assert.True(delta is 1 or 2 && r.Brain != AiState.Defend, $"{where}: nothing with {delta} draws, state {r.Brain}");
                            break;
                    }

                    if (choice != Choice.None)
                    {
                        hasDefended = true;
                        lastDefence = t;
                        started = true;
                    }
                }
                else
                {
                    Assert.True(delta <= 1 && r.Brain != AiState.Defend, $"{where}: ineligible read drew {delta}, state {r.Brain}");
                }
            }

            if (started)
            {
                prev = r;
                continue;
            }

            switch (mode)
            {
                case Choice.Guard:
                    if (t <= guardLast)
                    {
                        Assert.True(r.CpuInput == new FighterInput(GuardHeld: true) && r.Brain == AiState.Defend && delta == 0, $"{where}: guard hold");
                    }
                    else
                    {
                        Assert.True(!r.CpuInput.GuardHeld && r.Brain != AiState.Defend, $"{where}: guard release (input {r.CpuInput}, state {r.Brain})");
                        mode = Choice.None;
                    }

                    break;
                case Choice.Slip:
                    var continuing = prev.CpuState == slip;
                    if (!continuing)
                    {
                        Assert.True(r.Brain != AiState.Defend && !r.CpuInput.SlipLeftPressed && !r.CpuInput.SlipRightPressed, $"{where}: slip over");
                        mode = Choice.None;
                    }
                    else if (t == counterTick && counterDrawn)
                    {
                        Assert.True(r.CpuInput == new FighterInput(CrossPressed: ai.CounterPunch == FighterState.Cross, JabPressed: ai.CounterPunch == FighterState.Jab), $"{where}: counter input {r.CpuInput}");
                        Assert.True(r.Brain == AiState.Recover && delta == 0, $"{where}: counter state {r.Brain}, {delta} draws");
                        Assert.True(r.CpuState == ai.CounterPunch && r.CpuPhase == MovePhase.Startup && r.CpuFrame == 1 && r.CpuChain == 1, $"{where}: counter did not start as a fresh punch ({r.CpuState} {r.CpuPhase} {r.CpuFrame} chain {r.CpuChain})");
                        counters++;
                        mode = Choice.None;
                    }
                    else
                    {
                        Assert.True(r.CpuInput == default && r.Brain == AiState.Defend && delta == 0, $"{where}: slip wait, input {r.CpuInput}, state {r.Brain}");
                    }

                    break;
                default:
                    Assert.True(!r.CpuInput.GuardHeld && !r.CpuInput.SlipLeftPressed && !r.CpuInput.SlipRightPressed && !r.CpuInput.JabPressed && !r.CpuInput.CrossPressed, $"{where}: an unasked press, input {r.CpuInput}");
                    Assert.True(r.Brain != AiState.Defend && (readHere || delta <= 1), $"{where}: state {r.Brain}, {delta} draws outside a read");
                    break;
            }

            prev = r;
        }

        return new Tally(reads, guards, slips, counters, notInState, busy, outOfReach, cooldown, dropped);
    }

    [Fact]
    public void AC26_To_AC28_AReferenceModelOfD1ToD3AgreesWithTheRealBrainOnEveryTickOfThreeMinutesOfARandomPlayerWithFourSeeds()
    {
        var total = new int[9];
        foreach (var seed in new[] { Shipped.RandomSeed, 1, 2, 3 })
        {
            var ai = Shipped with { RandomSeed = seed, AttackChance = 0, ThinkIntervalFrames = 120, StartDelayFrames = 0 };
            var t = CheckReferenceModel(ai, RunRandom(ai, ThreeMinutes, (ulong)seed + 11));
            var parts = new[] { t.Reads, t.Guards, t.Slips, t.Counters, t.NotInState, t.CpuBusy, t.OutOfReach, t.InCooldown, t.Dropped };
            for (var i = 0; i < total.Length; i++)
            {
                total[i] += parts[i];
            }
        }

        _output.WriteLine($"reference model, 4 seeds x 3 minutes: eligible reads {total[0]}, guards {total[1]}, slips {total[2]}, counters {total[3]}; reads refused: brain state {total[4]}, CPU fighter busy {total[5]}, out of reach {total[6]}, cooldown {total[7]}, dropped in Defend {total[8]}");
        Assert.True(total[1] > 20 && total[2] > 15 && total[3] > 2, "the script must exercise guards, slips and counters");
        Assert.True(total[5] > 0 && total[6] > 0 && total[7] > 0 && total[8] > 0, "the script must exercise every reason a read is refused");
    }

    [Fact]
    public void AC26_EveryPlayerPunchStartIsReadExactlyOnceOneDrawEachWhenTheDefenceCanNeverHappen()
    {
        // A slip chance of 1e-12 draws on every eligible read yet never defends (no cooldown, no Defend), so the draws count the reads.
        var ai = Shipped with { RandomSeed = 5, AttackChance = 0, ThinkIntervalFrames = 120, StartDelayFrames = 0, GuardChance = 0, SlipChance = 1e-12 };
        var recs = RunRandom(ai, ThreeMinutes, 99);
        var prev = recs[0];
        var expected = 0;
        var starts = new List<(int Tick, FighterState Kind)>();
        foreach (var r in recs.Skip(1))
        {
            if (MoveSet.IsPunch(r.PlayerState) && r.PlayerPhase == MovePhase.Startup && !(prev.PlayerState == r.PlayerState && prev.PlayerPhase == MovePhase.Startup))
            {
                starts.Add((r.Tick, r.PlayerState));
            }

            prev = r;
        }

        // Think rolls (one per 120 ticks of Stalk) are also draws; they come after a tick's read and never on a read tick of a refused read, so count them out.
        var thinkAllowance = recs.Count / 120 + 2;
        foreach (var (tick, kind) in starts)
        {
            var readTick = tick + ai.ReactDelayFrames;
            if (readTick <= recs.Count && recs[readTick - 1].Gap <= ReachOf(kind) + 1e-9)
            {
                expected++;
            }
        }

        var draws = recs[^1].Draws;
        _output.WriteLine($"{starts.Count} punches started, {expected} read in reach, {draws} draws");
        Assert.True(starts.Count > 100);
        Assert.InRange(draws, expected, expected + thinkAllowance);
    }

    [Fact]
    public void AC26_AOneTwoIsTwoReadsAndAHeldKeyRepeatIsOneReadPerPunch()
    {
        var ai = Quiet(5) with { GuardChance = 0, SlipChance = 1e-12 };
        var g = ai.EngageGapM;
        var bout = new Bout(Moves, ai, -g / 2, g / 2);
        for (var i = 0; i < 10; i++)
        {
            bout.Tick(default);
        }

        var starts = 0;
        var followed = false;
        var prev = (State: FighterState.Idle, Phase: MovePhase.None);
        for (var t = 0; t < 100; t++)
        {
            // Jab on tick 0, then a named follow-up cross as soon as the jab is in Recovery (a One-Two), then a lone jab.
            var input = t == 0 ? Sim.Press(FighterState.Jab) : !followed && bout.Player.State == FighterState.Jab && bout.Player.Phase == MovePhase.Recovery && bout.Player.PhaseFrame == 2 ? Sim.Press(FighterState.Cross) : t == 70 ? Sim.Press(FighterState.Jab) : default;
            followed |= input.CrossPressed;
            bout.Tick(input);
            if (MoveSet.IsPunch(bout.Player.State) && bout.Player.Phase == MovePhase.Startup && !(prev.State == bout.Player.State && prev.Phase == MovePhase.Startup))
            {
                starts++;
            }

            prev = (bout.Player.State, bout.Player.Phase);
        }

        Assert.Equal(3, starts);
        Assert.Equal(3, bout.Brain.Random.Draws);
    }

    [Fact]
    public void AC3_TwoRunsWithTheSameSeedAreIdenticalIncludingEveryDefenceAndADifferentSeedIsNot()
    {
        var a = RunRandom(Shipped, ThreeMinutes, 21);
        var b = RunRandom(Shipped, ThreeMinutes, 21);
        Assert.True(a.SequenceEqual(b), "two runs with the same seed and script differ");
        Assert.True(a.Count(r => r.CpuInput.GuardHeld) > 0 && a.Count(r => r.CpuInput.SlipLeftPressed || r.CpuInput.SlipRightPressed) > 0 && a.Any(r => r.Brain == AiState.Defend));
        Assert.True(a.Any(r => r.Brain == AiState.Attack) && a.Any(r => MoveSet.IsPunch(r.CpuState)), "the run must contain attacks too");
        var c = RunRandom(Shipped with { RandomSeed = Shipped.RandomSeed + 1 }, ThreeMinutes, 21);
        Assert.False(a.SequenceEqual(c));
    }

    [Fact]
    public void AC25_ACpuWhoseGuardAndSlipChancesAreZeroNeverDefendsEveryPlayerContactLandsAndItsDrawsAreOnlyTheOnesOfStep1b()
    {
        var ai = TestData.AiNoDefence();
        var recs = RunRandom(ai, ThreeMinutes, 21);
        Assert.DoesNotContain(recs, r => r.Brain == AiState.Defend);
        Assert.DoesNotContain(recs, r => r.CpuInput.GuardHeld || r.CpuInput.SlipLeftPressed || r.CpuInput.SlipRightPressed);
        Assert.DoesNotContain(recs, r => r.PlayerOutcome is HitOutcome.Blocked or HitOutcome.Slipped);
        Assert.Contains(recs, r => r.PlayerOutcome == HitOutcome.Landed);

        // Every draw of step 1b is a think roll, or the plan choice on entering Tell: count them from the recorded states.
        var thinkAndPlan = 0;
        for (var i = 1; i < recs.Count; i++)
        {
            thinkAndPlan += recs[i].Draws - recs[i - 1].Draws;
            Assert.True(recs[i].Draws - recs[i - 1].Draws <= 2, $"tick {recs[i].Tick}: {recs[i].Draws - recs[i - 1].Draws} draws");
            if (recs[i].Draws != recs[i - 1].Draws)
            {
                Assert.True(recs[i - 1].Brain is AiState.Stalk or AiState.Tell || recs[i].Brain is AiState.Tell, $"tick {recs[i].Tick}: a draw outside the offence ({recs[i - 1].Brain} -> {recs[i].Brain})");
            }
        }

        _output.WriteLine($"no-defence run: {thinkAndPlan} draws, all in Stalk or on entering Tell");
    }

    [Fact]
    public void AC18_ALandedPlayerPunchSendsAnApproachStalkOrTellBrainToRecoverAndChangesNothingInAttackRecoverOrDefendEvenWithDefencesOn()
    {
        foreach (var from in new[] { AiState.Approach, AiState.Stalk, AiState.Tell })
        {
            var rig = new Rig(Quiet(2) with { AttackChance = 1, ThinkIntervalFrames = 5 });
            if (from == AiState.Approach)
            {
                rig.Tick1(gap: 2.0);
            }
            else
            {
                rig.Until(from);
            }

            Assert.Equal(from, rig.Brain.State);
            Assert.Equal(AiState.Recover, rig.Tick1(landed: true).State);
        }

        var guardSeed = SeedWhere(r => r < Shipped.GuardChance);
        var d = Stalking(Quiet(guardSeed));
        d.Punch(FighterState.Jab, PunchTarget.Head, Shipped.EngageGapM, Shipped.ReactDelayFrames + 1);
        for (var i = 0; i < 12; i++)
        {
            var s = d.Tick1(landed: true, cpu: FighterState.Guarding);
            Assert.Equal(AiState.Defend, s.State);
            Assert.True(s.Input.GuardHeld && s.Input.MoveAxis == 0);
        }

        var rec = new Rig(Quiet(4) with { AttackChance = 1, ThinkIntervalFrames = 5 });
        rec.Until(AiState.Recover);
        Assert.Equal(AiState.Recover, rec.Tick1(landed: true).State);
    }

    [Fact]
    public void AC29_OverThreeMinutesOfOneHeadJabASecondAtMostTheForgivingShareIsDefendedAndBodyJabsAlwaysLand()
    {
        (int Reached, int Defended, int Blocked, int Slipped, int Counters) Run(bool body, int seed)
        {
            var bout = new Bout(Moves, Shipped with { RandomSeed = seed }, Roster.PlayerX, Roster.OpponentX);
            int reached = 0, defended = 0, blocked = 0, slipped = 0, counters = 0;
            for (var t = 0; t < ThreeMinutes; t++)
            {
                bout.Tick(t % 60 == 0 ? new FighterInput(JabPressed: true, BodyHeld: body) : default);
                if (bout.PlayerStrike is { } strike)
                {
                    reached++;
                    blocked += strike.Outcome == HitOutcome.Blocked ? 1 : 0;
                    slipped += strike.Outcome == HitOutcome.Slipped ? 1 : 0;
                    defended += strike.Outcome == HitOutcome.Landed ? 0 : 1;
                    Assert.True(!body || strike.Outcome == HitOutcome.Landed, $"a body jab was {strike.Outcome} (tick {t})");
                }

                counters += bout.CpuInput.CrossPressed && bout.Brain.State == AiState.Recover ? 1 : 0;
            }

            return (reached, defended, blocked, slipped, counters);
        }

        var limit = Shipped.GuardChance + Shipped.SlipChance + 0.1;
        var shipped = Run(false, Shipped.RandomSeed);
        var shippedBody = Run(true, Shipped.RandomSeed);
        _output.WriteLine($"shipped seed: {shipped.Reached} head jabs reached, {shipped.Defended} defended ({(double)shipped.Defended / shipped.Reached:P0}: {shipped.Blocked} blocked, {shipped.Slipped} slipped; limit {limit:P0}), counters {shipped.Counters} after {shipped.Slipped} slips (limit {Shipped.CounterChance + 0.1:P0}); {shippedBody.Reached} body jabs reached, all landed");
        Assert.True(shipped.Reached > 100 && shippedBody.Reached > 100);
        Assert.True((double)shipped.Defended / shipped.Reached <= limit, "the shipped seed defended more than guardChance + slipChance + 0.1");
        Assert.True(shipped.Slipped == 0 || (double)shipped.Counters / shipped.Slipped <= Shipped.CounterChance + 0.1);

        // Eight more seeds, pooled: the shares must sit near the chances, so "at most" is not met by a CPU that does nothing, nor exceeded on average.
        int reached = 0, defended = 0, slipped = 0, counters = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            var h = Run(false, seed);
            var b = Run(true, seed);
            Assert.Equal(b.Reached, b.Reached - b.Defended);
            reached += h.Reached;
            defended += h.Defended;
            slipped += h.Slipped;
            counters += h.Counters;
        }

        var share = (double)defended / reached;
        _output.WriteLine($"8 seeds pooled: {reached} head jabs, {defended} defended ({share:P1}), {slipped} slips, {counters} counters ({(double)counters / slipped:P1})");
        Assert.InRange(share, 0.12, Shipped.GuardChance + Shipped.SlipChance + 0.05);
        Assert.InRange((double)counters / slipped, Shipped.CounterChance - 0.12, Shipped.CounterChance + 0.1);
    }

    [Fact]
    public void P1_TheBrainHoldsNoFighterGeometryOrDelegateAndTheBoutAsksTheRangeOncePerTickWithDefencesOn()
    {
        var ctors = typeof(AiBrain).GetConstructors();
        var ctor = Assert.Single(ctors);
        Assert.Equal(new[] { typeof(AiTuning) }, ctor.GetParameters().Select(p => p.ParameterType).ToArray());

        var fields = typeof(AiBrain).GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var forbidden = new[] { typeof(PlayerFighter), typeof(PunchContact), typeof(BodySurface), typeof(Bout) };
        foreach (var f in fields)
        {
            Assert.False(typeof(Delegate).IsAssignableFrom(f.FieldType), $"{f.Name} is a delegate");
            Assert.DoesNotContain(f.FieldType, forbidden);
            foreach (var arg in f.FieldType.GetGenericArguments())
            {
                Assert.DoesNotContain(arg, forbidden);
                Assert.False(typeof(Delegate).IsAssignableFrom(arg), $"{f.Name} holds a delegate");
            }
        }

        var path = Path.Combine(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(path, "Boxing.sln")))
        {
            path = Path.GetDirectoryName(path) ?? throw new InvalidOperationException("repo root not found");
        }

        foreach (var file in new[] { "AiBrain.cs", "AiTuning.cs" })
        {
            var text = File.ReadAllText(Path.Combine(path, "src", "Core", file));
            Assert.DoesNotContain("HeadReach", text);
            Assert.DoesNotContain("PunchContact", text);
            Assert.DoesNotContain("BodySurface", text);
            Assert.DoesNotContain("PlayerFighter", text);
        }

        var calls = 0;
        var recs = RunRandom(Shipped, ThreeMinutes, 31, (player, cpu) =>
        {
            calls++;
            return cpu - player;
        });
        Assert.Equal(ThreeMinutes, calls);
        Assert.Contains(recs, r => r.Brain == AiState.Defend);
    }

    [Fact]
    public void AC10_ThreeMinutesOfTheWholeBoutWithDefencesFitInTheCoreBudget()
    {
        RunRandom(Shipped, 600, 41);
        var best = double.MaxValue;
        for (var i = 0; i < 3; i++)
        {
            var sw = Stopwatch.StartNew();
            var recs = RunRandom(Shipped, ThreeMinutes, 41);
            sw.Stop();
            Assert.Contains(recs, r => r.Brain == AiState.Defend);
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds);
        }

        _output.WriteLine($"10800 bout ticks with defences (including recording): {best:0.0} ms of {Shipped.CoreBudgetMs} ms");
        Assert.True(best < Shipped.CoreBudgetMs, $"{best} ms");
    }
}
