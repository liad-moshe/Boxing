using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA (issue #27, step 3, uppercuts): an independent re-implementation of the spec's Part S, Part C (C1 hand rule, C3, C4, C5) and C7 for all six punches and both
/// slips, written from docs/specs/punch-variety-and-pace.md and NOT from PlayerFighter or the developer's tests. Every number (frame counts, reaches, buffer, reset,
/// skip, cap, the C1 matrix, the whole combo list and the eight-press priority) is hard-coded from the spec, so a drift in the shipped data fails here too.
/// It runs against PlayerFighter on random input scripts (all eight presses, simultaneous presses, guard, L, walking) and on hand-derived scenarios.
/// </summary>
public class QaStep3UppercutsReferenceModelTests
{
    private readonly ITestOutputHelper _output;

    public QaStep3UppercutsReferenceModelTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private enum K { Idle, GuardRaising, Guarding, Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut, SlipLeft, SlipRight }

    // Spec Part P and the Design H / U table: startup, active, recovery, reach (m).
    private static (int S, int A, int R, double Reach) Frames(K k) => k switch
    {
        K.Jab => (5, 2, 7, 1.10),
        K.Cross => (7, 3, 10, 1.25),
        K.LeadHook => (7, 3, 11, 0.85),
        K.RearHook => (8, 3, 13, 0.96),
        K.LeadUppercut => (7, 3, 11, 0.84),
        K.RearUppercut => (8, 3, 13, 0.95),
        K.SlipLeft or K.SlipRight => (3, 12, 9, 0),
        _ => throw new InvalidOperationException(),
    };

    private const int Buffer = 8;
    private const int Reset = 10;
    private const int FlowSkip = 1;
    private const int MaxChain = 4;
    private const int CounterFromActive = 7;
    private const int GuardRaise = 3;
    private const double Walk = 2.0 / 60;
    private const double GuardWalk = 0.6;
    private const double MinX = -2.8;
    private const double MinSeparation = 0.75;

    // C6 as printed in the spec.
    private static readonly (string Name, string[] Punches)[] Combos =
    {
        ("One-Two", new[] { "jab", "cross" }),
        ("Double Jab", new[] { "jab", "jab" }),
        ("Double Jab, Cross", new[] { "jab", "jab", "cross" }),
        ("Body Jab, Cross to the Head", new[] { "jab:body", "cross:head" }),
        ("One-Two-Jab", new[] { "jab", "cross", "jab" }),
        ("Jab to the Head, Jab to the Body", new[] { "jab:head", "jab:body" }),
        ("Jab to the Body, Jab to the Head", new[] { "jab:body", "jab:head" }),
        ("Jab, Cross to the Body, Jab", new[] { "jab:head", "cross:body", "jab:head" }),
        ("Jab, Hook", new[] { "jab", "leadHook" }),
        ("One-Two-Hook", new[] { "jab", "cross", "leadHook:head" }),
        ("One-Two, Hook to the Body", new[] { "jab", "cross", "leadHook:body" }),
        ("Hook, Cross", new[] { "leadHook", "cross" }),
        ("Double Hook", new[] { "leadHook:body", "leadHook:head" }),
        ("Body Uppercut, Hook to the Head", new[] { "rearUppercut:body", "leadHook:head" }),
        ("Hook, Body Uppercut, Hook", new[] { "leadHook:head", "rearUppercut:body", "leadHook:head" }),
    };

    private static readonly K[] Punches = { K.Jab, K.Cross, K.LeadHook, K.RearHook, K.LeadUppercut, K.RearUppercut };

    private static bool IsPunch(K k) => k is K.Jab or K.Cross or K.LeadHook or K.RearHook or K.LeadUppercut or K.RearUppercut;

    private static bool IsSlip(K k) => k is K.SlipLeft or K.SlipRight;

    private static bool Free(K k) => k is K.Idle or K.GuardRaising or K.Guarding;

    private static bool LeadHand(K k) => k is K.Jab or K.LeadHook or K.LeadUppercut;

    // C1 matrix (spec): lead-hand punch -> every rear-hand punch, jab, lead hook (never the lead uppercut: the lead hand does not double an uppercut);
    // rear-hand punch -> every lead-hand punch; slips excluded here (always allowed).
    private static bool HandAllows(K from, K to) => LeadHand(from)
        ? !LeadHand(to) || to is K.Jab or K.LeadHook
        : LeadHand(to);

    private static string PunchName(K k) => k switch
    {
        K.Jab => "jab",
        K.Cross => "cross",
        K.LeadHook => "leadHook",
        K.RearHook => "rearHook",
        K.LeadUppercut => "leadUppercut",
        _ => "rearUppercut",
    };

    private static K FromName(string n) => Punches.First(p => PunchName(p) == n);

    private static bool Step(string step, string punch, bool body)
    {
        var parts = step.Split(':');
        return parts[0] == punch && (parts.Length == 1 || (parts[1] == "body") == body);
    }

    private static bool StartsWith(string[] entry, IReadOnlyList<(string Punch, bool Body)> chain, int n)
    {
        for (var i = 0; i < n; i++)
        {
            if (!Step(entry[i], chain[i].Punch, chain[i].Body))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The independent oracle for "would this chain extended with this punch be the start of an entry".</summary>
    private static bool Named(IReadOnlyList<(string Punch, bool Body)> chain, K press, bool body) =>
        Combos.Any(c => c.Punches.Length > chain.Count && StartsWith(c.Punches, chain, chain.Count) && Step(c.Punches[chain.Count], PunchName(press), body));

    private sealed class Reference
    {
        private readonly bool _punchFromGuard;
        private readonly List<(string Punch, bool Body)> _chain = new();
        private int _moveTick;
        private int _tick;
        private int _resetLast;
        private K? _slot;
        private int _slotTick;
        private bool _slotBody;

        public Reference(bool punchFromGuard, double startX, double opponentX)
        {
            _punchFromGuard = punchFromGuard;
            X = startX;
            Opponent = opponentX;
        }

        public double X { get; private set; }

        public double Opponent { get; }

        public K State { get; private set; } = K.Idle;

        public int GuardFrame { get; private set; }

        public string? Combo { get; private set; }

        public ContactKind Contact { get; private set; }

        public bool TargetBody { get; private set; }

        public int ChainLength => IsPunch(State) ? _chain.Count : 0;

        public (string Phase, int Frame) PhaseInfo()
        {
            if (!IsPunch(State) && !IsSlip(State))
            {
                return ("None", 0);
            }

            var (s, a, _, _) = Frames(State);
            if (_moveTick <= s)
            {
                return ("Startup", _moveTick);
            }

            return _moveTick <= s + a ? ("Active", _moveTick - s) : ("Recovery", _moveTick - s - a);
        }

        private bool Legal(K press, bool body)
        {
            if (Free(State))
            {
                if (State != K.Idle && !IsSlip(press) && !_punchFromGuard)
                {
                    return false;
                }

                return IsSlip(press) || _tick > _resetLast || NamedFollowUp(FromName(_chain[^1].Punch), press, body);
            }

            var (phase, frame) = PhaseInfo();
            if (IsSlip(State))
            {
                return IsPunch(press) && (phase == "Recovery" || (phase == "Active" && frame >= CounterFromActive));
            }

            if (phase != "Recovery")
            {
                return false;
            }

            return IsSlip(press) || NamedFollowUp(State, press, body);
        }

        private bool NamedFollowUp(K from, K press, bool body) =>
            _chain.Count < MaxChain && HandAllows(from, press) && Named(_chain, press, body);

        private void Start(K press, bool body)
        {
            _slot = null;
            var inReset = _tick <= _resetLast;
            _resetLast = 0;
            GuardFrame = 0;
            if (IsSlip(press))
            {
                _chain.Clear();
                State = press;
                _moveTick = 1;
                return;
            }

            if (!IsPunch(State) && !inReset)
            {
                _chain.Clear();
            }

            _chain.Add((PunchName(press), body));
            var skip = _chain.Count >= 2 && Combos.Any(c => c.Punches.Length >= _chain.Count && StartsWith(c.Punches, _chain, _chain.Count)) ? FlowSkip : 0;
            State = press;
            _moveTick = 1 + skip;
            TargetBody = body;
        }

        private string? Complete()
        {
            string? best = null;
            var bestSpec = -1;
            foreach (var (name, punches) in Combos)
            {
                if (punches.Length != _chain.Count || !StartsWith(punches, _chain, _chain.Count))
                {
                    continue;
                }

                var spec = punches.Count(p => p.Contains(':'));
                if (spec > bestSpec)
                {
                    best = name;
                    bestSpec = spec;
                }
            }

            return best;
        }

        public void Tick(FighterInput input)
        {
            Combo = null;
            Contact = ContactKind.None;
            _tick++;

            if (IsPunch(State) || IsSlip(State))
            {
                _moveTick++;
                var (s, a, r, _) = Frames(State);
                if (_moveTick > s + a + r)
                {
                    if (IsPunch(State))
                    {
                        _resetLast = _tick + Reset - 1;
                    }

                    State = K.Idle;
                    _moveTick = 0;
                }
            }

            if (Free(State))
            {
                if (!input.GuardHeld)
                {
                    State = K.Idle;
                    GuardFrame = 0;
                }
                else if (State == K.Idle)
                {
                    State = K.GuardRaising;
                    GuardFrame = 1;
                }
                else if (State == K.GuardRaising)
                {
                    GuardFrame++;
                    if (GuardFrame > GuardRaise)
                    {
                        State = K.Guarding;
                        GuardFrame = 0;
                    }
                }
            }

            if (_slot is not null && _tick - _slotTick > Buffer)
            {
                _slot = null;
            }

            // Priority (spec S, order inside one tick): SlipLeft, SlipRight, Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut.
            K? press = input.SlipLeftPressed ? K.SlipLeft
                : input.SlipRightPressed ? K.SlipRight
                : input.JabPressed ? K.Jab
                : input.CrossPressed ? K.Cross
                : input.LeadHookPressed ? K.LeadHook
                : input.RearHookPressed ? K.RearHook
                : input.LeadUppercutPressed ? K.LeadUppercut
                : input.RearUppercutPressed ? K.RearUppercut
                : null;
            var started = false;
            if (press is { } p)
            {
                if (Legal(p, input.BodyHeld))
                {
                    Start(p, input.BodyHeld);
                    started = true;
                }
                else
                {
                    _slot = p;
                    _slotTick = _tick;
                    _slotBody = input.BodyHeld;
                }
            }

            if (!started && _slot is { } w && Legal(w, _slotBody))
            {
                Start(w, _slotBody);
            }

            if (Free(State))
            {
                var step = Math.Sign(input.MoveAxis) * Walk;
                if (State is K.GuardRaising or K.Guarding)
                {
                    step *= GuardWalk;
                }

                X += step;
            }

            X = Math.Min(Math.Max(X, MinX), Opponent - MinSeparation);

            if (IsPunch(State) && PhaseInfo() is ("Active", 1))
            {
                Combo = Complete();
                if (Opponent - X <= Frames(State).Reach + 1e-9)
                {
                    Contact = State switch
                    {
                        K.Jab => ContactKind.Jab,
                        K.Cross => ContactKind.Cross,
                        K.LeadHook => ContactKind.LeadHook,
                        K.RearHook => ContactKind.RearHook,
                        K.LeadUppercut => ContactKind.LeadUppercut,
                        _ => ContactKind.RearUppercut,
                    };
                }
            }
        }
    }

    private static FighterInput RandomInput(Random rng, double density, ref bool guard, ref bool body, ref int axis)
    {
        if (rng.NextDouble() < 0.04)
        {
            guard = !guard;
        }

        if (rng.NextDouble() < 0.12)
        {
            body = !body;
        }

        if (rng.NextDouble() < 0.06)
        {
            axis = rng.Next(-1, 2);
        }

        bool sl = false, sr = false, jab = false, cross = false, lh = false, rh = false, lu = false, ru = false;
        void Pick()
        {
            switch (rng.Next(16))
            {
                case 0: sl = true; break;
                case 1: sr = true; break;
                case 2:
                case 3: jab = true; break;
                case 4:
                case 5: cross = true; break;
                case 6:
                case 7: lh = true; break;
                case 8:
                case 9: rh = true; break;
                case 10:
                case 11:
                case 12: lu = true; break;
                default: ru = true; break;
            }
        }

        if (rng.NextDouble() < density)
        {
            Pick();
            if (rng.NextDouble() < 0.2)
            {
                Pick(); // a second, simultaneous press: only the highest priority may count
            }

            if (rng.NextDouble() < 0.05)
            {
                Pick();
                Pick();
            }
        }

        return new FighterInput(MoveAxis: axis, GuardHeld: guard, JabPressed: jab, CrossPressed: cross, SlipLeftPressed: sl, SlipRightPressed: sr, BodyHeld: body,
            LeadHookPressed: lh, RearHookPressed: rh, LeadUppercutPressed: lu, RearUppercutPressed: ru);
    }

    [Fact]
    public void The_shipped_data_equals_the_hard_coded_spec_numbers_the_model_uses()
    {
        var m = TestData.Moves();
        foreach (var (k, s) in new[]
        {
            (K.Jab, FighterState.Jab), (K.Cross, FighterState.Cross), (K.LeadHook, FighterState.LeadHook), (K.RearHook, FighterState.RearHook),
            (K.LeadUppercut, FighterState.LeadUppercut), (K.RearUppercut, FighterState.RearUppercut), (K.SlipLeft, FighterState.SlipLeft), (K.SlipRight, FighterState.SlipRight),
        })
        {
            var d = m.Get(s);
            var f = Frames(k);
            Assert.Equal((f.S, f.A, f.R), (d.StartupFrames, d.ActiveFrames, d.RecoveryFrames));
            if (IsPunch(k))
            {
                Assert.Equal(f.Reach, d.ReachM, 9);
            }
        }

        Assert.Equal(Buffer, m.InputBufferFrames);
        Assert.Equal(FlowSkip, m.FlowSkipFrames);
        Assert.Equal(MaxChain, m.MaxChainLength);
        Assert.Equal(Reset, m.UnnamedResetFrames);
        Assert.Equal(CounterFromActive, m.Get(FighterState.SlipLeft).PunchCancelFromActiveFrame);
        Assert.Equal(GuardRaise, m.GuardRaiseFrames);
        Assert.Equal(15, m.Combos.Entries.Count);
        for (var i = 0; i < Combos.Length; i++)
        {
            Assert.Equal(Combos[i].Name, m.Combos.Entries[i].Name);
        }

        // C1 matrix, hard-coded: the cancel list of every punch is exactly the hand rule plus both slips (any order).
        foreach (var from in Punches)
        {
            var expected = Punches.Where(to => HandAllows(from, to)).Select(PunchName).Concat(new[] { "slipLeft", "slipRight" }).OrderBy(x => x).ToList();
            var actual = m.Get(Enum.Parse<FighterState>(char.ToUpperInvariant(PunchName(from)[0]) + PunchName(from)[1..])).CancelInto.Select(s => char.ToLowerInvariant(s.ToString()[0]) + s.ToString()[1..]).OrderBy(x => x).ToList();
            Assert.Equal(expected, actual);
        }
    }

    [Theory]
    [InlineData(true, 0.20)]
    [InlineData(true, 0.55)]
    [InlineData(false, 0.20)]
    [InlineData(false, 0.55)]
    public void PlayerFighter_equals_the_independent_six_punch_model_on_random_scripts(bool punchFromGuard, double density)
    {
        var movesText = TestData.Edited(r => r["guard"]!["punchFromGuard"] = punchFromGuard);
        var roster = TestData.Roster();
        var moves = MoveSet.Parse(movesText, roster.PlayerX, roster.OpponentX);
        var names = new HashSet<string>();
        var contacts = new Dictionary<ContactKind, int>();
        var upperFlow = 0;
        var upperFirst = 0;
        var maxChain = 0;
        var compared = 0;
        var started = new Dictionary<FighterState, int>();

        for (var seed = 0; seed < 1000; seed++)
        {
            var rng = new Random((seed * 104729) + (punchFromGuard ? 3 : 5) + (int)(density * 1000));
            var startX = roster.OpponentX - MinSeparation - ((seed % 7) * 0.06);
            var fighter = new PlayerFighter(moves, startX, roster.OpponentX);
            var model = new Reference(punchFromGuard, startX, roster.OpponentX);
            bool guard = false, body = false;
            var axis = 0;
            for (var t = 1; t <= 400; t++)
            {
                var input = RandomInput(rng, density, ref guard, ref body, ref axis);
                var before = fighter.State;
                var beforeFrame = fighter.PhaseFrame;
                fighter.Tick(input);
                model.Tick(input);

                var ctx = $"seed {seed}, tick {t}, pfg {punchFromGuard}, density {density}";
                Assert.True(model.State.ToString() == fighter.State.ToString(), $"{ctx}: state model {model.State} vs fighter {fighter.State}");
                var (phase, frame) = model.PhaseInfo();
                Assert.True(phase == fighter.Phase.ToString(), $"{ctx}: phase model {phase} vs fighter {fighter.Phase}");
                Assert.True(frame == fighter.PhaseFrame, $"{ctx}: phase frame model {frame} vs fighter {fighter.PhaseFrame}");
                Assert.True(model.ChainLength == fighter.ChainLength, $"{ctx}: chain model {model.ChainLength} vs fighter {fighter.ChainLength}");
                Assert.True(model.Combo == fighter.ComboName, $"{ctx}: combo model '{model.Combo}' vs fighter '{fighter.ComboName}'");
                Assert.True(model.GuardFrame == fighter.GuardFrame, $"{ctx}: guard frame model {model.GuardFrame} vs fighter {fighter.GuardFrame}");
                Assert.True(Math.Abs(model.X - fighter.X) < 1e-9, $"{ctx}: X model {model.X} vs fighter {fighter.X}");
                Assert.True(model.Contact == fighter.Contact, $"{ctx}: contact model {model.Contact} vs fighter {fighter.Contact}");
                if (IsPunch(model.State))
                {
                    Assert.True((fighter.Target == PunchTarget.Body) == model.TargetBody, $"{ctx}: target");
                }
                else
                {
                    Assert.Null(fighter.Target);
                }

                Assert.Equal(model.State == K.Guarding, fighter.IsBlocking);
                Assert.Equal(IsSlip(model.State) && phase == "Active", fighter.IsEvading);

                if (fighter.Contact != ContactKind.None)
                {
                    contacts[fighter.Contact] = contacts.GetValueOrDefault(fighter.Contact) + 1;
                }

                if (fighter.ComboName is { } n)
                {
                    names.Add(n);
                }

                maxChain = Math.Max(maxChain, fighter.ChainLength);
                if (MoveSet.IsPunch(fighter.State) && (before != fighter.State || beforeFrame > fighter.PhaseFrame) && fighter.Phase == MovePhase.Startup)
                {
                    started[fighter.State] = started.GetValueOrDefault(fighter.State) + 1;
                    if (fighter.State is FighterState.LeadUppercut or FighterState.RearUppercut)
                    {
                        if (fighter.ChainLength >= 2 && fighter.PhaseFrame == 1 + moves.FlowSkipFrames)
                        {
                            upperFlow++;
                        }

                        if (fighter.ChainLength == 1)
                        {
                            upperFirst++;
                        }
                    }
                }

                compared++;
            }
        }

        _output.WriteLine($"compared {compared} ticks; names {string.Join(" | ", names.OrderBy(x => x))}; contacts {string.Join(", ", contacts.Select(kv => $"{kv.Key}={kv.Value}"))}; max chain {maxChain}; uppercut flow starts {upperFlow}; uppercut first-punch starts {upperFirst}; starts {string.Join(", ", started.Select(kv => $"{kv.Key}={kv.Value}"))}");

        foreach (var e in Combos.Select(c => c.Name))
        {
            Assert.True(names.Contains(e), $"combo '{e}' was never reported in the random scripts");
        }

        Assert.True(contacts.GetValueOrDefault(ContactKind.LeadUppercut) > 50 && contacts.GetValueOrDefault(ContactKind.RearUppercut) > 50, "uppercut contacts too rare");
        Assert.True(upperFlow > 20, $"{upperFlow} flow-uppercut starts");
        Assert.True(upperFirst > 100, $"{upperFirst} unchained uppercut starts");
        Assert.True(maxChain <= 3, $"chain reached {maxChain}: longest entry is 3");
        Assert.Equal(400_000, compared);
    }

    // ---- hand-derived scenarios ----

    private static List<(int Tick, FighterState State, int Frame, int Chain, string? Combo)> Mash(
        (FighterState Move, bool Body)[] script, int ticks = 120)
    {
        // script[0] is pressed on tick 1; script[1] is pressed on every later tick (as soon as possible), unless more entries are given, which then take over
        // each time the fighter is in Recovery of the previous one (via Sim.ThrowChain-like logic is not needed: only one follow-up is used here).
        var sim = new Sim(TestData.Moves());
        var starts = new List<(int, FighterState, int, int, string?)>();
        var prev = FighterState.Idle;
        var prevPhase = MovePhase.None;
        var prevFrame = 0;
        for (var t = 1; t <= ticks; t++)
        {
            var (move, body) = t == 1 ? script[0] : script[1];
            sim.Step(Sim.Press(move, body));
            var f = sim.Fighter;
            if (MoveSet.IsPunch(f.State) && f.Phase == MovePhase.Startup && (f.State != prev || prevPhase != MovePhase.Startup || f.PhaseFrame <= prevFrame))
            {
                starts.Add((t, f.State, f.PhaseFrame, f.ChainLength, f.ComboName));
            }

            if (f.ComboName is { } name)
            {
                starts.Add((t, f.State, -1, f.ChainLength, name));
            }

            prev = f.State;
            prevPhase = f.Phase;
            prevFrame = f.PhaseFrame;
        }

        return starts;
    }

    [Fact]
    public void Every_ordered_pair_of_the_six_punches_and_both_targets_cancels_only_when_the_hand_rule_and_a_named_entry_allow_it_else_it_waits_the_whole_punch_plus_the_reset()
    {
        var moves = TestData.Moves();
        var cancelled = 0;
        var waited = 0;
        var uppercutPairs = 0;
        foreach (var p in Punches)
        {
            foreach (var pBody in new[] { false, true })
            {
                foreach (var q in Punches)
                {
                    foreach (var qBody in new[] { false, true })
                    {
                        var chain = new List<(string, bool)> { (PunchName(p), pBody) };
                        var allowed = HandAllows(p, q) && Named(chain, q, qBody);
                        var pd = Frames(p);
                        var firstRecovery = 1 + pd.S + pd.A;
                        var free = pd.S + pd.A + pd.R + Reset + 1;
                        var starts = Mash(new[] { (Enum.Parse<FighterState>(char.ToUpperInvariant(PunchName(p)[0]) + PunchName(p)[1..]), pBody), (Enum.Parse<FighterState>(char.ToUpperInvariant(PunchName(q)[0]) + PunchName(q)[1..]), qBody) }, 90)
                            .Where(s => s.Frame >= 0).ToList();
                        var who = $"{p}({(pBody ? "body" : "head")}) then {q}({(qBody ? "body" : "head")})";
                        Assert.True(starts.Count >= 2, $"{who}: the second punch never started");
                        var second = starts[1];
                        var qState = Enum.Parse<FighterState>(char.ToUpperInvariant(PunchName(q)[0]) + PunchName(q)[1..]);
                        Assert.Equal(qState, second.State);
                        if (allowed)
                        {
                            Assert.True(second.Tick == firstRecovery && second.Frame == 1 + FlowSkip && second.Chain == 2, $"{who}: expected a flow cancel at tick {firstRecovery}, got tick {second.Tick} frame {second.Frame} chain {second.Chain}");
                            cancelled++;
                        }
                        else
                        {
                            Assert.True(second.Tick == free && second.Frame == 1 && second.Chain == 1, $"{who}: expected a wait until tick {free} as a first punch, got tick {second.Tick} frame {second.Frame} chain {second.Chain}");
                            waited++;
                        }

                        uppercutPairs += p is K.LeadUppercut or K.RearUppercut || q is K.LeadUppercut or K.RearUppercut ? 1 : 0;
                    }
                }
            }
        }

        _output.WriteLine($"{cancelled} pairs cancel, {waited} wait; {uppercutPairs} pairs involve an uppercut; moves total {moves.Combos.Entries.Count} combos");
        Assert.Equal(144, cancelled + waited);

        // Exactly these pair/target combinations flow (derived from C6 + C1), so a data change that opens another pair is noticed.
        Assert.True(cancelled > 0);
    }

    [Fact]
    public void AC36_comma_body_then_U_head_and_U_comma_body_U_report_their_names_on_the_exact_ticks()
    {
        // Rear uppercut 8/3/13: first Recovery tick 12. Lead hook starts there at frame 2 (startup 7): frame 7 on tick 17, Active (frame 8) on tick 18.
        var a = Sim.ThrowChain(TestData.Moves(), (FighterState.RearUppercut, true), (FighterState.LeadHook, false));
        Assert.Equal(new[] { (18, "Body Uppercut, Hook to the Head") }, Sim.Names(a.Reports));

        // Lead hook 7/3/11: first Recovery tick 11; the rear uppercut (body) starts there at frame 2: Startup ends tick 17, Active 18 to 20, Recovery from tick 21;
        // the hook starts at 21 at frame 2, Active on tick 27. The pair (hook, body uppercut) is a prefix only: no name until the third punch.
        var b = Sim.ThrowChain(TestData.Moves(), (FighterState.LeadHook, false), (FighterState.RearUppercut, true), (FighterState.LeadHook, false));
        Assert.Equal(new[] { (27, "Hook, Body Uppercut, Hook") }, Sim.Names(b.Reports));

        // Wrong targets or a head uppercut: no name at all.
        Assert.Empty(Sim.Names(Sim.ThrowChain(TestData.Moves(), (FighterState.RearUppercut, false), (FighterState.LeadHook, false)).Reports));
        Assert.Empty(Sim.Names(Sim.ThrowChain(TestData.Moves(), (FighterState.LeadHook, false), (FighterState.RearUppercut, false), (FighterState.LeadHook, false)).Reports));
    }

    [Fact]
    public void AC36_comma_head_then_U_does_not_cancel_the_hook_starts_after_the_uppercut_and_the_reset_as_a_first_punch_with_no_name()
    {
        // Rear uppercut total 24, reset 10, free tick 35.
        var starts = Mash(new[] { (FighterState.RearUppercut, false), (FighterState.LeadHook, false) }, 90);
        var punches = starts.Where(s => s.Frame >= 0).ToList();
        Assert.Equal((1, FighterState.RearUppercut, 1, 1), (punches[0].Tick, punches[0].State, punches[0].Frame, punches[0].Chain));
        Assert.Equal((35, FighterState.LeadHook, 1, 1), (punches[1].Tick, punches[1].State, punches[1].Frame, punches[1].Chain));
        Assert.DoesNotContain(starts, s => s.Combo is not null && s.Tick < 60);

        // The same from a lead uppercut thrown first: no named follow-up exists, so a rear-hand punch waits 21 + 10 + 1 = tick 32.
        var lead = Mash(new[] { (FighterState.LeadUppercut, false), (FighterState.Cross, false) }, 90).Where(s => s.Frame >= 0).ToList();
        Assert.Equal((32, FighterState.Cross, 1, 1), (lead[1].Tick, lead[1].State, lead[1].Frame, lead[1].Chain));

        // Mashing the lead uppercut alone: 1, 32 (21 + 10 + 1), 63.
        var alone = Mash(new[] { (FighterState.LeadUppercut, false), (FighterState.LeadUppercut, false) }, 100).Where(s => s.Frame >= 0).Select(s => s.Tick).ToList();
        Assert.Equal(new[] { 1, 32, 63, 94 }, alone);
        var rear = Mash(new[] { (FighterState.RearUppercut, false), (FighterState.RearUppercut, false) }, 110).Where(s => s.Frame >= 0).Select(s => s.Tick).ToList();
        Assert.Equal(new[] { 1, 35, 69, 103 }, rear);
    }

    [Fact]
    public void An_uppercut_pressed_early_enough_waits_and_fires_on_the_first_legal_tick_and_a_press_older_than_the_buffer_is_lost()
    {
        // Unnamed follow-up after a lead uppercut thrown from Idle: free tick 32; a press on tick t starts it exactly when 32 - t <= 8 (t >= 24).
        foreach (var t in Enumerable.Range(2, 40))
        {
            var sim = new Sim(TestData.Moves());
            var startedOn = 0;
            for (var tick = 1; tick <= 80; tick++)
            {
                sim.Step(tick == 1 ? Sim.Press(FighterState.LeadUppercut) : tick == t ? Sim.Press(FighterState.Cross) : default);
                if (sim.Fighter.State == FighterState.Cross && startedOn == 0)
                {
                    startedOn = tick;
                }
            }

            var expected = t >= 32 ? t : 32 - t <= Buffer ? 32 : 0;
            Assert.True(startedOn == expected, $"press on {t}: expected cross start {expected}, got {startedOn}");
        }
    }

    [Fact]
    public void AC6_the_eight_presses_have_one_fixed_priority_and_every_loser_is_dropped_never_buffered()
    {
        var order = new[] { FighterState.SlipLeft, FighterState.SlipRight, FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook, FighterState.LeadUppercut, FighterState.RearUppercut };
        for (var mask = 1; mask < 256; mask++)
        {
            var winner = order[Enumerable.Range(0, 8).First(i => (mask & (1 << i)) != 0)];
            var sim = new Sim(TestData.Moves());
            var states = new List<FighterState>();
            for (var tick = 1; tick <= 200; tick++)
            {
                sim.Step(tick == 1
                    ? new FighterInput(
                        SlipLeftPressed: (mask & 1) != 0, SlipRightPressed: (mask & 2) != 0, JabPressed: (mask & 4) != 0, CrossPressed: (mask & 8) != 0,
                        LeadHookPressed: (mask & 16) != 0, RearHookPressed: (mask & 32) != 0, LeadUppercutPressed: (mask & 64) != 0, RearUppercutPressed: (mask & 128) != 0)
                    : default);
                states.Add(sim.Fighter.State);
            }

            Assert.Equal(winner, states[0]);
            Assert.Equal(new[] { winner }, states.Where(s => s != FighterState.Idle).Distinct().ToArray());
        }
    }

    [Fact]
    public void AC16_a_script_of_lead_uppercuts_rear_hooks_slips_guard_and_walking_is_identical_with_L_as_scripted_and_with_L_never_held()
    {
        // No combo entry names the lead uppercut or the rear hook, so no target decides anything for them: every observable except Target is the same.
        var rng = new Random(2711);
        var moves = TestData.Moves();
        var roster = TestData.Roster();
        for (var seed = 0; seed < 300; seed++)
        {
            var a = new PlayerFighter(moves, roster.OpponentX - 1.0, roster.OpponentX);
            var b = new PlayerFighter(moves, roster.OpponentX - 1.0, roster.OpponentX);
            var body = false;
            var guard = false;
            var axis = 0;
            for (var t = 1; t <= 300; t++)
            {
                if (rng.NextDouble() < 0.15)
                {
                    body = !body;
                }

                if (rng.NextDouble() < 0.03)
                {
                    guard = !guard;
                }

                if (rng.NextDouble() < 0.05)
                {
                    axis = rng.Next(-1, 2);
                }

                var pick = rng.NextDouble() < 0.45 ? rng.Next(5) : -1;
                var input = new FighterInput(
                    MoveAxis: axis, GuardHeld: guard, SlipLeftPressed: pick == 0, SlipRightPressed: pick == 1,
                    LeadUppercutPressed: pick is 2 or 3, RearHookPressed: pick == 4, BodyHeld: body);
                a.Tick(input);
                b.Tick(input with { BodyHeld = false });
                Assert.True(a.State == b.State && a.Phase == b.Phase && a.PhaseFrame == b.PhaseFrame && a.ChainLength == b.ChainLength
                    && a.IsBlocking == b.IsBlocking && a.IsEvading == b.IsEvading && Math.Abs(a.X - b.X) < 1e-12 && a.Contact == b.Contact && a.ComboName == b.ComboName,
                    $"seed {seed} tick {t}: L changed something other than the target");
            }
        }
    }

    [Fact]
    public void Reach_order_is_straights_then_hooks_then_uppercuts_for_each_hand_inside_the_tuning_ranges_and_the_data_comment_states_the_shipped_value()
    {
        var m = TestData.Moves();
        double R(FighterState s) => m.Get(s).ReachM;
        Assert.True(R(FighterState.Jab) > R(FighterState.LeadHook) && R(FighterState.LeadHook) > R(FighterState.LeadUppercut), "lead hand: jab > hook > uppercut");
        Assert.True(R(FighterState.Cross) > R(FighterState.RearHook) && R(FighterState.RearHook) > R(FighterState.RearUppercut), "rear hand: cross > hook > uppercut");
        Assert.InRange(R(FighterState.LeadUppercut), 0.82, 0.95);
        Assert.InRange(R(FighterState.RearUppercut), 0.85, 1.00);
        Assert.Equal(0.84, R(FighterState.LeadUppercut), 9);
        Assert.Equal(0.95, R(FighterState.RearUppercut), 9);

        var text = TestData.MovesText();
        var json = System.Text.Json.Nodes.JsonNode.Parse(text)!;
        var comment = json["moves"]!["leadUppercut"]!["_comment"]!.GetValue<string>();
        Assert.Contains("reachM 0.82 to 0.95", comment, StringComparison.Ordinal);
        Assert.Contains("SHIPPED reachM 0.84", comment, StringComparison.Ordinal);
    }
}
