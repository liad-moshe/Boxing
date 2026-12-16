using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>Issue #35 step 3: the opponent defends (docs/specs/ai-opponent.md Part D, AC26 to AC29, AC18 and AC3 with defences). Every number comes from the shipped data files.</summary>
public class AiDefenceTests
{
    private const int ThreeMinutes = 10800;
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.Ai();
    private static readonly FighterRoster Roster = TestData.Roster();
    private readonly ITestOutputHelper _output;

    public AiDefenceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>The shipped tuning with a seed, no attack rolls and think rolls so far apart that they never fall inside a test punch.</summary>
    private static AiTuning Quiet(int seed) => Ai with { RandomSeed = seed, AttackChance = 0, ThinkIntervalFrames = 120 };

    private static double ReachOf(FighterState kind) => Moves.Get(kind).ReachM;

    // ---------------------------------------------------------------- brain driven with hand-made views (numbers only)

    private sealed class Rig
    {
        public Rig(AiTuning ai)
        {
            Brain = new AiBrain(ai);
        }

        public AiBrain Brain { get; }

        public int Tick { get; private set; }

        /// <summary>The brain's state after each tick of the latest <see cref="Throw"/>.</summary>
        public AiState[] LastStates { get; private set; } = [];

        public FighterInput Step(
            FighterState player = FighterState.Idle,
            MovePhase phase = MovePhase.None,
            int frame = 0,
            PunchTarget? target = null,
            double? gap = null,
            FighterState cpu = FighterState.Idle,
            MovePhase cpuPhase = MovePhase.None,
            int cpuFrame = 0,
            bool landed = false)
        {
            Tick++;
            return Brain.Decide(new AiView(gap ?? Ai.EngageGapM, cpu, cpuPhase, cpuFrame, player, phase, frame, target, Tick, landed));
        }

        public void Until(AiState state)
        {
            for (var guard = 0; Brain.State != state; guard++)
            {
                Assert.True(guard < 3000, $"never reached {state}");
                Step();
            }
        }

        /// <summary>The player throws a punch that starts on the next tick; returns the brain's draws and input on each of its first <paramref name="ticks"/> ticks.</summary>
        public (int[] Draws, FighterInput[] Inputs) Throw(FighterState kind, PunchTarget target, double gap, FighterState cpu = FighterState.Idle, MovePhase cpuPhase = MovePhase.None, int ticks = 10)
        {
            var startup = Moves.Get(kind).StartupFrames;
            var draws = new int[ticks];
            var inputs = new FighterInput[ticks];
            LastStates = new AiState[ticks];
            for (var k = 0; k < ticks; k++)
            {
                var before = Brain.Random.Draws;
                inputs[k] = k < startup
                    ? Step(kind, MovePhase.Startup, k + 1, target, gap, cpu, cpuPhase)
                    : Step(kind, MovePhase.Active, k - startup + 1, target, gap, cpu, cpuPhase);
                draws[k] = Brain.Random.Draws - before;
                LastStates[k] = Brain.State;
            }

            return (draws, inputs);
        }
    }

    private static Rig Stalking(AiTuning ai)
    {
        var rig = new Rig(ai);
        rig.Until(AiState.Stalk);
        return rig;
    }

    public static IEnumerable<object[]> Punches() =>
    [
        [FighterState.Jab, PunchTarget.Head],
        [FighterState.Cross, PunchTarget.Head],
        [FighterState.Jab, PunchTarget.Body],
        [FighterState.Cross, PunchTarget.Body],
        [FighterState.LeadHook, PunchTarget.Head],
        [FighterState.RearHook, PunchTarget.Body],
        [FighterState.LeadUppercut, PunchTarget.Head],
        [FighterState.RearUppercut, PunchTarget.Head],
    ];

    // ---------------------------------------------------------------- AC26

    [Theory]
    [MemberData(nameof(Punches))]
    public void AC26_AnEligiblePunchIsReadOnceOnTheReadTickWithExactlyTheDrawsAndTheChoiceOfD1(FighterState kind, PunchTarget target)
    {
        var gap = Math.Min(Ai.EngageGapM, ReachOf(kind)) - 0.01;
        var head = target == PunchTarget.Head;
        var guards = 0;
        var slips = 0;
        var nothings = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var rig = Stalking(Quiet(seed));
            var shadow = new AiRandom(seed);
            for (var i = 0; i < rig.Brain.Random.Draws; i++)
            {
                shadow.Next();
            }

            var r = shadow.Next();
            var (draws, inputs) = rig.Throw(kind, target, gap, ticks: 12);
            var read = Ai.ReactDelayFrames;
            for (var k = 0; k < draws.Length; k++)
            {
                if (k != read)
                {
                    Assert.True(draws[k] == 0, $"seed {seed}: {draws[k]} draws on punch tick {k}");
                    Assert.True(k < read ? inputs[k] == default : true, $"seed {seed}: input before the read");
                }
            }

            var guard = r < Ai.GuardChance && head;
            var slip = !guard && r < Ai.GuardChance + Ai.SlipChance && head && kind is FighterState.Jab or FighterState.Cross;
            if (guard)
            {
                guards++;
                Assert.Equal(1, draws[read]);
                Assert.Equal(new FighterInput(GuardHeld: true), inputs[read]);
                Assert.Equal(AiState.Defend, rig.Brain.State);
            }
            else if (slip)
            {
                slips++;
                var left = shadow.Next() < 0.5;
                shadow.Next();
                Assert.Equal(3, draws[read]);
                Assert.Equal(new FighterInput(SlipLeftPressed: left, SlipRightPressed: !left), inputs[read]);
                Assert.Equal(AiState.Defend, rig.LastStates[read]);
            }
            else
            {
                nothings++;
                Assert.Equal(1, draws[read]);
                Assert.Equal(default, inputs[read]);
                Assert.Equal(AiState.Stalk, rig.Brain.State);
            }
        }

        // The kind and the target decide what is possible at all (D1): a body punch never gives a defence, a hook or uppercut never a slip.
        Assert.True(nothings > 0);
        Assert.True(head ? guards > 0 : guards == 0, $"{kind} {target}: {guards} guards");
        Assert.True(head && kind is FighterState.Jab or FighterState.Cross ? slips > 0 : slips == 0, $"{kind} {target}: {slips} slips");
    }

    [Theory]
    [InlineData("wait")]
    [InlineData("tell")]
    [InlineData("attack")]
    [InlineData("defend")]
    [InlineData("gap")]
    [InlineData("busy-slip")]
    [InlineData("busy-punch")]
    public void AC26_NoDrawAndNoDefenceWhenTheBrainIsNotFreeOrTheFighterIsBusyOrTheGapIsTooBig(string case_)
    {
        // A seed whose first read guards, so "no defence" cannot be luck.
        var seed = Enumerable.Range(0, 200).First(s => new AiRandom(s).Next() < Ai.GuardChance);
        var ai = case_ == "tell" || case_ == "attack" ? Quiet(seed) with { AttackChance = 1, ThinkIntervalFrames = 20 } : Quiet(seed);
        var gap = Ai.EngageGapM;
        var cpu = FighterState.Idle;
        var phase = MovePhase.None;
        Rig rig;
        switch (case_)
        {
            case "wait":
                rig = new Rig(ai);
                break;
            case "tell":
                rig = new Rig(ai);
                rig.Until(AiState.Tell);
                break;
            case "attack":
                rig = new Rig(ai);
                rig.Until(AiState.Attack);
                cpu = FighterState.Jab;
                phase = MovePhase.Startup;
                break;
            case "defend":
                rig = Stalking(ai);
                rig.Throw(FighterState.Jab, PunchTarget.Head, gap);
                Assert.Equal(AiState.Defend, rig.Brain.State);
                cpu = FighterState.Guarding;
                break;
            case "gap":
                rig = Stalking(ai);
                gap = ReachOf(FighterState.Jab) + 0.01;
                break;
            case "busy-slip":
                rig = Stalking(ai);
                cpu = FighterState.SlipLeft;
                phase = MovePhase.Active;
                break;
            default:
                rig = Stalking(ai);
                cpu = FighterState.Jab;
                phase = MovePhase.Recovery;
                break;
        }

        var (draws, inputs) = rig.Throw(FighterState.Jab, PunchTarget.Head, gap, cpu, phase);
        Assert.All(draws, d => Assert.Equal(0, d));
        Assert.DoesNotContain(inputs, i => i.SlipLeftPressed || i.SlipRightPressed);

        // The running guard of the "defend" case holds on; in every other case no guard is pressed either.
        Assert.True(case_ == "defend" || inputs.All(i => !i.GuardHeld), $"{case_}: the CPU guarded");
    }

    [Theory]
    [InlineData(FighterState.Guarding)]
    [InlineData(FighterState.GuardRaising)]
    [InlineData(FighterState.Idle)]
    public void AC26_AnIdleOrGuardingFighterIsFreeToDefend(FighterState cpu)
    {
        var seed = Enumerable.Range(0, 200).First(s => new AiRandom(s).Next() < Ai.GuardChance);
        var rig = Stalking(Quiet(seed));
        var (draws, _) = rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM, cpu);
        Assert.Equal(1, draws.Sum());
        Assert.Equal(AiState.Defend, rig.Brain.State);
    }

    [Fact]
    public void AC26_ABrainWhoseGuardAndSlipChancesAreBothZeroDrawsNothingOnAPlayersPunchSoItsDrawsStayThoseOfStep1b()
    {
        var rig = Stalking(Quiet(1) with { GuardChance = 0, SlipChance = 0 });
        var (draws, inputs) = rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM);
        Assert.All(draws, d => Assert.Equal(0, d));
        Assert.All(inputs, i => Assert.Equal(default, i));
        Assert.Equal(AiState.Stalk, rig.Brain.State);
    }

    [Fact]
    public void AC26_ARecoveringBrainIsFreeToDefendToo()
    {
        var seed = Enumerable.Range(0, 200).First(s => new AiRandom(s).Next() < Ai.GuardChance);
        var rig = Stalking(Quiet(seed));
        rig.Step(landed: true);
        Assert.Equal(AiState.Recover, rig.Brain.State);
        var (draws, inputs) = rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM, ticks: 5);
        Assert.Equal(1, draws.Sum());
        Assert.True(inputs[Ai.ReactDelayFrames].GuardHeld);
        Assert.Equal(AiState.Defend, rig.Brain.State);
    }

    // ---------------------------------------------------------------- AC27 to AC28 with the real bout

    private sealed record Throwing(
        string Defence,
        int ReadTick,
        int ReadDraws,
        bool Counter,
        int CounterTick,
        int EffectiveTick,
        int ContactTick,
        HitOutcome? Outcome,
        bool GuardingAtContact,
        bool EvadingAtContact,
        int HeldTicks,
        AiState StateAfterHold,
        Bout Bout);

    private static (Bout Bout, int Start) Standing(int seed, int extraTicks)
    {
        var g = Ai.EngageGapM;
        var bout = new Bout(Moves, Quiet(seed), -g / 2, g / 2);
        while (bout.Brain.State != AiState.Stalk)
        {
            bout.Tick(default);
        }

        for (var i = 0; i < extraTicks; i++)
        {
            bout.Tick(default);
        }

        return (bout, bout.Brain.Random.Draws);
    }

    /// <summary>A lone player punch thrown at a standing CPU in Stalk; watches the CPU's reaction for <paramref name="ticks"/> ticks.</summary>
    private static Throwing Throw(int seed, FighterState kind, bool body = false, int ticks = 70)
    {
        var (bout, _) = Standing(seed, 12);
        var press = new FighterInput(JabPressed: kind == FighterState.Jab, CrossPressed: kind == FighterState.Cross, BodyHeld: body);
        string defence = "none";
        int readTick = 0, readDraws = 0, counterTick = 0, effective = 0, contact = 0, held = 0;
        var counter = false;
        HitOutcome? outcome = null;
        bool guarding = false, evading = false;
        var stateAfterHold = AiState.Defend;
        for (var k = 0; k < ticks; k++)
        {
            var before = bout.Brain.Random.Draws;
            bout.Tick(k == 0 ? press : default);
            var input = bout.CpuInput;
            if (k == Ai.ReactDelayFrames)
            {
                readTick = k;
                readDraws = bout.Brain.Random.Draws - before;
                defence = input.GuardHeld ? "guard" : input.SlipLeftPressed ? "slipLeft" : input.SlipRightPressed ? "slipRight" : "none";
            }

            if (defence == "guard" && input.GuardHeld)
            {
                held++;
            }

            if (defence == "guard" && effective == 0 && bout.Cpu.State == FighterState.Guarding)
            {
                effective = k;
            }

            if (defence.StartsWith("slip", StringComparison.Ordinal) && effective == 0 && bout.Cpu.IsEvading)
            {
                effective = k;
            }

            if (defence.StartsWith("slip", StringComparison.Ordinal) && k > readTick && input.CrossPressed)
            {
                counter = true;
                counterTick = k;
            }

            if (bout.PlayerStrike is { } strike)
            {
                contact = k;
                outcome = strike.Outcome;
                guarding = bout.Cpu.IsBlocking;
                evading = bout.Cpu.IsEvading;
            }

            if (defence == "guard" && k == readTick + Ai.GuardHoldFrames)
            {
                stateAfterHold = bout.Brain.State;
            }
        }

        return new Throwing(defence, readTick, readDraws, counter, counterTick, effective, contact, outcome, guarding, evading, held, stateAfterHold, bout);
    }

    [Theory]
    [InlineData(FighterState.Jab)]
    [InlineData(FighterState.Cross)]
    public void AC27_AGuardIsUpOnTheContactTickAndBlocksASlipEvadesAndSlipsAndNoDefenceLandsOnBothSides(FighterState kind)
    {
        var seen = new Dictionary<string, int>();
        var margins = new Dictionary<string, int>();
        for (var seed = 0; seed < 150; seed++)
        {
            var t = Throw(seed, kind);
            seen[t.Defence] = seen.GetValueOrDefault(t.Defence) + 1;
            Assert.True(t.Outcome is not null, $"seed {seed}: the punch never reached");
            Assert.Equal(Moves.Get(kind).StartupFrames, t.ContactTick);
            switch (t.Defence)
            {
                case "guard":
                    Assert.True(t.GuardingAtContact && t.Outcome == HitOutcome.Blocked, $"seed {seed}: guard gave {t.Outcome}");
                    margins["guard"] = t.ContactTick - t.EffectiveTick;
                    break;
                case "slipLeft":
                case "slipRight":
                    Assert.True(t.EvadingAtContact && t.Outcome == HitOutcome.Slipped, $"seed {seed}: {t.Defence} gave {t.Outcome}");
                    margins[t.Defence] = t.ContactTick - t.EffectiveTick;
                    break;
                default:
                    Assert.Equal(HitOutcome.Landed, t.Outcome);
                    break;
            }
        }

        Assert.True(seen.ContainsKey("guard") && seen.ContainsKey("slipLeft") && seen.ContainsKey("slipRight") && seen.ContainsKey("none"), string.Join(", ", seen));
        Assert.All(margins.Values, m => Assert.True(m >= 0));
        _output.WriteLine($"{kind}: contact on tick {Moves.Get(kind).StartupFrames} of the punch; ticks the defence was already up: " + string.Join(", ", margins.Select(m => $"{m.Key} {m.Value}")) + $"; outcomes {string.Join(", ", seen)}");
    }

    [Fact]
    public void AC28_TheGuardIsHeldForExactlyGuardHoldFramesThenReleasedAndTheBrainIsBackInStalk()
    {
        var found = 0;
        for (var seed = 0; seed < 100 && found < 5; seed++)
        {
            var t = Throw(seed, FighterState.Jab);
            if (t.Defence != "guard")
            {
                continue;
            }

            found++;
            Assert.Equal(1, t.ReadDraws);
            Assert.Equal(Ai.GuardHoldFrames, t.HeldTicks);
            Assert.Equal(AiState.Stalk, t.StateAfterHold);
            Assert.NotEqual(FighterState.Guarding, t.Bout.Cpu.State);
        }

        Assert.Equal(5, found);
    }

    [Fact]
    public void AC28_ACounterIsPressedOnTheSlipsFirstCounterTickAsAChainOfOneAndTheBrainEntersRecover()
    {
        var counters = 0;
        var plain = 0;
        for (var seed = 0; seed < 300 && (counters < 4 || plain < 4); seed++)
        {
            var (bout, _) = Standing(seed, 12);
            var states = new List<(FighterState State, MovePhase Phase, int Frame, AiState Brain, int Chain, FighterInput Input)>();
            for (var k = 0; k < 90; k++)
            {
                bout.Tick(k == 0 ? new FighterInput(JabPressed: true) : default);
                states.Add((bout.Cpu.State, bout.Cpu.Phase, bout.Cpu.PhaseFrame, bout.Brain.State, bout.Cpu.ChainLength, bout.CpuInput));
            }

            var slip = states.FindIndex(s => s.Input.SlipLeftPressed || s.Input.SlipRightPressed);
            if (slip < 0)
            {
                continue;
            }

            var slipState = states[slip].State;
            var counterAt = states.FindIndex(s => s.Input.CrossPressed);
            if (counterAt >= 0)
            {
                counters++;
                var expected = slip + Moves.Get(slipState).StartupFrames + Moves.Get(slipState).PunchCancelFromActiveFrame - 1;
                Assert.Equal(expected, counterAt);
                Assert.Equal((slipState, MovePhase.Active, Moves.Get(slipState).PunchCancelFromActiveFrame - 1), (states[counterAt - 1].State, states[counterAt - 1].Phase, states[counterAt - 1].Frame));
                Assert.Equal((FighterState.Cross, MovePhase.Startup, 1, 1), (states[counterAt].State, states[counterAt].Phase, states[counterAt].Frame, states[counterAt].Chain));
                Assert.Equal(AiState.Recover, states[counterAt].Brain);
                Assert.Equal(AiState.Defend, states[counterAt - 1].Brain);
                Assert.Equal(1, states.Count(s => s.Input.CrossPressed));
            }
            else
            {
                plain++;
                Assert.DoesNotContain(states, s => s.Input.CrossPressed || s.Input.JabPressed);
                Assert.Equal(AiState.Stalk, states[^1].Brain);
                Assert.Contains(states, s => s.Brain == AiState.Defend);
            }
        }

        Assert.True(counters >= 4 && plain >= 4, $"{counters} counters, {plain} slips without");
    }

    [Fact]
    public void AC28_NoNewReadHappensForDefenceCooldownFramesAfterADefenceStarts()
    {
        var seed = Enumerable.Range(0, 200).First(s => new AiRandom(s).Next() < Ai.GuardChance);
        foreach (var delta in new[] { Ai.DefenceCooldownFrames - 1, Ai.DefenceCooldownFrames })
        {
            var rig = Stalking(Quiet(seed));
            var (_, first) = rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM, ticks: 5);
            var readTick = rig.Tick - 5 + Ai.ReactDelayFrames + 1;
            Assert.True(first[Ai.ReactDelayFrames].GuardHeld);
            while (rig.Tick < readTick + delta - Ai.ReactDelayFrames - 1)
            {
                rig.Step(cpu: FighterState.Guarding);
            }

            Assert.NotEqual(AiState.Defend, rig.Brain.State);
            var (draws, _) = rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM, ticks: 6);
            Assert.Equal(readTick + delta, rig.Tick - 6 + Ai.ReactDelayFrames + 1);
            Assert.True((draws.Sum() == 0) == (delta < Ai.DefenceCooldownFrames), $"{delta} ticks after the defence started: {draws.Sum()} draws");
        }
    }

    // ---------------------------------------------------------------- AC18, AC3

    [Fact]
    public void AC18_ALandedPlayerPunchChangesNothingWhileTheBrainDefends()
    {
        var seed = Enumerable.Range(0, 200).First(s => new AiRandom(s).Next() < Ai.GuardChance);
        var rig = Stalking(Quiet(seed));
        rig.Throw(FighterState.Jab, PunchTarget.Head, Ai.EngageGapM, ticks: 4);
        Assert.Equal(AiState.Defend, rig.Brain.State);
        for (var i = 0; i < 10; i++)
        {
            var input = rig.Step(landed: true, cpu: FighterState.Guarding);
            Assert.Equal(AiState.Defend, rig.Brain.State);
            Assert.True(input.GuardHeld && input.MoveAxis == 0);
        }
    }

    private static FighterInput PlayerScript(int tick)
    {
        var first = tick % 45 == 0;
        return (tick / 45 % 12) switch
        {
            0 or 8 => new FighterInput(MoveAxis: 1),
            1 or 11 => first ? Sim.Press(FighterState.Jab) : default,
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

    [Fact]
    public void AC3_TwoRunsWithTheSameSeedGiveTheSameDefencesAndCountersTickForTick()
    {
        List<(string?, AiState, FighterInput, FighterState, MovePhase, double, int)> Run()
        {
            var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX);
            var list = new List<(string?, AiState, FighterInput, FighterState, MovePhase, double, int)>();
            for (var tick = 0; tick < ThreeMinutes; tick++)
            {
                bout.Tick(tick % 30 == 0 ? Sim.Press(FighterState.Jab) : PlayerScript(tick));
                list.Add((bout.Brain.Plan?.Name, bout.Brain.State, bout.CpuInput, bout.Cpu.State, bout.Cpu.Phase, bout.CpuX, bout.Brain.Random.Draws));
            }

            return list;
        }

        var a = Run();
        Assert.Equal(a, Run());
        Assert.True(a.Count(s => s.Item3.GuardHeld) > 0 && a.Count(s => s.Item3.SlipLeftPressed || s.Item3.SlipRightPressed) > 0, "the script never made the CPU guard and slip");
        Assert.Contains(a, s => s.Item2 == AiState.Defend);
    }

    // ---------------------------------------------------------------- AC29

    private sealed record Shares(int Jabs, int Defended, int Slips, int Counters);

    private static Shares ThreeMinuteJabs(bool body, int seed)
    {
        var bout = new Bout(Moves, Ai with { RandomSeed = seed }, Roster.PlayerX, Roster.OpponentX);
        int jabs = 0, defended = 0, slips = 0, counters = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(tick % 60 == 0 ? new FighterInput(JabPressed: true, BodyHeld: body) : default);
            if (bout.PlayerStrike is { } strike)
            {
                jabs++;
                defended += strike.Outcome == HitOutcome.Landed ? 0 : 1;
                Assert.True(!body || strike.Outcome == HitOutcome.Landed, "a body jab was defended");
            }

            slips += bout.CpuInput.SlipLeftPressed || bout.CpuInput.SlipRightPressed ? 1 : 0;
            counters += bout.CpuInput.CrossPressed && bout.Brain.State == AiState.Recover ? 1 : 0;
        }

        return new Shares(jabs, defended, slips, counters);
    }

    [Fact]
    public void AC29_OverThreeMinutesOfOneJabASecondTheCpuDefendsAtMostTheForgivingShareBodyJabsAlwaysLandAndCountersAreRare()
    {
        var head = ThreeMinuteJabs(false, Ai.RandomSeed);
        var body = ThreeMinuteJabs(true, Ai.RandomSeed);
        var share = (double)head.Defended / head.Jabs;
        _output.WriteLine($"head jabs in reach {head.Jabs}: defended {head.Defended} ({share:P0}), slips {head.Slips}, counters {head.Counters}; body jabs in reach {body.Jabs}, all landed");
        Assert.True(head.Jabs > 60 && body.Jabs > 60, "too few jabs reached to prove anything");
        Assert.True(share <= Ai.GuardChance + Ai.SlipChance + 0.1, $"the CPU defended {share:P0} of the jabs");
        Assert.True(head.Defended > 0, "the CPU never defended");
        Assert.True(head.Slips == 0 || (double)head.Counters / head.Slips <= Ai.CounterChance + 0.1, $"{head.Counters} counters after {head.Slips} slips");
    }
}
