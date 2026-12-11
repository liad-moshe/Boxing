using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// QA (issue #27, step 1): an independent re-implementation of the spec's Part S and Part C rules (written from docs/specs/punch-variety-and-pace.md, not
/// from PlayerFighter), run against PlayerFighter on thousands of random input scripts. Timings come from the shipped data; the cancel matrix (C1), the
/// order inside a tick (S) and the combo rules (C2 to C5) are hard-coded here from the spec. Any difference on any tick fails.
/// </summary>
public class QaStep1ReferenceModelTests
{
    private enum K { Idle, GuardRaising, Guarding, Jab, Cross, SlipLeft, SlipRight }

    private sealed class Reference
    {
        private readonly MoveSet _m;
        private readonly bool _punchFromGuard;
        private readonly List<(string Punch, bool Body)> _chain = new();
        private readonly List<(string Name, string[] Punches)> _combos;
        private readonly double _maxX;

        private K _state = K.Idle;
        private int _moveTick;
        private int _guardFrame;
        private readonly bool _namedOnly;
        private readonly int _reset;
        private int _resetLast;
        private int _tick;
        private K? _slot;
        private int _slotTick;
        private bool _slotBody;

        public Reference(MoveSet moves, string movesText, bool punchFromGuard, double startX, double opponentX)
        {
            _m = moves;
            _punchFromGuard = punchFromGuard;
            X = startX;
            _maxX = opponentX - moves.MinSeparationM;
            var root = JsonNode.Parse(movesText)!;
            _namedOnly = root["combo"]!["namedCancelsOnly"]!.GetValue<bool>();
            _reset = root["combo"]!["unnamedResetFrames"]!.GetValue<int>();
            _combos = root["combos"]!["list"]!.AsArray()
                .Select(e => (e!["name"]!.GetValue<string>(), e["punches"]!.AsArray().Select(p => p!.GetValue<string>()).ToArray()))
                .ToList();
        }

        public double X { get; private set; }

        public K State => _state;

        public int MoveTick => _moveTick;

        public int GuardFrame => _guardFrame;

        public int ChainLength => IsPunch(_state) ? _chain.Count : 0;

        public string? Combo { get; private set; }

        private static bool IsPunch(K k) => k is K.Jab or K.Cross;

        private static bool IsSlip(K k) => k is K.SlipLeft or K.SlipRight;

        private static bool Timed(K k) => IsPunch(k) || IsSlip(k);

        private static bool Free(K k) => k is K.Idle or K.GuardRaising or K.Guarding;

        private static FighterState Core(K k) => k switch
        {
            K.Jab => FighterState.Jab,
            K.Cross => FighterState.Cross,
            K.SlipLeft => FighterState.SlipLeft,
            K.SlipRight => FighterState.SlipRight,
            _ => throw new InvalidOperationException(),
        };

        private (int Startup, int Active, int Recovery) Frames(K k)
        {
            var d = _m.Get(Core(k));
            return (d.StartupFrames, d.ActiveFrames, d.RecoveryFrames);
        }

        public (string Phase, int Frame) PhaseInfo()
        {
            if (!Timed(_state))
            {
                return ("None", 0);
            }

            var (s, a, _) = Frames(_state);
            if (_moveTick <= s)
            {
                return ("Startup", _moveTick);
            }

            return _moveTick <= s + a ? ("Active", _moveTick - s) : ("Recovery", _moveTick - s - a);
        }

        private static string Name(K k) => k == K.Jab ? "jab" : "cross";

        private bool Legal(K press, bool body)
        {
            if (_state == K.Idle || _state is K.GuardRaising or K.Guarding)
            {
                if (_state != K.Idle && !IsSlip(press) && !_punchFromGuard)
                {
                    return false;
                }

                // C7 rule 2: inside the reset only a named follow-up of the chain's last punch starts.
                return IsSlip(press) || _tick > _resetLast || FollowUp(_chain[^1].Punch, press, body);
            }

            var (phase, frame) = PhaseInfo();
            if (IsSlip(_state))
            {
                // C1: from the counter window (Active frame >= punchCancelFromActiveFrame) and through Recovery, into punches only.
                var counterFrom = _m.Get(Core(_state)).PunchCancelFromActiveFrame;
                var open = phase == "Recovery" || (phase == "Active" && frame >= counterFrom);
                return open && IsPunch(press);
            }

            if (phase != "Recovery")
            {
                return false;
            }

            return IsSlip(press) || FollowUp(Name(_state), press, body);
        }

        /// <summary>C1 hand rule (jab -> jab, cross; cross -> jab), the chain cap, and with namedCancelsOnly the C7 test: chain + press starts an entry.</summary>
        private bool FollowUp(string from, K press, bool body)
        {
            if (_chain.Count >= _m.MaxChainLength || !(from == "jab" || press == K.Jab))
            {
                return false;
            }

            if (!_namedOnly)
            {
                return true;
            }

            return _combos.Any(c => c.Punches.Length > _chain.Count && Matches(c.Punches, _chain, _chain.Count)
                && StepMatches(c.Punches[_chain.Count], Name(press), body));
        }

        private static bool StepMatches(string step, string punch, bool body)
        {
            var parts = step.Split(':');
            return parts[0] == punch && (parts.Length == 1 || (parts[1] == "body") == body);
        }

        private void Start(K press, bool body)
        {
            _slot = null;
            var inReset = _tick <= _resetLast;
            _resetLast = 0;
            if (IsSlip(press))
            {
                _chain.Clear();
                _state = press;
                _moveTick = 1;
                _guardFrame = 0;
                return;
            }

            if (!IsPunch(_state) && !inReset)
            {
                _chain.Clear();
            }

            _chain.Add((Name(press), body));
            var skip = 0;
            if (_chain.Count >= 2 && _combos.Any(c => c.Punches.Length >= _chain.Count && Matches(c.Punches, _chain, _chain.Count)))
            {
                skip = _m.FlowSkipFrames;
            }

            _state = press;
            _moveTick = 1 + skip;
            _guardFrame = 0;
        }

        private static bool Matches(string[] entry, List<(string Punch, bool Body)> chain, int n)
        {
            for (var i = 0; i < n; i++)
            {
                var parts = entry[i].Split(':');
                if (parts[0] != chain[i].Punch)
                {
                    return false;
                }

                if (parts.Length == 2 && (parts[1] == "body") != chain[i].Body)
                {
                    return false;
                }
            }

            return true;
        }

        private string? Complete()
        {
            string? best = null;
            var bestSpec = -1;
            foreach (var (name, punches) in _combos)
            {
                if (punches.Length != _chain.Count || !Matches(punches, _chain, _chain.Count))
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
            _tick++;

            // (1)
            if (Timed(_state))
            {
                _moveTick++;
                var (s, a, r) = Frames(_state);
                if (_moveTick > s + a + r)
                {
                    if (IsPunch(_state) && _reset > 0)
                    {
                        _resetLast = _tick + _reset - 1; // C7 rule 2: the reset starts on this tick
                    }

                    _state = K.Idle;
                    _moveTick = 0;
                }
            }

            // (2)
            if (Free(_state))
            {
                if (!input.GuardHeld)
                {
                    _state = K.Idle;
                    _guardFrame = 0;
                }
                else if (_state == K.Idle)
                {
                    _state = K.GuardRaising;
                    _guardFrame = 1;
                }
                else if (_state == K.GuardRaising)
                {
                    _guardFrame++;
                    if (_guardFrame > _m.GuardRaiseFrames)
                    {
                        _state = K.Guarding;
                        _guardFrame = 0;
                    }
                }
            }

            // (3a)
            if (_slot is not null && _tick - _slotTick > _m.InputBufferFrames)
            {
                _slot = null;
            }

            // (3b)
            K? press = input.SlipLeftPressed ? K.SlipLeft
                : input.SlipRightPressed ? K.SlipRight
                : input.JabPressed ? K.Jab
                : input.CrossPressed ? K.Cross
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

            // (3c)
            if (!started && _slot is { } w && Legal(w, _slotBody))
            {
                Start(w, _slotBody);
            }

            // (4)
            if (Free(_state))
            {
                var step = Math.Sign(input.MoveAxis) * _m.WalkSpeedMps / _m.TickRate;
                if (_state is K.GuardRaising or K.Guarding)
                {
                    step *= _m.GuardMoveSpeedMultiplier;
                }

                X += step;
            }

            X = Math.Min(Math.Max(X, _m.MinX), _maxX);

            // (5)
            if (IsPunch(_state) && PhaseInfo() is ("Active", 1))
            {
                Combo = Complete();
            }
        }
    }

    private static FighterInput RandomInput(Random rng, ref bool guard, ref bool body, ref int axis)
    {
        if (rng.NextDouble() < 0.06)
        {
            guard = !guard;
        }

        if (rng.NextDouble() < 0.12)
        {
            body = !body;
        }

        if (rng.NextDouble() < 0.08)
        {
            axis = rng.Next(-1, 2);
        }

        bool sl = false, sr = false, jab = false, cross = false;
        if (rng.NextDouble() < 0.22)
        {
            switch (rng.Next(4))
            {
                case 0: sl = true; break;
                case 1: sr = true; break;
                case 2: jab = true; break;
                default: cross = true; break;
            }

            if (rng.NextDouble() < 0.15)
            {
                // A second, simultaneous press: only the highest priority may count.
                switch (rng.Next(4))
                {
                    case 0: sl = true; break;
                    case 1: sr = true; break;
                    case 2: jab = true; break;
                    default: cross = true; break;
                }
            }
        }

        return new FighterInput(axis, guard, jab, cross, sl, sr, body);
    }

    // shipped = the C7 rules as shipped (named cancels only, reset 10); false = the pre-fix step-1 rules (the switched-off copy), so both are pinned.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void PlayerFighter_equals_an_independent_spec_model_on_random_scripts(bool punchFromGuard, bool shipped)
    {
        var movesText = TestData.Edited(r =>
        {
            r["guard"]!["punchFromGuard"] = punchFromGuard;
            if (!shipped)
            {
                r["combo"]!["namedCancelsOnly"] = false;
                r["combo"]!["unnamedResetFrames"] = 0;
            }
        });
        var roster0 = TestData.Roster();
        var moves = MoveSet.Parse(movesText, roster0.PlayerX, roster0.OpponentX);
        var roster = TestData.Roster();
        var compared = 0;
        var chainsOfFour = 0;
        var combosSeen = new HashSet<string>();
        var flowStarts = 0;
        var graceStarts = 0;

        for (var seed = 0; seed < 1500; seed++)
        {
            var rng = new Random(seed * 7919 + (punchFromGuard ? 1 : 2));
            var startX = roster.PlayerX + (seed % 5) * 0.1;
            var fighter = new PlayerFighter(moves, startX, roster.OpponentX);
            var model = new Reference(moves, movesText, punchFromGuard, startX, roster.OpponentX);
            bool guard = false, body = false;
            var axis = 0;
            for (var t = 1; t <= 400; t++)
            {
                var input = RandomInput(rng, ref guard, ref body, ref axis);
                var wasFree = fighter.State is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding;
                fighter.Tick(input);
                model.Tick(input);

                var ctx = $"seed {seed}, tick {t}, pfg {punchFromGuard}";
                Assert.True(model.State.ToString() == fighter.State.ToString(), $"{ctx}: state model {model.State} vs fighter {fighter.State}");
                var (phase, frame) = model.PhaseInfo();
                Assert.True(phase == fighter.Phase.ToString(), $"{ctx}: phase model {phase} vs fighter {fighter.Phase}");
                Assert.True(frame == fighter.PhaseFrame, $"{ctx}: phase frame model {frame} vs fighter {fighter.PhaseFrame}");
                Assert.True(model.ChainLength == fighter.ChainLength, $"{ctx}: chain model {model.ChainLength} vs fighter {fighter.ChainLength}");
                Assert.True(model.Combo == fighter.ComboName, $"{ctx}: combo model '{model.Combo}' vs fighter '{fighter.ComboName}'");
                Assert.True(model.GuardFrame == fighter.GuardFrame, $"{ctx}: guard frame model {model.GuardFrame} vs fighter {fighter.GuardFrame}");
                Assert.True(Math.Abs(model.X - fighter.X) < 1e-9, $"{ctx}: X model {model.X} vs fighter {fighter.X}");
                Assert.Equal(model.State == K.Guarding, fighter.IsBlocking);
                Assert.Equal(model.State is K.SlipLeft or K.SlipRight && phase == "Active", fighter.IsEvading);
                if (wasFree && fighter.State is FighterState.Jab or FighterState.Cross && fighter.ChainLength >= 2)
                {
                    graceStarts++;
                }

                if (fighter.ChainLength == 4)
                {
                    chainsOfFour++;
                }

                if (fighter.ComboName is { } name)
                {
                    combosSeen.Add(name);
                }

                if (fighter.State is FighterState.Jab or FighterState.Cross && fighter.Phase == MovePhase.Startup && fighter.PhaseFrame == 1 + moves.FlowSkipFrames && fighter.ChainLength >= 2)
                {
                    flowStarts++;
                }

                compared++;
            }
        }

        // The scripts must actually exercise the rules (otherwise "equal" proves nothing).
        Assert.True(shipped ? chainsOfFour == 0 : chainsOfFour > 100, $"{chainsOfFour} ticks at chain length 4 (shipped rules: never, the longest entry is 3)");
        Assert.True(shipped ? graceStarts > 20 : graceStarts == 0, $"{graceStarts} named follow-ups started inside the reset");
        Assert.True(flowStarts > 100, $"only {flowStarts} flow-punch start ticks");
        Assert.True(combosSeen.Count >= 6, $"only {combosSeen.Count} distinct combos seen: {string.Join(", ", combosSeen)}");
        Assert.Equal(600_000, compared);
    }

    // Step 2 and 3 data must stay inert: no hook or uppercut combo ever reports, and no move other than the four step-1 moves ever starts.
    [Fact]
    public void Step_two_and_three_combo_entries_and_moves_stay_inert()
    {
        var moves = TestData.Moves();
        Assert.Equal(15, moves.Combos.Entries.Count);
        var roster = TestData.Roster();
        var fighter = new PlayerFighter(moves, roster.PlayerX, roster.OpponentX);
        var rng = new Random(12345);
        bool guard = false, body = false;
        var axis = 0;
        var names = new HashSet<string>();
        for (var t = 0; t < 100_000; t++)
        {
            fighter.Tick(RandomInput(rng, ref guard, ref body, ref axis));
            Assert.True(fighter.State is FighterState.Idle or FighterState.GuardRaising or FighterState.Guarding or FighterState.Jab or FighterState.Cross or FighterState.SlipLeft or FighterState.SlipRight);
            if (fighter.ComboName is { } n)
            {
                names.Add(n);
            }
        }

        var allowed = new[]
        {
            "One-Two", "Double Jab", "Double Jab, Cross", "Body Jab, Cross to the Head", "One-Two-Jab",
            "Jab to the Head, Jab to the Body", "Jab to the Body, Jab to the Head", "Jab, Cross to the Body, Jab",
        };
        Assert.All(names, n => Assert.Contains(n, allowed));
        Assert.Equal(allowed.Length, names.Count);
    }

    [Fact]
    public void Shipped_step_one_numbers_are_the_spec_values()
    {
        var m = TestData.Moves();
        Assert.Equal((5, 2, 7), (m.Get(FighterState.Jab).StartupFrames, m.Get(FighterState.Jab).ActiveFrames, m.Get(FighterState.Jab).RecoveryFrames));
        Assert.Equal((7, 3, 10), (m.Get(FighterState.Cross).StartupFrames, m.Get(FighterState.Cross).ActiveFrames, m.Get(FighterState.Cross).RecoveryFrames));
        foreach (var s in new[] { FighterState.SlipLeft, FighterState.SlipRight })
        {
            Assert.Equal((3, 12, 9, 7), (m.Get(s).StartupFrames, m.Get(s).ActiveFrames, m.Get(s).RecoveryFrames, m.Get(s).PunchCancelFromActiveFrame));
        }

        Assert.Equal(8, m.InputBufferFrames);
        Assert.Equal(4, m.MaxChainLength);
        Assert.Equal(1, m.FlowSkipFrames);
        Assert.Equal(60, m.ComboLabelFrames);
        Assert.True(m.PunchFromGuard);
        Assert.Equal(2.0, m.WalkSpeedMps);
        Assert.Equal(3, m.GuardRaiseFrames);
    }
}
