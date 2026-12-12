using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA (issue #27, step 2, hooks): an independent re-implementation of the spec's Part S, Part C and C7 rules for the four built punches (jab, cross, lead hook,
/// rear hook) and both slips, written from docs/specs/punch-variety-and-pace.md and NOT from PlayerFighter or the developer's tests. Every number (frame
/// counts, reaches, buffer, reset, skip, cap, the whole combo list and the C1 hand rule) is hard-coded from the spec, so a drift in the shipped data fails
/// here too. Run against PlayerFighter on random input scripts (hooks, straights, slips, guard, L) and on hand-derived scenarios.
/// </summary>
public class QaStep2HooksReferenceModelTests
{
    private readonly ITestOutputHelper _output;

    public QaStep2HooksReferenceModelTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private enum K { Idle, GuardRaising, Guarding, Jab, Cross, LeadHook, RearHook, SlipLeft, SlipRight }

    // Spec Part P and the Design H table: startup, active, recovery, reach (m).
    private static (int S, int A, int R, double Reach) Frames(K k) => k switch
    {
        K.Jab => (5, 2, 7, 1.10),
        K.Cross => (7, 3, 10, 1.25),
        K.LeadHook => (7, 3, 11, 0.85),
        K.RearHook => (8, 3, 13, 0.96),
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

    // C6 as printed in the spec (steps 1 to 3; the uppercut entries can never match in a step-2 build).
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

    private static bool IsPunch(K k) => k is K.Jab or K.Cross or K.LeadHook or K.RearHook;

    private static bool IsSlip(K k) => k is K.SlipLeft or K.SlipRight;

    private static bool Free(K k) => k is K.Idle or K.GuardRaising or K.Guarding;

    private static bool LeadHand(K k) => k is K.Jab or K.LeadHook;

    private static string PunchName(K k) => k switch
    {
        K.Jab => "jab",
        K.Cross => "cross",
        K.LeadHook => "leadHook",
        _ => "rearHook",
    };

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

        public bool Target_Body { get; private set; }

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

                return IsSlip(press) || _tick > _resetLast || NamedFollowUp(_chain[^1].Punch, press, body);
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

            return IsSlip(press) || NamedFollowUp(PunchName(State), press, body);
        }

        private static K FromName(string n) => n switch
        {
            "jab" => K.Jab,
            "cross" => K.Cross,
            "leadHook" => K.LeadHook,
            _ => K.RearHook,
        };

        // C1 hand rule (any lead-hand punch may follow anything; a rear-hand punch only follows a lead-hand punch), the cap, and the C7 named test.
        private bool NamedFollowUp(string from, K press, bool body)
        {
            if (_chain.Count >= MaxChain)
            {
                return false;
            }

            if (!(LeadHand(FromName(from)) || LeadHand(press)))
            {
                return false;
            }

            return Combos.Any(c => c.Punches.Length > _chain.Count && StartsWith(c.Punches, _chain, _chain.Count)
                && Step(c.Punches[_chain.Count], PunchName(press), body));
        }

        private static bool Step(string step, string punch, bool body)
        {
            var parts = step.Split(':');
            return parts[0] == punch && (parts.Length == 1 || (parts[1] == "body") == body);
        }

        private static bool StartsWith(string[] entry, List<(string Punch, bool Body)> chain, int n)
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
            Target_Body = body;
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

            K? press = input.SlipLeftPressed ? K.SlipLeft
                : input.SlipRightPressed ? K.SlipRight
                : input.JabPressed ? K.Jab
                : input.CrossPressed ? K.Cross
                : input.LeadHookPressed ? K.LeadHook
                : input.RearHookPressed ? K.RearHook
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

                // The player cannot walk during a punch, so the gap on the first Active tick is the gap for the whole punch.
                if (Opponent - X <= Frames(State).Reach + 1e-9)
                {
                    Contact = State switch
                    {
                        K.Jab => ContactKind.Jab,
                        K.Cross => ContactKind.Cross,
                        K.LeadHook => ContactKind.LeadHook,
                        _ => ContactKind.RearHook,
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

        bool sl = false, sr = false, jab = false, cross = false, lh = false, rh = false;
        void Pick()
        {
            // Weighted: punches more than slips, so chains are common.
            switch (rng.Next(10))
            {
                case 0: sl = true; break;
                case 1: sr = true; break;
                case 2:
                case 3: jab = true; break;
                case 4:
                case 5: cross = true; break;
                case 6:
                case 7:
                case 8: lh = true; break;
                default: rh = true; break;
            }
        }

        if (rng.NextDouble() < density)
        {
            Pick();
            if (rng.NextDouble() < 0.15)
            {
                Pick(); // a second, simultaneous press: only the highest priority may count
            }
        }

        return new FighterInput(axis, guard, jab, cross, sl, sr, body, lh, rh);
    }

    [Fact]
    public void The_shipped_data_equals_the_hard_coded_spec_numbers_the_model_uses()
    {
        var m = TestData.Moves();
        foreach (var (k, s) in new[]
        {
            (K.Jab, FighterState.Jab), (K.Cross, FighterState.Cross), (K.LeadHook, FighterState.LeadHook), (K.RearHook, FighterState.RearHook),
            (K.SlipLeft, FighterState.SlipLeft), (K.SlipRight, FighterState.SlipRight),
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
        Assert.Equal(CounterFromActive, m.Get(FighterState.SlipLeft).PunchCancelFromActiveFrame);
        Assert.Equal(GuardRaise, m.GuardRaiseFrames);
        Assert.Equal(15, m.Combos.Entries.Count);
        for (var i = 0; i < Combos.Length; i++)
        {
            Assert.Equal(Combos[i].Name, m.Combos.Entries[i].Name);
        }
    }

    [Theory]
    [InlineData(true, 0.20)]
    [InlineData(true, 0.55)]
    [InlineData(false, 0.20)]
    [InlineData(false, 0.55)]
    public void PlayerFighter_equals_the_independent_hook_model_on_random_scripts(bool punchFromGuard, double density)
    {
        var movesText = TestData.Edited(r => r["guard"]!["punchFromGuard"] = punchFromGuard);
        var roster = TestData.Roster();
        var moves = MoveSet.Parse(movesText, roster.PlayerX, roster.OpponentX);
        var names = new HashSet<string>();
        var contacts = new Dictionary<ContactKind, int>();
        var hookFlow = 0;
        var hookFirst = 0;
        var maxChain = 0;
        var compared = 0;
        var started = new Dictionary<FighterState, int>();

        for (var seed = 0; seed < 1200; seed++)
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
                    Assert.True((fighter.Target == PunchTarget.Body) == model.Target_Body, $"{ctx}: target");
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
                    if (fighter.State is FighterState.LeadHook or FighterState.RearHook)
                    {
                        if (fighter.ChainLength >= 2 && fighter.PhaseFrame == 1 + moves.FlowSkipFrames)
                        {
                            hookFlow++;
                        }

                        if (fighter.ChainLength == 1)
                        {
                            hookFirst++;
                        }
                    }
                }

                compared++;
            }
        }

        _output.WriteLine($"compared {compared} ticks; names {string.Join(" | ", names.OrderBy(x => x))}; contacts {string.Join(", ", contacts.Select(kv => $"{kv.Key}={kv.Value}"))}; max chain {maxChain}; hook flow starts {hookFlow}; hook first-punch starts {hookFirst}; starts {string.Join(", ", started.Select(kv => $"{kv.Key}={kv.Value}"))}");

        // The scripts must exercise the rules: every one of the step-1 and step-2 combos, both hook contacts, flow hooks and unchained hooks.
        var expected = new[]
        {
            "One-Two", "Double Jab", "Double Jab, Cross", "Body Jab, Cross to the Head", "One-Two-Jab", "Jab to the Head, Jab to the Body",
            "Jab to the Body, Jab to the Head", "Jab, Cross to the Body, Jab", "Jab, Hook", "One-Two-Hook", "One-Two, Hook to the Body", "Hook, Cross", "Double Hook",
        };
        foreach (var e in expected)
        {
            Assert.True(names.Contains(e), $"combo '{e}' was never reported in the random scripts");
        }

        Assert.DoesNotContain("Body Uppercut, Hook to the Head", names);
        Assert.DoesNotContain("Hook, Body Uppercut, Hook", names);
        Assert.True(contacts.GetValueOrDefault(ContactKind.LeadHook) > 50 && contacts.GetValueOrDefault(ContactKind.RearHook) > 50, "hook contacts too rare");
        Assert.True(hookFlow > 100, $"{hookFlow} flow-hook starts");
        Assert.True(hookFirst > 100, $"{hookFirst} unchained hook starts");
        Assert.True(maxChain <= 3, $"chain reached {maxChain}: longest entry is 3");
        Assert.Equal(480_000, compared);
    }

    // ---- hand-derived scenarios (arithmetic from the spec's numbers; each press "as soon as possible", i.e. pressed every tick from tick 2) ----

    private static (Sim Sim, List<(int Tick, FighterState State, int Frame, int Chain, string? Combo)> Starts) Mash(FighterState first, bool firstBody, FighterState next, bool nextBody, int ticks = 80)
    {
        var sim = new Sim(TestData.Moves());
        var starts = new List<(int, FighterState, int, int, string?)>();
        var prev = FighterState.Idle;
        var prevPhase = MovePhase.None;
        for (var t = 1; t <= ticks; t++)
        {
            var input = t == 1 ? Sim.Press(first, firstBody) : Sim.Press(next, nextBody);
            sim.Step(input);
            var f = sim.Fighter;

            // A punch starts on the tick it is in Startup and the tick before it was not the same punch in Startup.
            if (MoveSet.IsPunch(f.State) && f.Phase == MovePhase.Startup && (f.State != prev || prevPhase != MovePhase.Startup || f.PhaseFrame == 1))
            {
                starts.Add((t, f.State, f.PhaseFrame, f.ChainLength, f.ComboName));
            }

            if (f.ComboName is { } name)
            {
                starts.Add((t, f.State, -1, f.ChainLength, name));
            }

            prev = f.State;
            prevPhase = f.Phase;
        }

        return (sim, starts);
    }

    private static List<(int Tick, FighterState State, int Frame, int Chain)> StartsOnly(List<(int Tick, FighterState State, int Frame, int Chain, string? Combo)> all) =>
        all.Where(s => s.Frame >= 0).Select(s => (s.Tick, s.State, s.Frame, s.Chain)).ToList();

    [Fact]
    public void U_then_U_unnamed_the_second_hook_starts_at_the_end_of_the_first_plus_the_reset_as_a_first_punch()
    {
        // lead hook 21 ticks (1..21), reset 22..31, the second starts on 32 (gap 31 = 21 + 10).
        var (_, all) = Mash(FighterState.LeadHook, false, FighterState.LeadHook, false);
        var s = StartsOnly(all);
        Assert.Equal((1, FighterState.LeadHook, 1, 1), s[0]);
        Assert.Equal((32, FighterState.LeadHook, 1, 1), s[1]);
        Assert.DoesNotContain(all.Where(a => a.Tick < s[1].Tick), a => a.Combo is not null);
    }

    [Fact]
    public void I_then_I_and_I_then_anything_unnamed_waits_for_24_plus_10()
    {
        // rear hook 24 ticks, reset to 34, next press (jab, lead hook, cross, rear hook) is unnamed after a rear hook thrown from Idle.
        foreach (var next in new[] { FighterState.Jab, FighterState.Cross, FighterState.LeadHook, FighterState.RearHook })
        {
            var (_, all) = Mash(FighterState.RearHook, false, next, false);
            var s = StartsOnly(all);
            Assert.Equal((35, next, 1, 1), s[1]);
            Assert.DoesNotContain(all.Where(a => a.Tick < s[1].Tick), a => a.Combo is not null);
        }
    }

    [Fact]
    public void Jab_then_hook_cancels_on_the_first_recovery_tick_as_a_flow_punch_and_reports_Jab_Hook_on_its_first_active_tick()
    {
        // jab startup 5, active 2: first recovery tick 8. Hook starts there at frame 1 + skip, startup 7 -> first Active tick 8 + (7 - 2) = 13? (frame 2 on tick 8, frame 7 on tick 13, Active on tick 14)
        var (_, all) = Mash(FighterState.Jab, false, FighterState.LeadHook, false);
        var s = StartsOnly(all);
        Assert.Equal((8, FighterState.LeadHook, 1 + 1, 2), s[1]);
        var named = all.Where(a => a.Combo is not null).ToList();
        Assert.Single(named);
        Assert.Equal((14, "Jab, Hook"), (named[0].Tick, named[0].Combo));
    }

    [Fact]
    public void Jab_then_rear_hook_is_unnamed_and_waits()
    {
        // jab 14 ticks + reset 10: the rear hook starts on tick 25 as a first punch.
        var (_, all) = Mash(FighterState.Jab, false, FighterState.RearHook, false);
        var s = StartsOnly(all);
        Assert.Equal((25, FighterState.RearHook, 1, 1), s[1]);
    }

    [Fact]
    public void Cross_then_lead_hook_is_unnamed_but_hook_then_cross_is_named()
    {
        var (_, a) = Mash(FighterState.Cross, false, FighterState.LeadHook, false);
        Assert.Equal((31, FighterState.LeadHook, 1, 1), StartsOnly(a)[1]); // 20 + 10 + 1
        var (_, b) = Mash(FighterState.LeadHook, false, FighterState.Cross, false);
        var s = StartsOnly(b);
        Assert.Equal((11, FighterState.Cross, 2, 2), s[1]); // hook recovery from tick 11 (7 + 3 + 1)
        var named = b.Single(x => x.Combo is not null);
        Assert.Equal((17, "Hook, Cross"), (named.Tick, named.Combo)); // frame 2 on tick 11, Active (frame 8) on tick 17
    }

    [Theory]
    [InlineData(false, "One-Two-Hook")]
    [InlineData(true, "One-Two, Hook to the Body")]
    public void Jab_cross_hook_is_named_by_the_hook_target_of_its_press_tick(bool body, string expected)
    {
        var sim = new Sim(TestData.Moves());
        var names = new List<(int, string)>();
        var starts = new List<int>();
        for (var t = 1; t <= 40; t++)
        {
            // J on 1, K pressed every tick from 2 (cross cancels on 8), U every tick from 9 with L as given.
            var input = t == 1 ? Sim.Press(FighterState.Jab) : t < 9 ? Sim.Press(FighterState.Cross) : Sim.Press(FighterState.LeadHook, body);
            sim.Step(input);
            if (sim.Fighter.ComboName is { } n)
            {
                names.Add((t, n));
            }

            if (sim.Fighter.State == FighterState.LeadHook && sim.Fighter.PhaseFrame == 2 && sim.Fighter.Phase == MovePhase.Startup)
            {
                starts.Add(t);
                Assert.Equal(body ? PunchTarget.Body : PunchTarget.Head, sim.Fighter.Target);
                Assert.Equal(3, sim.Fighter.ChainLength);
            }
        }

        // Cross starts on tick 8 (frame 2), recovery from 8 + (7 - 1) + 3 = tick 17; hook starts there (frame 2); Active on tick 23.
        Assert.Equal(new[] { 17 }, starts);
        Assert.Equal(new[] { (14, "One-Two"), (23, expected) }, names);
    }

    [Fact]
    public void Body_hook_then_head_hook_is_Double_Hook_but_head_then_body_and_body_then_body_are_not()
    {
        var sim = new Sim(TestData.Moves());
        var names = new List<string>();
        var secondStart = 0;
        for (var t = 1; t <= 40; t++)
        {
            sim.Step(t == 1 ? Sim.Press(FighterState.LeadHook, true) : Sim.Press(FighterState.LeadHook, false));
            if (sim.Fighter.ComboName is { } n)
            {
                names.Add($"{t}:{n}");
            }

            if (secondStart == 0 && t > 1 && sim.Fighter.ChainLength == 2)
            {
                secondStart = t;
            }
        }

        Assert.Equal(new[] { "17:Double Hook" }, names);
        Assert.Equal(11, secondStart);

        foreach (var (first, second) in new[] { (false, true), (true, true), (false, false) })
        {
            var s2 = new Sim(TestData.Moves());
            var chainTwo = false;
            var second32 = 0;
            for (var t = 1; t <= 45; t++)
            {
                s2.Step(t == 1 ? Sim.Press(FighterState.LeadHook, first) : Sim.Press(FighterState.LeadHook, second));
                chainTwo |= s2.Fighter.ChainLength >= 2;
                Assert.Null(s2.Fighter.ComboName);
                if (second32 == 0 && t > 1 && s2.Fighter.State == FighterState.LeadHook && s2.Fighter.PhaseFrame == 1 && s2.Fighter.Phase == MovePhase.Startup)
                {
                    second32 = t;
                }
            }

            Assert.False(chainTwo, $"hook({first}) then hook({second}) chained");
            Assert.Equal(32, second32);
        }
    }

    [Fact]
    public void A_rear_hook_after_a_cross_never_cancels_even_with_every_target_and_the_gap_between_is_always_a_full_wait()
    {
        foreach (var body in new[] { false, true })
        {
            var (_, all) = Mash(FighterState.Cross, body, FighterState.RearHook, body);
            var s = StartsOnly(all);
            Assert.Equal((31, FighterState.RearHook, 1, 1), s[1]);
        }
    }

    [Fact]
    public void A_hook_after_a_slip_fires_on_the_first_counter_tick_whether_pressed_early_or_late()
    {
        // slip started tick 1: startup 3, Active frame 7 = tick 3 + 7 = 10 is the first counter tick.
        foreach (var hook in new[] { FighterState.LeadHook, FighterState.RearHook })
        {
            foreach (var slip in new[] { FighterState.SlipLeft, FighterState.SlipRight })
            {
                for (var press = 2; press <= 24; press++)
                {
                    var sim = new Sim(TestData.Moves());
                    var firstHook = 0;
                    for (var t = 1; t <= 40; t++)
                    {
                        sim.Step(t == 1 ? Sim.Press(slip) : t == press ? Sim.Press(hook) : default);
                        if (firstHook == 0 && sim.Fighter.State == hook)
                        {
                            firstHook = t;
                            Assert.False(sim.Fighter.IsEvading);
                            Assert.Equal(1, sim.Fighter.ChainLength);
                            Assert.Equal(1, sim.Fighter.PhaseFrame);
                        }
                    }

                    Assert.Equal(Math.Max(press, 10), firstHook);
                }
            }
        }
    }

    [Fact]
    public void Mashing_U_from_idle_gives_one_hook_every_21_plus_10_ticks_and_holding_gives_exactly_one()
    {
        var sim = new Sim(TestData.Moves());
        var starts = new List<int>();
        var prev = FighterState.Idle;
        for (var t = 1; t <= 130; t++)
        {
            sim.Step(Sim.Press(FighterState.LeadHook));
            if (sim.Fighter.State == FighterState.LeadHook && (prev != FighterState.LeadHook || sim.Fighter.PhaseFrame == 1 && sim.Fighter.Phase == MovePhase.Startup))
            {
                starts.Add(t);
            }

            prev = sim.Fighter.State;
        }

        Assert.Equal(new[] { 1, 32, 63, 94, 125 }, starts);

        // A held key is one fresh press (the fresh-press flag is true on tick 1 only).
        var held = new Sim(TestData.Moves());
        var count = 0;
        var wasHook = false;
        for (var t = 1; t <= 120; t++)
        {
            held.Step(t == 1 ? Sim.Press(FighterState.LeadHook) : default);
            var isHook = held.Fighter.State == FighterState.LeadHook;
            if (isHook && !wasHook)
            {
                count++;
            }

            wasHook = isHook;
        }

        Assert.Equal(1, count);
    }

    [Fact]
    public void Hook_reach_and_contact_kind_use_each_hooks_own_reach_in_both_hooks_and_the_roster_gap()
    {
        var moves = TestData.Moves();
        var roster = TestData.Roster();
        foreach (var (hook, reach, kind) in new[] { (FighterState.LeadHook, 0.85, ContactKind.LeadHook), (FighterState.RearHook, 0.96, ContactKind.RearHook) })
        {
            foreach (var (gap, lands) in new[] { (reach, true), (reach - 0.01, true), (reach + 0.01, false), (reach + 0.30, false) })
            {
                if (gap < moves.MinSeparationM)
                {
                    continue;
                }

                var sim = new Sim(moves, gap);
                var contactTick = 0;
                var contacts = 0;
                for (var t = 1; t <= 40; t++)
                {
                    sim.Step(t == 1 ? Sim.Press(hook) : default);
                    if (sim.Fighter.Contact != ContactKind.None)
                    {
                        contacts++;
                        contactTick = t;
                        Assert.Equal(kind, sim.Fighter.Contact);
                    }

                    if (MoveSet.IsPunch(sim.Fighter.State))
                    {
                        Assert.Equal(lands, sim.Fighter.PunchInReach);
                    }
                }

                var firstActive = 1 + moves.Get(hook).StartupFrames;
                Assert.Equal(lands ? 1 : 0, contacts);
                if (lands)
                {
                    Assert.Equal(firstActive, contactTick);
                }
            }
        }

        // The lead hook is shorter than the rear hook, which is shorter than the cross: a gap between them separates them.
        var simMid = new Sim(moves, 0.90);
        simMid.Step(Sim.Press(FighterState.LeadHook));
        for (var t = 0; t < 20; t++)
        {
            simMid.Step();
            Assert.Equal(ContactKind.None, simMid.Fighter.Contact);
        }
    }

    [Fact]
    public void Both_stances_the_lead_hook_is_the_lead_glove_and_the_rear_hook_the_rear_glove_and_the_banner_and_push_in_use_the_spec_mapping()
    {
        Assert.Equal(StanceRules.LeadSide(Stance.Orthodox), StanceRules.PunchSide(FighterState.LeadHook, Stance.Orthodox));
        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.LeadHook, Stance.Orthodox));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.RearHook, Stance.Orthodox));
        Assert.Equal(BodySide.Right, StanceRules.PunchSide(FighterState.LeadHook, Stance.Southpaw));
        Assert.Equal(BodySide.Left, StanceRules.PunchSide(FighterState.RearHook, Stance.Southpaw));

        var banner = new ContactBanner(45);
        banner.Show(ContactKind.LeadHook);
        Assert.Equal("Contact: Lead Hook", banner.Text);
        banner.Show(ContactKind.RearHook);
        Assert.Equal("Contact: Rear Hook", banner.Text);
        banner.Show(ContactKind.Jab);
        Assert.Equal("Contact: Jab", banner.Text);
        banner.Show(ContactKind.Cross);
        Assert.Equal("Contact: Cross", banner.Text);

        // Camera: a hook pushes in by exactly the cross's amount, a jab by the jab's.
        var t = RigKit.Tuning;
        foreach (var (kind, peak) in new[] { (ContactKind.LeadHook, t.PunchIn.CrossM), (ContactKind.RearHook, t.PunchIn.CrossM), (ContactKind.Jab, t.PunchIn.JabM) })
        {
            var rig = RigKit.Settled(-1.5, RigKit.OpponentX);
            var baseDistance = rig.Pose.Distance;
            rig.RegisterContact(kind);
            var attack = RigKit.Ticks(t.PunchIn.AttackSeconds, 0.01);
            CameraPose pose = default;
            for (var i = 0; i < attack; i++)
            {
                pose = rig.Tick(0.01, -1.5, RigKit.OpponentX, RigKit.Wide);
            }

            Assert.Equal(peak, baseDistance - pose.Distance, 9);
        }
    }

    [Fact]
    public void A_hook_reaction_keeps_the_cross_yaw_a_small_pitch_and_every_channel_inside_the_stack_cap_for_any_hook_cross_mix()
    {
        var r = TestData.HitReaction().Reaction;
        Assert.Equal(r.Cross.HeadYawDeg, r.Hook.HeadYawDeg);
        Assert.True(r.Hook.HeadPitchDeg < r.Cross.HeadPitchDeg / 2, "a hook mostly turns the head: pitch small");
        Assert.True(r.Hook.TorsoPitchDeg <= r.Cross.TorsoPitchDeg && r.Hook.RockBackH <= r.Cross.RockBackH);
        Assert.Equal(r.Cross.AttackFrames, r.Hook.AttackFrames);
        Assert.Equal(r.Cross.ReturnFrames, r.Hook.ReturnFrames);

        var rng = new Random(7);
        var kinds = new[] { ContactKind.Jab, ContactKind.Cross, ContactKind.LeadHook, ContactKind.RearHook };
        var parts = new[] { StruckPart.Head, StruckPart.Torso };
        var sides = new[] { BodySide.Left, BodySide.Right };
        for (var run = 0; run < 300; run++)
        {
            var reaction = new HitReaction(r);
            for (var i = 0; i < 300; i++)
            {
                if (rng.NextDouble() < 0.08)
                {
                    reaction.Register(kinds[rng.Next(4)], parts[rng.Next(2)], sides[rng.Next(2)], rng.Next(2) == 0 ? 1 : -1);
                }

                var p = reaction.Step();
                Assert.True(p.HeadPitchDeg <= r.StackCapShare * r.Cross.HeadPitchDeg + 1e-9);
                Assert.True(Math.Abs(p.HeadYawDeg) <= r.StackCapShare * r.Cross.HeadYawDeg + 1e-9);
                Assert.True(p.TorsoPitchDeg <= r.StackCapShare * r.Cross.TorsoPitchDeg + 1e-9);
                Assert.True(p.RockBackH <= r.StackCapShare * r.Cross.RockBackH + 1e-9);
            }
        }
    }
}

/// <summary>
/// QA (issue #27, step 2): AC14 / AC24 for the hooks, found uncovered by the developer's tests (UpperBodyLeanTests runs jab and cross only). On random scripts
/// that include hooks, slips, flow punches and every cancel, in both stances: the smoothed upper-body lean steps by no more than the limit of the full-scale
/// swing on any tick and equals the raw punch lean on the first Active tick of every punch (boxer-footwork AC29 / AC14 of the spec).
/// </summary>
public class QaStep2HookLeanTests
{
    private static readonly FootworkTuning T = TestData.Footwork();
    private static readonly MoveSet Moves = TestData.Moves();
    private static readonly VisualTuning V = Moves.Visual;

    [Theory]
    [InlineData(Stance.Orthodox)]
    [InlineData(Stance.Southpaw)]
    public void The_smoothed_upper_body_lean_reaches_the_raw_lean_by_the_first_active_tick_of_every_punch_and_never_steps_over_the_limit(Stance stance)
    {
        var roster = TestData.Roster();
        var frames = (double)T.Smoothing.UpperBodyFrames;
        var yawLimit = V.UpperYawRangeDeg / frames;
        var rollLimit = 2 * V.SlipLeanDeg / frames;
        var dipLimit = (V.SlipHeadDropH - T.Slip.HipDropH) / frames;
        var pelvisLimit = Math.Abs(T.Cross.HipTurnShare * V.PunchTurnRangeDeg) / T.Smoothing.TransitionFrames;
        var checkedActive = 0;
        var hookActive = 0;
        var slipIntoHook = 0;
        var worstYawGap = 0.0;

        for (var seed = 0; seed < 600; seed++)
        {
            var rng = new Random((seed * 31337) + (stance == Stance.Orthodox ? 1 : 2));
            var fighter = new PlayerFighter(Moves, roster.OpponentX - 1.0, roster.OpponentX);
            var lean = new UpperBodyLean(T, V);
            var fw = new Footwork(T, stance, V.CrossTorsoTurnDeg, V.PunchTurnRangeDeg);
            var prev = default(UpperBodyPose);
            var prevPelvis = 0.0;
            var prevState = FighterState.Idle;
            var origin = FighterState.Idle;
            var body = false;
            for (var t = 1; t <= 500; t++)
            {
                if (rng.NextDouble() < 0.1)
                {
                    body = !body;
                }

                bool sl = false, sr = false, jab = false, cross = false, lh = false, rh = false;
                if (rng.NextDouble() < 0.4)
                {
                    switch (rng.Next(8))
                    {
                        case 0: sl = true; break;
                        case 1: sr = true; break;
                        case 2: jab = true; break;
                        case 3: cross = true; break;
                        case 4:
                        case 5: lh = true; break;
                        default: rh = true; break;
                    }
                }

                fighter.Tick(new FighterInput(0, false, jab, cross, sl, sr, body, lh, rh));
                var blend = PoseBlend.From(fighter, Moves, stance);
                var smoothed = lean.Step(blend);
                var pelvis = fw.Step(0, blend, t).PelvisYawDeg;
                Assert.True(Math.Abs(smoothed.YawDeg - prev.YawDeg) <= yawLimit + 1e-9, $"seed {seed} tick {t}: yaw step {Math.Abs(smoothed.YawDeg - prev.YawDeg):0.000} over {yawLimit:0.000}");
                Assert.True(Math.Abs(smoothed.RollDeg - prev.RollDeg) <= rollLimit + 1e-9, $"seed {seed} tick {t}: roll step");
                Assert.True(Math.Abs(smoothed.DipH - prev.DipH) <= dipLimit + 1e-9, $"seed {seed} tick {t}: dip step");
                Assert.True(Math.Abs(pelvis - prevPelvis) <= pelvisLimit + 1e-9, $"seed {seed} tick {t}: pelvis step {Math.Abs(pelvis - prevPelvis):0.000} over {pelvisLimit:0.000}");

                if (MoveSet.IsPunch(fighter.State) && fighter.Phase == MovePhase.Active && fighter.PhaseFrame == 1)
                {
                    var raw = UpperBodyLean.Raw(blend, V, T.Slip.HipDropH);
                    worstYawGap = Math.Max(worstYawGap, Math.Abs(smoothed.YawDeg - raw.YawDeg));
                    Assert.True(Math.Abs(smoothed.YawDeg - raw.YawDeg) <= 1e-9, $"seed {seed} tick {t} {fighter.State} {stance}: smoothed yaw {smoothed.YawDeg:0.00} vs raw {raw.YawDeg:0.00} on the first Active tick");
                    Assert.True(Math.Abs(smoothed.RollDeg - raw.RollDeg) <= 1e-9, $"seed {seed} tick {t}: roll not at raw");
                    checkedActive++;
                    if (fighter.State is FighterState.LeadHook or FighterState.RearHook)
                    {
                        hookActive++;
                        if (origin is FighterState.SlipLeft or FighterState.SlipRight)
                        {
                            slipIntoHook++;
                        }
                    }
                }

                if (fighter.State != prevState)
                {
                    origin = prevState;
                }

                (prev, prevPelvis, prevState) = (smoothed, pelvis, fighter.State);
            }
        }

        Assert.True(checkedActive > 3000 && hookActive > 1000, $"{checkedActive} punches, {hookActive} hooks checked");
        Assert.True(slipIntoHook > 0, "no slip-to-hook transition was exercised");
    }

    [Fact]
    public void The_full_scale_yaw_is_the_largest_turn_each_way_over_every_punch_and_slip_turn_which_is_50_degrees_with_the_shipped_data()
    {
        var turns = new[] { V.CrossTorsoTurnDeg, V.RearHookTorsoTurnDeg, -V.LeadHookTorsoTurnDeg, V.SlipTurnDeg, -V.SlipTurnDeg };
        Assert.Equal(turns.Max() + -turns.Min(), V.UpperYawRangeDeg, 9);
        Assert.Equal(50.0, V.UpperYawRangeDeg, 9);
        // The pelvis range is over the punch turns only (no slip turn).
        var punchTurns = new[] { V.CrossTorsoTurnDeg, V.RearHookTorsoTurnDeg, -V.LeadHookTorsoTurnDeg, 0.0 };
        Assert.Equal(punchTurns.Max() + -punchTurns.Min(), V.PunchTurnRangeDeg, 9);
    }
}
