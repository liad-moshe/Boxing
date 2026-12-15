using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for issue #35 step 1b (docs/specs/ai-opponent.md AC13 to AC20, the Core part of AC22, and AC3/AC5/AC7/AC9/AC10 with an attacking CPU),
/// written independently of the developer's AiAttackTests. Plan names, punches and weights are read from the shipped JSON here, not from the parser, and every
/// timing is derived from the shipped data files. Everything drives the real <see cref="Bout"/>, one tick at a time, and checks what was observed.
/// </summary>
public class QaStep1bAiAcceptanceTests
{
    private const int ThreeMinutes = 10800;
    private const double Eps = 1e-9;

    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly AiTuning Ai = TestData.AiNoDefence();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly double Step = Moves.WalkSpeedMps / Moves.TickRate;

    private static readonly IReadOnlyList<PlanData> Plans = JsonNode.Parse(TestData.AiText())!["attack"]!["plans"]!.AsArray()
        .Select(p => new PlanData(
            p!["name"]!.GetValue<string>(),
            p["punches"]!.AsArray().Select(x => x!.GetValue<string>()).ToArray(),
            p["weight"]!.GetValue<double>()))
        .ToList();

    private readonly ITestOutputHelper _output;

    public QaStep1bAiAcceptanceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed record PlanData(string Name, string[] Punches, double Weight);

    /// <summary>One tick of the bout as observed after it ran (the brain state is the state after the brain's decision of that tick).</summary>
    private readonly record struct Rec(
        AiState State,
        FighterInput Input,
        FighterState CpuState,
        MovePhase CpuPhase,
        int CpuFrame,
        double CpuX,
        double Gap,
        ContactKind CpuContact,
        PunchTarget? CpuTarget,
        CpuHit? Hit,
        FighterState PlayerState,
        ContactKind PlayerContact,
        double PlayerX,
        int Chain,
        string? Combo,
        int Draws,
        string? Plan);

    public static IEnumerable<object[]> PlanNames => Plans.Select(p => new object[] { p.Name });

    public static IEnumerable<object[]> PlansAndWalk =>
        Plans.SelectMany(p => new[] { new object[] { p.Name, false }, new object[] { p.Name, true } });

    // ---------------------------------------------------------------- helpers

    private static (FighterState Move, bool Body) Punch(string text)
    {
        var parts = text.Split(':');
        return (parts[0] == "jab" ? FighterState.Jab : FighterState.Cross, parts.Length > 1 && parts[1] == "body");
    }

    private static FighterInput PressOf(string text)
    {
        var (move, body) = Punch(text);
        return new FighterInput(JabPressed: move == FighterState.Jab, CrossPressed: move == FighterState.Cross, BodyHeld: body);
    }

    private static bool Pressed(FighterInput input) => input.JabPressed || input.CrossPressed;

    /// <summary>The shipped tuning where every think roll attacks and only the named plan can be chosen.</summary>
    private static AiTuning Only(string name) =>
        Ai with { AttackChance = 1, Plans = Ai.Plans.Where(p => p.Name == name).ToList() };

    private static Bout NewBout(AiTuning ai) => new(Moves, ai, Roster.PlayerX, Roster.OpponentX);

    private static PlanData ExpectedPlan(double r)
    {
        var target = r * Plans.Sum(p => p.Weight);
        var sum = 0.0;
        foreach (var plan in Plans)
        {
            sum += plan.Weight;
            if (target < sum)
            {
                return plan;
            }
        }

        return Plans[^1];
    }

    private static List<Rec> Run(Bout bout, int ticks, Func<int, Bout, FighterInput> script)
    {
        var list = new List<Rec>(ticks);
        for (var t = 0; t < ticks; t++)
        {
            bout.Tick(script(t, bout));
            list.Add(new Rec(
                bout.Brain.State,
                bout.CpuInput,
                bout.Cpu.State,
                bout.Cpu.Phase,
                bout.Cpu.PhaseFrame,
                bout.CpuX,
                bout.Gap,
                bout.Cpu.Contact,
                bout.Cpu.Target,
                bout.CpuHit,
                bout.Player.State,
                bout.Player.Contact,
                bout.Player.X,
                bout.Cpu.ChainLength,
                bout.Cpu.ComboName,
                bout.Brain.Random.Draws,
                bout.Brain.Plan?.Name));
        }

        return list;
    }

    private static FighterInput Standing(int tick, Bout bout) => default;

    private static IEnumerable<(int Start, int Length)> Runs(List<Rec> recs, AiState state)
    {
        for (var i = 0; i < recs.Count; i++)
        {
            if (recs[i].State == state && (i == 0 || recs[i - 1].State != state))
            {
                var n = 0;
                while (i + n < recs.Count && recs[i + n].State == state)
                {
                    n++;
                }

                yield return (i, n);
            }
        }
    }

    /// <summary>A deterministic player who walks, punches (head and body), guards and slips at random; one instance per run.</summary>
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

            var kind = Pick(15);
            _hold = 3 + Pick(24);
            _held = default;
            switch (kind)
            {
                case 0:
                case 1:
                case 2:
                    _held = new FighterInput(MoveAxis: 1);
                    return _held;
                case 3:
                case 4:
                    _held = new FighterInput(MoveAxis: -1);
                    return _held;
                case 5:
                case 6:
                    return Sim.Press(FighterState.Jab);
                case 7:
                    return Sim.Press(FighterState.Cross);
                case 8:
                    return Sim.Press(FighterState.Jab, body: true);
                case 9:
                    return Sim.Press(FighterState.Cross, body: true);
                case 10:
                    _held = new FighterInput(GuardHeld: true);
                    return _held;
                case 11:
                    return Sim.Press(FighterState.SlipLeft);
                case 12:
                    return Sim.Press(FighterState.SlipRight);
                default:
                    return default;
            }
        }
    }

    private static Func<int, Bout, FighterInput> Random(ulong seed)
    {
        var player = new RandomPlayer(seed);
        return (_, _) => player.Next();
    }

    // ---------------------------------------------------------------- AC13

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AC13_OneDrawOnEveryThinkTickCountedFromEnteringStalkNoneOtherwiseNoneInTheCooldownAndTellOnlyAfterAPassingNumber(bool walking)
    {
        var bout = NewBout(Ai);
        var script = walking ? Random(11) : Standing;
        var shadow = new AiRandom(Ai.RandomSeed);
        var prev = AiState.Wait;
        var stalkRun = -1;
        int? lastRecover = null;
        var draws = 0;
        var pendingTell = false;
        var thinkTicks = 0;
        var tells = 0;
        var perPlan = new HashSet<string>();
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            var wasPending = pendingTell;
            pendingTell = false;
            bout.Tick(script(tick, bout));
            var state = bout.Brain.State;
            var drew = bout.Brain.Random.Draws - draws;
            draws += drew;
            if (state == AiState.Recover && prev != AiState.Recover)
            {
                lastRecover = tick;
            }

            stalkRun = state == AiState.Stalk ? (prev == AiState.Stalk ? stalkRun + 1 : 0) : -1;
            var cooldownOver = lastRecover is null || tick - lastRecover >= Ai.CooldownFrames;
            var enteredTell = state == AiState.Tell && prev != AiState.Tell;
            var think = state == AiState.Stalk && stalkRun > 0 && stalkRun % Ai.ThinkIntervalFrames == 0 && cooldownOver;
            Assert.True(
                (think ? 1 : 0) + (enteredTell ? 1 : 0) == drew,
                $"tick {tick}: state {state}, stalkRun {stalkRun}, cooldownOver {cooldownOver}, enteredTell {enteredTell}: {drew} draw(s)");

            if (think)
            {
                thinkTicks++;
                pendingTell = shadow.Next() < Ai.AttackChance;
            }

            if (enteredTell)
            {
                tells++;
                Assert.True(wasPending, $"tick {tick}: a tell started without a passing number on the tick before");
                var plan = ExpectedPlan(shadow.Next());
                Assert.Equal(plan.Name, bout.Brain.Plan!.Name);
                perPlan.Add(plan.Name);
            }
            else if (wasPending && !walking)
            {
                Assert.Fail($"tick {tick}: the number passed on the tick before, the standing CPU did not enter Tell (state {state})");
            }

            prev = state;
        }

        Assert.True(thinkTicks > 40 && tells > 10, $"too little happened: {thinkTicks} think ticks, {tells} tells");
        _output.WriteLine($"walking={walking}: {thinkTicks} think ticks, {tells} tells, plans seen {string.Join(", ", perPlan.Order())}");
    }

    [Fact]
    public void AC13_AttackChanceZeroNeverAttacksInThreeMinutesStandingOrMoving()
    {
        var zero = Ai with { AttackChance = 0 };
        foreach (var moving in new[] { false, true })
        {
            var recs = Run(NewBout(zero), ThreeMinutes, moving ? Random(5) : Standing);
            Assert.DoesNotContain(recs, r => r.State is AiState.Tell or AiState.Attack);
            Assert.DoesNotContain(recs, r => Pressed(r.Input));
            Assert.DoesNotContain(recs, r => r.CpuState != FighterState.Idle);
            Assert.DoesNotContain(recs, r => r.Hit is not null);
        }
    }

    [Fact]
    public void AC13_AttackChanceOneEntersTellOnTheNextTickAfterEveryThinkTickOutsideTheCooldown()
    {
        var bout = NewBout(Ai with { AttackChance = 1 });
        var prev = AiState.Wait;
        var stalkRun = -1;
        int? lastRecover = null;
        var thinkPending = false;
        var thinks = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(default);
            var state = bout.Brain.State;
            if (thinkPending)
            {
                Assert.Equal(AiState.Tell, state);
                thinkPending = false;
            }

            if (state == AiState.Recover && prev != AiState.Recover)
            {
                lastRecover = tick;
            }

            stalkRun = state == AiState.Stalk ? (prev == AiState.Stalk ? stalkRun + 1 : 0) : -1;
            if (state == AiState.Stalk && stalkRun > 0 && stalkRun % Ai.ThinkIntervalFrames == 0 && (lastRecover is null || tick - lastRecover >= Ai.CooldownFrames))
            {
                thinkPending = true;
                thinks++;
            }

            prev = state;
        }

        Assert.True(thinks > 40, $"only {thinks} think ticks");
    }

    // ---------------------------------------------------------------- AC14

    [Theory]
    [MemberData(nameof(PlansAndWalk))]
    public void AC14_TheTellHoldsStillAndPressesNothingForExactlyTellFramesThenThePlansPunchesArePressedOneTickEachWithBodyHeldOnlyOnABodyPunch(string name, bool walkBack)
    {
        var plan = Plans.First(p => p.Name == name);
        var recs = Run(
            NewBout(Only(name)),
            ThreeMinutes,
            (_, b) => walkBack && b.Brain.State is AiState.Tell or AiState.Attack ? new FighterInput(MoveAxis: -1) : default);

        var tells = Runs(recs, AiState.Tell).Where(r => r.Start + r.Length < recs.Count).ToList();
        Assert.True(tells.Count > 10, $"only {tells.Count} tells");
        foreach (var (start, length) in tells)
        {
            Assert.Equal(Ai.TellFrames, length);
            for (var i = start; i < start + length; i++)
            {
                Assert.Equal(default, recs[i].Input);
                Assert.Equal(FighterState.Idle, recs[i].CpuState);
                Assert.Equal(recs[start].CpuX, recs[i].CpuX);
            }

            Assert.Equal(AiState.Attack, recs[start + length].State);
            Assert.Equal(PressOf(plan.Punches[0]), recs[start + length].Input);
            Assert.Equal(Punch(plan.Punches[0]).Move, recs[start + length].CpuState);
            Assert.Equal(Punch(plan.Punches[0]).Body ? PunchTarget.Body : PunchTarget.Head, recs[start + length].CpuTarget);
        }

        // Every press of the whole run: in plan order, one tick long, BodyHeld only together with a press.
        var presses = recs.Where(r => Pressed(r.Input)).Select(r => r.Input).ToList();
        for (var k = 0; k < presses.Count; k++)
        {
            Assert.Equal(PressOf(plan.Punches[k % plan.Punches.Length]), presses[k]);
        }

        for (var i = 0; i < recs.Count; i++)
        {
            Assert.False(recs[i].Input.BodyHeld && !Pressed(recs[i].Input), $"tick {i}: BodyHeld without a press");
            Assert.False(i > 0 && Pressed(recs[i].Input) && Pressed(recs[i - 1].Input), $"tick {i}: a key held for two ticks");
            Assert.False(i > 0 && recs[i].Input.BodyHeld && recs[i - 1].Input.BodyHeld, $"tick {i}: BodyHeld for two ticks");
        }

        // The CPU stood where it was from the start of the tell to the end of the plan, even when the player walked away.
        foreach (var (start, _) in tells)
        {
            var end = start;
            while (end < recs.Count && recs[end].State is AiState.Tell or AiState.Attack)
            {
                Assert.Equal(0, recs[end].Input.MoveAxis);
                Assert.Equal(recs[start].CpuX, recs[end].CpuX);
                end++;
            }
        }
    }

    [Fact]
    public void AC14_TenThousandPlansChosenByTheRealBrainGiveEachPlanItsShareOfTheWeightWithinTwoPercent()
    {
        var bout = NewBout(Ai with { AttackChance = 1 });
        var counts = Plans.ToDictionary(p => p.Name, _ => 0);
        var prev = AiState.Wait;
        var total = 0;
        for (var tick = 0; total < 10000 && tick < 3_000_000; tick++)
        {
            bout.Tick(default);
            if (bout.Brain.State == AiState.Tell && prev != AiState.Tell)
            {
                counts[bout.Brain.Plan!.Name]++;
                total++;
            }

            prev = bout.Brain.State;
        }

        Assert.Equal(10000, total);
        var sumWeights = Plans.Sum(p => p.Weight);
        foreach (var plan in Plans)
        {
            var share = counts[plan.Name] / 10000.0;
            _output.WriteLine($"{plan.Name}: share {share:0.0000}, weight share {plan.Weight / sumWeights:0.0000}");
            Assert.InRange(share, (plan.Weight / sumWeights) - 0.02, (plan.Weight / sumWeights) + 0.02);
        }
    }

    // ---------------------------------------------------------------- AC15

    [Theory]
    [MemberData(nameof(PlansAndWalk))]
    public void AC15_ThePlanIsThrownByTheSameRulesAsAPlayerAndTheSecondPunchIsANamedFollowUpOnTheFirstRecoveryTickPlusTheDelay(string name, bool walkBack)
    {
        var plan = Plans.First(p => p.Name == name);
        var bout = NewBout(Only(name));
        var reference = new PlayerFighter(Moves, -Roster.OpponentX, -Roster.PlayerX);
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(walkBack && bout.Brain.State is AiState.Tell or AiState.Attack ? new FighterInput(MoveAxis: -1) : default);
            reference.Tick(bout.CpuInput, -bout.Player.X);
            Assert.Equal(
                (reference.State, reference.Phase, reference.PhaseFrame, reference.Target, reference.ChainLength, reference.ComboName, reference.Contact, reference.X),
                (bout.Cpu.State, bout.Cpu.Phase, bout.Cpu.PhaseFrame, bout.Cpu.Target, bout.Cpu.ChainLength, bout.Cpu.ComboName, bout.Cpu.Contact, bout.Cpu.X));
        }

        var recs = Run(NewBout(Only(name)), ThreeMinutes, (_, b) => walkBack && b.Brain.State is AiState.Tell or AiState.Attack ? new FighterInput(MoveAxis: -1) : default);
        var first = Punch(plan.Punches[0]);
        var firstDef = Moves.Get(first.Move);
        var thrown = 0;
        for (var p1 = 1; p1 < recs.Count - 80; p1++)
        {
            if (!(Pressed(recs[p1].Input) && recs[p1].State == AiState.Attack && recs[p1].CpuState == first.Move && recs[p1 - 1].CpuState == FighterState.Idle))
            {
                continue;
            }

            thrown++;
            Assert.Equal(1, recs[p1].CpuFrame);
            Assert.Equal(1, recs[p1].Chain);
            var firstRecovery = p1 + firstDef.StartupFrames + firstDef.ActiveFrames;
            Assert.Equal(MovePhase.Recovery, recs[firstRecovery].CpuPhase);
            Assert.Equal(1, recs[firstRecovery].CpuFrame);
            if (plan.Punches.Length == 1)
            {
                Assert.All(recs.Skip(p1).Take(first.Move == FighterState.Jab ? 14 : 20), r => Assert.Null(r.Combo));
                Assert.Equal(FighterState.Idle, recs[p1 + firstDef.TotalFrames].CpuState);
                continue;
            }

            var second = Punch(plan.Punches[1]);
            var secondStart = firstRecovery + Ai.FollowUpDelayFrames;
            Assert.Equal(second.Move, recs[secondStart].CpuState);
            Assert.NotEqual(second.Move, recs[secondStart - 1].CpuState);
            Assert.Equal(1 + Moves.FlowSkipFrames, recs[secondStart].CpuFrame);
            Assert.Equal(2, recs[secondStart].Chain);
            Assert.Equal(PressOf(plan.Punches[1]), recs[secondStart].Input);
            Assert.Equal(second.Body ? PunchTarget.Body : PunchTarget.Head, recs[secondStart].CpuTarget);

            var firstActive = secondStart;
            while (recs[firstActive].CpuPhase != MovePhase.Active)
            {
                Assert.Null(recs[firstActive].Combo);
                firstActive++;
            }

            Assert.Equal(1, recs[firstActive].CpuFrame);
            Assert.Equal(plan.Name, recs[firstActive].Combo);
        }

        Assert.True(thrown > 10, $"only {thrown} plans thrown");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    public void AC15_TheFollowUpDelayFromZeroToSixMovesTheSecondPunchExactlyThatManyTicksAfterTheFirstRecoveryTick(int delay)
    {
        var recs = Run(NewBout(Only("One-Two") with { FollowUpDelayFrames = delay }), 1200, Standing);
        var jab = Moves.Get(FighterState.Jab);
        var checkedPlans = 0;
        for (var p1 = 1; p1 < recs.Count - 80; p1++)
        {
            if (Pressed(recs[p1].Input) && recs[p1].CpuState == FighterState.Jab && recs[p1 - 1].CpuState == FighterState.Idle)
            {
                var start = p1 + jab.StartupFrames + jab.ActiveFrames + delay;
                Assert.Equal(FighterState.Cross, recs[start].CpuState);
                Assert.Equal(FighterState.Jab, recs[start - 1].CpuState);
                Assert.Equal(1 + Moves.FlowSkipFrames, recs[start].CpuFrame);
                Assert.Equal(2, recs[start].Chain);
                checkedPlans++;
            }
        }

        Assert.True(checkedPlans > 2);
    }

    // ---------------------------------------------------------------- AC16

    [Fact]
    public void AC16_AnyCpuPunchReportsContactExactlyWhenTheRootGapOnItsFirstActiveTickIsWithinItsReachAndNeverOtherwise()
    {
        var hits = 0;
        var misses = 0;
        var kindsSeen = new HashSet<(ContactKind, PunchTarget)>();
        foreach (var plan in Plans)
        {
            for (var walk = 0; walk <= 40; walk += 2)
            {
                var started = -1;
                var steps = walk;
                var recs = Run(
                    NewBout(Only(plan.Name)),
                    420,
                    (t, b) =>
                    {
                        // The player steps back for `walk` ticks, starting on the first tick after the tell began.
                        if (started < 0 && b.Brain.State == AiState.Tell)
                        {
                            started = t;
                        }

                        return started >= 0 && t - started < steps ? new FighterInput(MoveAxis: -1) : default;
                    });

                for (var i = 1; i < recs.Count; i++)
                {
                    var r = recs[i];
                    var firstActive = MoveSet.IsPunch(r.CpuState) && r.CpuPhase == MovePhase.Active && r.CpuFrame == 1;
                    if (!firstActive)
                    {
                        Assert.Equal(ContactKind.None, r.CpuContact);
                        Assert.Null(r.Hit);
                        continue;
                    }

                    var reach = Moves.Get(r.CpuState).ReachM;
                    if (r.Gap <= reach + Eps)
                    {
                        hits++;
                        Assert.NotEqual(ContactKind.None, r.CpuContact);
                        Assert.Equal(r.CpuState == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, r.CpuContact);
                        Assert.Equal(new CpuHit(r.CpuContact, r.CpuTarget!.Value), r.Hit);
                        kindsSeen.Add((r.CpuContact, r.CpuTarget.Value));
                    }
                    else
                    {
                        misses++;
                        Assert.Equal(ContactKind.None, r.CpuContact);
                        Assert.Null(r.Hit);
                    }
                }
            }
        }

        _output.WriteLine($"{hits} CPU punches in reach, {misses} out of reach");
        Assert.True(hits > 20 && misses > 20, $"coverage: {hits} hits, {misses} misses");
        Assert.Contains((ContactKind.Jab, PunchTarget.Head), kindsSeen);
        Assert.Contains((ContactKind.Jab, PunchTarget.Body), kindsSeen);
        Assert.Contains((ContactKind.Cross, PunchTarget.Head), kindsSeen);
    }

    [Theory]
    [MemberData(nameof(PlanNames))]
    public void AC16_TheCpuHitsReportedForAStandingPlayerAreExactlyThePlansPunchesInOrder(string name)
    {
        var plan = Plans.First(p => p.Name == name);
        var recs = Run(NewBout(Only(name)), ThreeMinutes, Standing);
        var hits = recs.Where(r => r.Hit is not null).Select(r => r.Hit!.Value).ToList();
        Assert.True(hits.Count >= plan.Punches.Length * 10);
        for (var k = 0; k < hits.Count; k++)
        {
            var (move, body) = Punch(plan.Punches[k % plan.Punches.Length]);
            Assert.Equal(new CpuHit(move == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, body ? PunchTarget.Body : PunchTarget.Head), hits[k]);
        }
    }

    // ---------------------------------------------------------------- AC17

    [Fact]
    public void AC17_TheBrainRecoversOnTheTickAfterThePlanEndsBacksOffForBackOffFramesAtWalkSpeedThenApproachesAgainAndStalksAtTheEngageGap()
    {
        var recs = Run(NewBout(Ai with { AttackChance = 1 }), ThreeMinutes, Standing);
        var runs = Runs(recs, AiState.Recover).Where(r => r.Start + r.Length + 60 < recs.Count).ToList();
        Assert.True(runs.Count > 20);
        foreach (var (r, length) in runs)
        {
            // The plan ended: the fighter is free on tick r - 1 and was in a punch on tick r - 2; the brain was still attacking on r - 1.
            Assert.Equal(AiState.Attack, recs[r - 1].State);
            Assert.Equal(FighterState.Idle, recs[r - 1].CpuState);
            Assert.True(MoveSet.IsPunch(recs[r - 2].CpuState));

            Assert.Equal(Ai.BackOffFrames, length);
            for (var i = r; i < r + length; i++)
            {
                Assert.Equal(-1, recs[i].Input.MoveAxis);
                Assert.Equal(recs[i - 1].CpuX + Step, recs[i].CpuX, 9);
                Assert.False(Pressed(recs[i].Input));
            }

            // Then it approaches again (the gap is now above the engage gap) until the gap is at or below it, then it stops.
            var after = r + length;
            Assert.True(recs[after - 1].Gap > Ai.EngageGapM);
            var j = after;
            while (recs[j].State == AiState.Approach)
            {
                Assert.Equal(1, recs[j].Input.MoveAxis);
                Assert.Equal(recs[j - 1].CpuX - Step, recs[j].CpuX, 9);
                j++;
            }

            Assert.Equal(AiState.Stalk, recs[j].State);
            Assert.True(recs[j].Gap <= Ai.EngageGapM + Eps);
            Assert.Equal(0, recs[j].Input.MoveAxis);
        }
    }

    [Fact]
    public void AC17_AFrozenBackOffTickMovesNothingButStillCountsAndTheRunStaysBackOffFramesLong()
    {
        var recs = Run(
            NewBout(Ai with { AttackChance = 1 }),
            ThreeMinutes,
            (_, b) => b.Brain.State == AiState.Recover && b.Player.State == FighterState.Idle ? Sim.Press(FighterState.Jab) : default);
        var frozen = 0;
        var free = 0;
        foreach (var (start, length) in Runs(recs, AiState.Recover).Where(r => r.Start + r.Length < recs.Count))
        {
            Assert.Equal(Ai.BackOffFrames, length);
            for (var i = start; i < start + length; i++)
            {
                var punching = MoveSet.IsPunch(recs[i].PlayerState);
                Assert.Equal(punching ? 0 : -1, recs[i].Input.MoveAxis);
                Assert.Equal(punching ? recs[i - 1].CpuX : recs[i - 1].CpuX + Step, recs[i].CpuX, 9);
                frozen += punching ? 1 : 0;
                free += punching ? 0 : 1;
            }
        }

        Assert.True(frozen > 10 && free > 10, $"coverage: {frozen} frozen, {free} free back-off ticks");
    }

    [Fact]
    public void AC17_TheBackOffStopsAtTheCpusBoundButStillRunsForBackOffFrames()
    {
        var opponent = -Moves.MinX - 0.05;
        var bout = new Bout(Moves, Ai with { AttackChance = 1 }, opponent - 1.0, opponent);
        var recs = Run(bout, 1500, Standing);
        Assert.All(recs, r => Assert.True(r.CpuX <= -Moves.MinX + Eps));
        Assert.Equal(-Moves.MinX, recs.Max(r => r.CpuX), 9);
        var atWall = 0;
        foreach (var (start, length) in Runs(recs, AiState.Recover).Where(r => r.Start + r.Length < recs.Count))
        {
            Assert.Equal(Ai.BackOffFrames, length);
            for (var i = start; i < start + length; i++)
            {
                Assert.Equal(-1, recs[i].Input.MoveAxis);
                atWall += Math.Abs(recs[i].CpuX + Moves.MinX) < Eps ? 1 : 0;
            }
        }

        Assert.True(atWall > 10, $"only {atWall} back-off ticks at the wall");
    }

    [Theory]
    [InlineData("standing", 0, true)]
    [InlineData("standing", 0, false)]
    [InlineData("random", 1, true)]
    [InlineData("random", 2, true)]
    [InlineData("random", 3, false)]
    [InlineData("random", 4, false)]
    public void AC17_NoTellStartsWithinCooldownFramesOfAnyRecoverEntryAndNoTwoPlansStartCloserThanCooldownPlusTell(string who, int seed, bool alwaysAttack)
    {
        var ai = alwaysAttack ? Ai with { AttackChance = 1 } : Ai;
        var recs = Run(NewBout(ai), ThreeMinutes, who == "standing" ? Standing : Random((ulong)seed));
        var recovers = Runs(recs, AiState.Recover).Select(r => r.Start).ToList();
        var tells = Runs(recs, AiState.Tell).Select(r => r.Start).ToList();
        foreach (var r in recovers)
        {
            var next = tells.Where(t => t > r).Cast<int?>().FirstOrDefault();
            Assert.True(next is null || next >= r + Ai.CooldownFrames, $"a tell started {next - r} ticks after a Recover entry");
        }

        var presses = Enumerable.Range(0, recs.Count).Where(i => Pressed(recs[i].Input) && recs[i].State == AiState.Attack && recs[i].CpuState is FighterState.Jab or FighterState.Cross && recs[i - 1].CpuState == FighterState.Idle).ToList();
        var gaps = presses.Zip(presses.Skip(1), (a, b) => b - a).ToList();
        Assert.True(gaps.Count > 5);
        Assert.True(gaps.Min() >= Ai.CooldownFrames + Ai.TellFrames, $"two plans only {gaps.Min()} ticks apart");
    }

    [Fact]
    public void AC17_MeasuredPlanCadenceAgainstAPlayerWhoStandsInRange_PrintedForTheReport()
    {
        double Average(AiTuning ai, int ticks)
        {
            var recs = Run(NewBout(ai), ticks, Standing);
            var starts = Runs(recs, AiState.Tell).Select(r => r.Start).ToList();
            var gaps = starts.Zip(starts.Skip(1), (a, b) => b - a).ToList();
            return gaps.Average() / Moves.TickRate;
        }

        var shipped = Average(Ai, ThreeMinutes);
        var seeds = Enumerable.Range(1, 20).Select(s => Average(Ai with { RandomSeed = s }, ThreeMinutes)).ToList();
        _output.WriteLine($"CADENCE shipped seed {Ai.RandomSeed}: {shipped:0.000} s start to start (3 min, standing player); 20 other seeds: mean {seeds.Average():0.000} s, min {seeds.Min():0.000}, max {seeds.Max():0.000}");
        foreach (var chance in new[] { 0.3, 0.25, 0.2, 0.15 })
        {
            var mean = Enumerable.Range(1, 10).Select(s => Average(Ai with { RandomSeed = s, AttackChance = chance }, ThreeMinutes)).Average();
            _output.WriteLine($"CADENCE what-if attackChance {chance}: mean {mean:0.000} s over 10 seeds (information for the designer; data not changed)");
        }

        var punchesPerPlan = Plans.Sum(p => p.Weight * p.Punches.Length) / Plans.Sum(p => p.Weight);
        _output.WriteLine($"CADENCE punches per plan {punchesPerPlan:0.00}; plans per minute {60 / shipped:0.0}; punches per minute {60 / shipped * punchesPerPlan:0.0}");
        Assert.True(shipped > 0 && seeds.Average() > 0);
    }

    // ---------------------------------------------------------------- AC18

    private static void VerifyLandings(List<Rec> recs, Dictionary<AiState, int> coverage)
    {
        for (var i = 0; i + 1 < recs.Count; i++)
        {
            if (recs[i].PlayerContact == ContactKind.None)
            {
                continue;
            }

            var s = recs[i].State;
            coverage[s] = coverage.GetValueOrDefault(s) + 1;
            switch (s)
            {
                case AiState.Approach:
                case AiState.Stalk:
                case AiState.Tell:
                    Assert.True(recs[i + 1].State == AiState.Recover, $"tick {i}: a player punch landed in {s}, the brain is in {recs[i + 1].State} on the next tick");
                    Assert.False(Pressed(recs[i + 1].Input));
                    if (s == AiState.Tell)
                    {
                        for (var j = i + 1; j < recs.Count && recs[j].State != AiState.Tell; j++)
                        {
                            Assert.False(Pressed(recs[j].Input), $"tick {j}: a cancelled tell still threw a punch");
                            Assert.Equal(FighterState.Idle, recs[j].CpuState);
                            Assert.NotEqual(AiState.Attack, recs[j].State);
                        }
                    }

                    break;
                case AiState.Attack:
                    // On the tick the plan's last punch ended (fighter Idle) the brain moves to Recover on its own; any earlier tick changes nothing.
                    if (recs[i].CpuState != FighterState.Idle)
                    {
                        Assert.Equal(AiState.Attack, recs[i + 1].State);
                    }

                    break;
                default:
                    break;
            }
        }

        foreach (var (start, length) in Runs(recs, AiState.Recover).Where(r => r.Start + r.Length < recs.Count))
        {
            Assert.Equal(Ai.BackOffFrames, length);
        }
    }

    [Fact]
    public void AC18_ALandedPlayerPunchMovesApproachStalkAndTellToRecoverOnTheNextTickAndChangesNothingInAttackOrRecover_ForEveryPunchTimeAgainstTheTell()
    {
        var coverage = new Dictionary<AiState, int>();
        var baseline = Run(NewBout(Only("One-Two")), 200, Standing);
        var tellStart = Runs(baseline, AiState.Tell).First().Start;
        var tellFirstPress = tellStart + Ai.TellFrames;
        for (var k = -30; k <= 60; k++)
        {
            var pressTick = tellStart + k;
            var recs = Run(
                NewBout(Only("One-Two")),
                400,
                (t, b) => t == pressTick ? Sim.Press(FighterState.Jab) : default);
            VerifyLandings(recs, coverage);

            // An Attack that was hit goes on: the second punch of the One-Two is still thrown.
            for (var i = 0; i + 1 < recs.Count; i++)
            {
                if (recs[i].PlayerContact != ContactKind.None && recs[i].State == AiState.Attack)
                {
                    var cycleStart = i;
                    while (recs[cycleStart].State == AiState.Attack)
                    {
                        cycleStart--;
                    }

                    var presses = 0;
                    for (var j = cycleStart + 1; j < recs.Count && recs[j].State == AiState.Attack; j++)
                    {
                        presses += Pressed(recs[j].Input) ? 1 : 0;
                    }

                    Assert.Equal(2, presses);
                }
            }
        }

        _output.WriteLine("landed player punches by brain state: " + string.Join(", ", coverage.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}")));
        Assert.True(tellFirstPress > 0);
        Assert.True(coverage.GetValueOrDefault(AiState.Tell) > 3, "no landed punch during a tell");
        Assert.True(coverage.GetValueOrDefault(AiState.Attack) > 3, "no landed punch during an attack");
        Assert.True(coverage.GetValueOrDefault(AiState.Stalk) > 3, "no landed punch during a stalk");
    }

    [Fact]
    public void AC18_TheSameRuleHoldsForRandomPlayersOverThreeMinutesIncludingApproachAndRecover()
    {
        var coverage = new Dictionary<AiState, int>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            VerifyLandings(Run(NewBout(Ai), ThreeMinutes, Random(seed)), coverage);
            VerifyLandings(Run(NewBout(Ai with { AttackChance = 1 }), ThreeMinutes, Random(seed + 100)), coverage);
        }

        _output.WriteLine("landed player punches by brain state: " + string.Join(", ", coverage.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}")));
        foreach (var state in new[] { AiState.Approach, AiState.Stalk, AiState.Tell, AiState.Attack, AiState.Recover })
        {
            Assert.True(coverage.GetValueOrDefault(state) > 0, $"no landed player punch while the brain was in {state}");
        }
    }

    [Fact]
    public void AC18_APlayerPunchLandedDuringWaitDoesNotSendTheBrainToRecover()
    {
        var brain = new AiBrain(Ai);
        var tick = 0;
        for (; tick < 10; tick++)
        {
            brain.Decide(new AiView(3.0, FighterState.Idle, MovePhase.None, 0, FighterState.Idle, MovePhase.None, 0, null, tick + 1, tick == 5));
        }

        Assert.Equal(AiState.Wait, brain.State);
    }

    // ---------------------------------------------------------------- AC19, AC5, AC7 with an attacking CPU

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AC19_TheCpuNeverGuardsSlipsOrHooksPressesOnlyInAttackOnAFreeOrFollowUpTickNeverHoldsAKeyAndTheBoutRulesStillHold(int seed)
    {
        var ai = seed % 2 == 0 ? Ai : Ai with { AttackChance = 1 };
        var recs = Run(NewBout(ai), ThreeMinutes, seed == 0 ? Standing : Random((ulong)seed));
        var presses = 0;
        for (var i = 1; i < recs.Count; i++)
        {
            var r = recs[i];
            var input = r.Input;
            Assert.False(input.GuardHeld || input.SlipLeftPressed || input.SlipRightPressed, $"tick {i}: guard or slip");
            Assert.False(input.LeadHookPressed || input.RearHookPressed || input.LeadUppercutPressed || input.RearUppercutPressed);
            Assert.False(input.BodyHeld && !Pressed(input));
            if (Pressed(input))
            {
                presses++;
                Assert.Equal(AiState.Attack, r.State);
                Assert.False(input.JabPressed && input.CrossPressed);
                Assert.False(Pressed(recs[i - 1].Input), $"tick {i}: a key held two ticks");
                var before = recs[i - 1];
                var free = before.CpuState == FighterState.Idle;
                var followUp = MoveSet.IsPunch(before.CpuState) && before.CpuPhase == MovePhase.Recovery && before.CpuFrame == Ai.FollowUpDelayFrames;
                Assert.True(free || followUp, $"tick {i}: pressed while the fighter was {before.CpuState}/{before.CpuPhase}/{before.CpuFrame}");
            }

            // AC5 and AC7 with attacks and back-offs.
            Assert.True(r.Gap >= Moves.MinSeparationM - Eps, $"tick {i}: gap {r.Gap}");
            Assert.True(r.CpuX <= -Moves.MinX + Eps);
            Assert.True(r.PlayerX >= Moves.MinX - Eps);
            if (MoveSet.IsPunch(r.PlayerState))
            {
                Assert.Equal(0, input.MoveAxis);
                Assert.Equal(recs[i - 1].CpuX, r.CpuX);
                if (MoveSet.IsPunch(recs[i - 1].PlayerState))
                {
                    Assert.Equal(recs[i - 1].Gap, r.Gap, 9);
                }
            }
        }

        Assert.True(seed == 0 || presses > 10, "the CPU never attacked");
    }

    // ---------------------------------------------------------------- AC3

    [Fact]
    public void AC3_TwoThreeMinuteRunsWithTheSameSeedAreIdenticalTickForTickIncludingThePlansChosenAndADifferentSeedChoosesDifferently()
    {
        List<(string?, AiState, FighterInput, FighterState, MovePhase, int, double, int)> Trace(AiTuning ai)
        {
            return Run(NewBout(ai), ThreeMinutes, Random(77))
                .Select(r => (r.Plan, r.State, r.Input, r.CpuState, r.CpuPhase, r.CpuFrame, r.CpuX, r.Draws))
                .ToList();
        }

        var a = Trace(Ai);
        var b = Trace(Ai);
        Assert.Equal(a, b);
        var names = a.Select(t => t.Item1).Distinct().ToList();
        Assert.True(names.Count >= 4, $"only {names.Count} distinct plans in three minutes");

        var other = Trace(Ai with { RandomSeed = Ai.RandomSeed + 1 });
        Assert.NotEqual(a, other);
    }

    [Fact]
    public void AC3_AFreshBoutHasAFreshBrainWithTheSameSeedAndNoDrawsYet()
    {
        var bout = NewBout(Ai);
        Assert.Equal(AiState.Wait, bout.Brain.State);
        Assert.Equal(0, bout.Brain.Random.Draws);
        Assert.Equal(-Roster.OpponentX, bout.Cpu.X);
        Assert.Null(bout.Brain.Plan);
        Assert.Null(bout.CpuHit);
    }

    // ---------------------------------------------------------------- AC9, AC10 (Core), AC6 with the shipped chance

    [Fact]
    public void AC9_AttackingCpuStillCostsExactlyOneRangeQueryPerTickHasNoHeadReachAndTheBrainHoldsNoFightersOrDelegates()
    {
        var calls = 0;
        var bout = new Bout(Moves, Ai, Roster.PlayerX, Roster.OpponentX, (player, cpu) =>
        {
            calls++;
            return cpu - player;
        });
        var player = new RandomPlayer(9);
        var presses = 0;
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            bout.Tick(player.Next());
            presses += Pressed(bout.CpuInput) ? 1 : 0;
        }

        Assert.Equal(ThreeMinutes, calls);
        Assert.True(presses > 10);
        Assert.Null(bout.Cpu.HeadReach);

        var banned = new[] { "PlayerFighter", "PunchContact", "BodySurface" };
        foreach (var type in new[] { typeof(AiBrain), typeof(AiRandom), typeof(AiView), typeof(AiTuning), typeof(AiPlan) })
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                Assert.DoesNotContain(field.FieldType.Name, banned);
                Assert.False(typeof(Delegate).IsAssignableFrom(field.FieldType), $"{type.Name}.{field.Name} is a delegate");
            }
        }

        foreach (var ctor in typeof(AiBrain).GetConstructors())
        {
            Assert.All(ctor.GetParameters(), p => Assert.True(p.ParameterType == typeof(AiTuning) || p.ParameterType.IsPrimitive, p.ParameterType.Name));
        }
    }

    [Fact]
    public void AC10_ThreeMinutesOfTheWholeBoutWithAnAttackingCpuRunInsideTheCoreBudget()
    {
        var inputs = new List<FighterInput>();
        var player = new RandomPlayer(21);
        for (var tick = 0; tick < ThreeMinutes; tick++)
        {
            inputs.Add(player.Next());
        }

        var warm = NewBout(Ai);
        foreach (var input in inputs.Take(2000))
        {
            warm.Tick(input);
        }

        var bout = NewBout(Ai);
        var watch = Stopwatch.StartNew();
        foreach (var input in inputs)
        {
            bout.Tick(input);
        }

        watch.Stop();
        _output.WriteLine($"10800 bout ticks with an attacking CPU: {watch.Elapsed.TotalMilliseconds:0.00} ms (budget {Ai.CoreBudgetMs} ms)");
        Assert.True(watch.Elapsed.TotalMilliseconds < Ai.CoreBudgetMs);
    }

    [Fact]
    public void AC6_WithTheShippedAttackChanceTheCpuStillWaitsWalksInAtWalkSpeedAndStopsAtTheEngageGap()
    {
        var recs = Run(NewBout(Ai), 400, Standing);
        for (var i = 0; i < Ai.StartDelayFrames; i++)
        {
            Assert.Equal(0, recs[i].Input.MoveAxis);
            Assert.Equal(AiState.Wait, recs[i].State);
            Assert.Equal(Roster.OpponentX, recs[i].CpuX, 9);
        }

        var i2 = Ai.StartDelayFrames;
        while (recs[i2].Gap > Ai.EngageGapM + Eps)
        {
            Assert.Equal(1, recs[i2].Input.MoveAxis);
            Assert.Equal(recs[i2 - 1].CpuX - Step, recs[i2].CpuX, 9);
            i2++;
        }

        Assert.Equal(AiState.Stalk, recs[i2].State);
        Assert.Equal(0, recs[i2].Input.MoveAxis);
        Assert.DoesNotContain(recs.Take(i2 + 1), r => Pressed(r.Input));
    }

    // ---------------------------------------------------------------- AC20 (Core part)

    [Fact]
    public void AC20_ACpuPunchNeverChangesThePlayersFighter_NoHitstun_SoItEqualsALoneFighterFedTheSameInputsAndCpuPositions()
    {
        foreach (var seed in new ulong[] { 3, 4, 5 })
        {
            var bout = NewBout(Ai with { AttackChance = 1 });
            var reference = new PlayerFighter(Moves, Roster.PlayerX, Roster.OpponentX);
            var player = new RandomPlayer(seed);
            var cpuX = Roster.OpponentX;
            var hits = 0;
            for (var tick = 0; tick < ThreeMinutes; tick++)
            {
                var input = player.Next();
                reference.Tick(input, cpuX);
                bout.Tick(input);
                cpuX = bout.CpuX;
                Assert.Equal(
                    (reference.State, reference.Phase, reference.PhaseFrame, reference.X, reference.Contact, reference.ChainLength),
                    (bout.Player.State, bout.Player.Phase, bout.Player.PhaseFrame, bout.Player.X, bout.Player.Contact, bout.Player.ChainLength));
                hits += bout.CpuHit is null ? 0 : 1;
            }

            Assert.True(hits > 10, $"seed {seed}: only {hits} CPU hits");
        }
    }

    [Theory]
    [InlineData(ContactKind.Jab, "Hit by CPU: Jab")]
    [InlineData(ContactKind.Cross, "Hit by CPU: Cross")]
    public void AC20_TheHitTakenTextReadsHitByCpuForExactlyContactTextFramesAndANewerOneReplacesItAndRestartsTheCount(ContactKind kind, string text)
    {
        var banner = new ContactBanner(Moves.ContactTextFrames);
        banner.ShowHitTaken(kind);
        for (var tick = 1; tick < Moves.ContactTextFrames; tick++)
        {
            Assert.True(banner.IsVisible);
            Assert.Equal(text, banner.Text);
            banner.Tick();
        }

        Assert.True(banner.IsVisible);
        banner.Tick();
        Assert.False(banner.IsVisible);
        Assert.Equal(string.Empty, banner.Text);

        banner.ShowHitTaken(ContactKind.Jab);
        for (var i = 0; i < 30; i++)
        {
            banner.Tick();
        }

        banner.ShowHitTaken(kind);
        Assert.Equal(text, banner.Text);
        for (var tick = 1; tick < Moves.ContactTextFrames; tick++)
        {
            Assert.True(banner.IsVisible);
            banner.Tick();
        }

        Assert.True(banner.IsVisible);
        banner.Tick();
        Assert.False(banner.IsVisible);

        banner.ShowHitTaken(ContactKind.None);
        Assert.False(banner.IsVisible);

        var contact = new ContactBanner(Moves.ContactTextFrames);
        contact.Show(kind);
        Assert.StartsWith("Contact: ", contact.Text);
    }

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void AC20_TheReactionTheAdapterRegistersMovesTheStruckPartAwayFromTheCpuAndReturnsToExactlyZero(Stance cpuStance)
    {
        var tuning = TestData.HitReaction().Reaction;
        foreach (var move in new[] { FighterState.Jab, FighterState.Cross })
        {
            foreach (var part in new[] { StruckPart.Head, StruckPart.Torso })
            {
                var reaction = new HitReaction(tuning);
                reaction.Register(move == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, part, StanceRules.PunchSide(move, cpuStance), -1);
                var peak = default(ReactionPose);
                var steps = 0;
                while (reaction.IsActive && steps < 500)
                {
                    var pose = reaction.Step();
                    steps++;
                    Assert.Equal(-1, pose.AwayX);
                    peak = new ReactionPose(
                        Math.Max(peak.HeadPitchDeg, pose.HeadPitchDeg),
                        Math.Abs(pose.HeadYawDeg) > Math.Abs(peak.HeadYawDeg) ? pose.HeadYawDeg : peak.HeadYawDeg,
                        Math.Max(peak.TorsoPitchDeg, pose.TorsoPitchDeg),
                        Math.Max(peak.RockBackH, pose.RockBackH),
                        pose.AwayX);
                }

                Assert.True(steps < 500);
                Assert.True(peak.HeadPitchDeg > 0 && peak.TorsoPitchDeg > 0 && peak.RockBackH > 0, $"{move}/{part}: no reaction");
                var last = reaction.Step();
                Assert.Equal(0, last.HeadPitchDeg, 4);
                Assert.Equal(0, last.HeadYawDeg, 4);
                Assert.Equal(0, last.TorsoPitchDeg, 4);
                Assert.Equal(0, last.RockBackH, 4);
            }
        }

        Assert.Equal(cpuStance == Stance.Orthodox ? BodySide.Left : BodySide.Right, StanceRules.PunchSide(FighterState.Jab, cpuStance));
        Assert.Equal(cpuStance == Stance.Orthodox ? BodySide.Right : BodySide.Left, StanceRules.PunchSide(FighterState.Cross, cpuStance));
    }

    [Fact]
    public void AC20_TheHeadTurnsOppositeWaysForTheJabAndTheCrossAndMirroredInTheOtherStance()
    {
        var tuning = TestData.HitReaction().Reaction;
        double Yaw(FighterState move, Stance stance)
        {
            var reaction = new HitReaction(tuning);
            reaction.Register(move == FighterState.Jab ? ContactKind.Jab : ContactKind.Cross, StruckPart.Head, StanceRules.PunchSide(move, stance), -1);
            var peak = 0.0;
            while (reaction.IsActive)
            {
                var yaw = reaction.Step().HeadYawDeg;
                peak = Math.Abs(yaw) > Math.Abs(peak) ? yaw : peak;
            }

            return peak;
        }

        var jabOrthodox = Yaw(FighterState.Jab, Stance.Orthodox);
        Assert.NotEqual(0, jabOrthodox);
        Assert.True(jabOrthodox * Yaw(FighterState.Cross, Stance.Orthodox) < 0);
        Assert.True(jabOrthodox * Yaw(FighterState.Jab, Stance.Southpaw) < 0);
        Assert.True(jabOrthodox * Yaw(FighterState.Cross, Stance.Southpaw) > 0);
    }
}
