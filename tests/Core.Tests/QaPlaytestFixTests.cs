using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Boxing.Core.Tests;

/// <summary>
/// QA acceptance tests for the playtest fix of issue #21 (PR #23, AC18 of docs/specs/punch-contact.md). The contact gaps are NOT taken from the
/// developer's formula: they are measured by driving a real <see cref="PlayerFighter"/> with key presses and reading the tick of each Contact.
/// </summary>
public class QaPlaytestFixTests
{
    private const double Gap = 0.9;
    private readonly ITestOutputHelper _output;
    private static readonly HitReactionTuning Tuning = TestData.HitReaction();
    private static readonly FighterRoster Roster = TestData.Roster();
    private static readonly MoveSet Moves = TestData.Moves();

    public QaPlaytestFixTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static PunchReaction Peaks(ContactKind kind) => kind == ContactKind.Jab ? Tuning.Reaction.Jab : Tuning.Reaction.Cross;

    private static double[] Channels(ReactionPose p) => new[] { p.HeadPitchDeg, Math.Abs(p.HeadYawDeg), p.TorsoPitchDeg, p.RockBackH };

    private static double[] PeakChannels(PunchReaction p) => new[] { p.HeadPitchDeg, p.HeadYawDeg, p.TorsoPitchDeg, p.RockBackH };

    private static FighterInput Press(ContactKind kind) => kind == ContactKind.Jab ? new FighterInput(JabPressed: true) : new FighterInput(CrossPressed: true);

    /// <summary>The last tick (zero-based, from the first punch's press) on which the second punch can still cancel the first one's Recovery: its last Recovery tick.</summary>
    private static int MaxDelay(ContactKind first) => Moves.Get(first == ContactKind.Jab ? FighterState.Jab : FighterState.Cross).RecoveryFrames - 1;

    /// <summary>The flow skip the second punch gets after the first (issue #27): only a cross cancelled out of a jab is a named combination (One-Two).</summary>
    private static int Skip(ContactKind first) => first == ContactKind.Jab ? Moves.FlowSkipFrames : 0;

    /// <summary>Runs a fresh fighter: kind1 pressed on tick 0, then kind2 pressed on the first tick at or after (earliest accepted + extra). Returns the contact ticks.</summary>
    private static (int Press2, int Contact1, int Contact2) Combo(ContactKind first, ContactKind second, int extraDelay, bool earliestOnly = false) =>
        ComboAt(first, second, Earliest(first, second) + (earliestOnly ? 0 : extraDelay));

    /// <summary>The earliest tick (zero-based) on which the second press starts the second punch (the first punch's first Recovery tick; buffering does not change it).</summary>
    private static int Earliest(ContactKind first, ContactKind second)
    {
        var earliest = -1;
        for (var t = 1; t < 200 && earliest < 0; t++)
        {
            var f = new PlayerFighter(Moves, Roster.OpponentX - Gap, Roster.OpponentX);
            for (var i = 0; i <= t; i++)
            {
                f.Tick(i == 0 ? Press(first) : i == t ? Press(second) : default);
            }

            if (f.ChainLength >= 2 && f.State == (second == ContactKind.Jab ? FighterState.Jab : FighterState.Cross))
            {
                earliest = t;
            }
        }

        Assert.True(earliest > 0, "the second punch is never accepted");
        return earliest;
    }

    /// <summary>Runs a fresh fighter: kind1 pressed on tick 0, kind2 pressed on tick <paramref name="press2"/>. Returns the contact ticks.</summary>
    private static (int Press2, int Contact1, int Contact2) ComboAt(ContactKind first, ContactKind second, int press2)
    {
        var g = new PlayerFighter(Moves, Roster.OpponentX - Gap, Roster.OpponentX);
        var contacts = new List<int>();
        for (var i = 0; i < press2 + 60; i++)
        {
            g.Tick(i == 0 ? Press(first) : i == press2 ? Press(second) : default);
            if (g.Contact != ContactKind.None)
            {
                contacts.Add(i);
            }
        }

        Assert.Equal(2, contacts.Count);
        return (press2, contacts[0], contacts[1]);
    }

    /// <summary>Value of the first reaction on the tick before the second contact (contact registered at tick c1, first Step on tick c1 or c1 + 1 when the opponent processes late).</summary>
    private static double[] ResidualBeforeSecondContact(ContactKind first, BodySide side, int gap, int latencyTicks)
    {
        var r = new HitReaction(Tuning.Reaction);
        r.Register(first, StruckPart.Head, side, 1);
        ReactionPose before = default;
        var steps = gap - latencyTicks;
        for (var t = 0; t < steps; t++)
        {
            before = r.Step();
        }

        return Channels(before);
    }

    public static IEnumerable<object[]> Scenarios()
    {
        foreach (var side in new[] { BodySide.Left, BodySide.Right })
        {
            yield return new object[] { ContactKind.Jab, ContactKind.Cross, side };
            yield return new object[] { ContactKind.Jab, ContactKind.Jab, side }; // playtest fix 1: a cross is no longer followed by a jab (C7); the named pairs are One-Two and Double Jab
        }
    }

    // AC18 cases (a) to (d): the first reaction is still at least 20 percent of its peak on the tick before the second contact, with the gaps
    // measured from a real PlayerFighter at the earliest accepted second press and at every whole delay after it while the first punch is still in Recovery (issue #27: 0 to recovery - 1).
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_gap_measured_from_real_key_presses_leaves_the_first_reaction_at_20_percent_or_more(ContactKind first, ContactKind second, BodySide side)
    {
        var maxDelay = MaxDelay(first);
        var peaks = PeakChannels(Peaks(first));
        var gaps = new List<int>();
        for (var d = 0; d <= maxDelay; d++)
        {
            var (press2, c1, c2) = Combo(first, second, d);
            gaps.Add(c2 - c1);
            foreach (var latency in new[] { 0, 1 })
            {
                var now = ResidualBeforeSecondContact(first, side, c2 - c1, latency);
                for (var i = 0; i < 4; i++)
                {
                    Assert.True(now[i] >= 0.2 * peaks[i], $"{first} then {second}, press2 on tick {press2} (d={d}, latency {latency}): contacts {c2 - c1} ticks apart, channel {i} = {now[i]:0.0000} of peak {peaks[i]}");
                }
            }
        }

        // (a) / (c): the earliest accepted press; (b) / (d): natural pace is the later gaps.
        _output.WriteLine($"{first} then {second} ({side}): contact gaps {gaps[0]} (earliest) to {gaps[^1]} ticks = {gaps[0] / 60.0:0.00} to {gaps[^1] / 60.0:0.00} s");
        var firstMove = Moves.Get(first == ContactKind.Jab ? FighterState.Jab : FighterState.Cross);
        var secondMove = Moves.Get(second == ContactKind.Jab ? FighterState.Jab : FighterState.Cross);
        var lowest = firstMove.ActiveFrames + secondMove.StartupFrames - Skip(first);
        Assert.Equal((lowest, lowest + firstMove.RecoveryFrames - 1), (gaps[0], gaps[^1]));
    }

    // The measured gaps must equal what the spec formula says (an independent check of the formula, not only of the thresholds).
    [Fact]
    public void Measured_gaps_equal_the_spec_formula_from_player_moves()
    {
        var jab = Moves.Get(FighterState.Jab);
        var cross = Moves.Get(FighterState.Cross);
        for (var d = 0; d <= MaxDelay(ContactKind.Jab); d++)
        {
            var (_, c1, c2) = Combo(ContactKind.Jab, ContactKind.Cross, d);
            Assert.Equal(jab.ActiveFrames + cross.StartupFrames - Moves.FlowSkipFrames + d, c2 - c1);
        }

        for (var d = 0; d <= MaxDelay(ContactKind.Jab); d++)
        {
            var (_, c1, c2) = Combo(ContactKind.Jab, ContactKind.Jab, d);
            Assert.Equal(jab.ActiveFrames + jab.StartupFrames - Moves.FlowSkipFrames + d, c2 - c1);
        }
    }

    // Playtest items 3a and 3b as reworded: J then K a quarter second (15 ticks) apart; K, wait until the arm is back (cross over), then J 15 ticks later.
    [Fact]
    public void The_reworded_playtest_item_3_presses_land_on_a_running_reaction()
    {
        // 3a: K pressed 15 ticks (0.25 s) after J (the jab is over by then at the #27 pace, so the cross is a plain, unchained one).
        var (p2a, a1, a2) = ComboAt(ContactKind.Jab, ContactKind.Cross, 15);
        Assert.Equal(15, p2a);
        var gapA = a2 - a1;
        var jabLeft = ResidualBeforeSecondContact(ContactKind.Jab, BodySide.Left, gapA, 1);
        var jabPeaks = PeakChannels(Peaks(ContactKind.Jab));
        var shareA = Enumerable.Range(0, 4).Min(i => jabLeft[i] / jabPeaks[i]);
        _output.WriteLine($"3a: J then K 15 ticks apart -> contacts {gapA} ticks apart ({gapA / 60.0:0.00} s); jab reaction left at 2nd contact (latency 1): {shareA:P0}");
        Assert.True(shareA >= 0.2);

        // 3b: K, wait for the arm to return (K is over after TotalFrames ticks = first free tick), then J 15 ticks later => press J at TotalFrames + 15.
        var cross = Moves.Get(FighterState.Cross);
        var (p2b, b1, b2) = ComboAt(ContactKind.Cross, ContactKind.Jab, cross.TotalFrames + 15);
        Assert.Equal(cross.TotalFrames + 15, p2b);
        var gapB = b2 - b1;
        var crossLeft = ResidualBeforeSecondContact(ContactKind.Cross, BodySide.Right, gapB, 1);
        var crossPeaks = PeakChannels(Peaks(ContactKind.Cross));
        var shareB = Enumerable.Range(0, 4).Min(i => crossLeft[i] / crossPeaks[i]);
        _output.WriteLine($"3b: K, J pressed on tick {p2b} ({p2b / 60.0:0.00} s after the K) -> contacts {gapB} ticks apart ({gapB / 60.0:0.00} s); cross reaction left at 2nd contact (latency 1): {shareB:P0}");
        Assert.True(shareB >= 0.2);
    }

    // Stacking at those gaps: no dip, never above the cap, the second hit starts from the residual (no restart from neutral).
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_second_hit_adds_to_the_running_reaction_without_a_dip_and_stays_under_the_cap(ContactKind first, ContactKind second, BodySide side)
    {
        var maxDelay = MaxDelay(first);
        var cross = Tuning.Reaction.Cross;
        var caps = new[] { Tuning.Reaction.StackCapShare * cross.HeadPitchDeg, Tuning.Reaction.StackCapShare * cross.HeadYawDeg, Tuning.Reaction.StackCapShare * cross.TorsoPitchDeg, Tuning.Reaction.StackCapShare * cross.RockBackH };
        for (var d = 0; d <= maxDelay; d++)
        {
            var (_, c1, c2) = Combo(first, second, d);
            var gap = c2 - c1;
            var r = new HitReaction(Tuning.Reaction);
            r.Register(first, StruckPart.Head, side, 1);
            var before = new double[4];
            for (var t = 0; t < gap; t++)
            {
                before = Channels(r.Step());
            }

            // The second punch is thrown with the other glove (the real one-two / cross-jab), so the glove side flips.
            r.Register(second, StruckPart.Head, side == BodySide.Left ? BodySide.Right : BodySide.Left, 1);
            var previous = before;
            var s = Peaks(second);
            var length = s.AttackFrames + s.HoldFrames + s.ReturnFrames;
            for (var t = 0; t < length + 2; t++)
            {
                var now = Channels(r.Step());
                for (var i = 0; i < 4; i++)
                {
                    Assert.True(now[i] <= caps[i] + 1e-9, $"{first}+{second} d={d}: channel {i} above the cap");
                    if (i != 1 && t < s.AttackFrames)
                    {
                        // pitch, torso, rock: they stack, so they never fall below the value before the second contact while rising.
                        Assert.True(now[i] >= previous[i] - 1e-9, $"{first}+{second} d={d} tick {t}: channel {i} dipped {previous[i]:0.0000} -> {now[i]:0.0000}");
                    }

                    previous[i] = now[i];
                }
            }

            Assert.False(r.IsActive);
        }
    }

    // A lone jab and a lone cross end at exactly 0 after attack + hold + return ticks (and not before), within the AC18 ceilings.
    [Theory]
    [InlineData(ContactKind.Jab, 32, 36)]
    [InlineData(ContactKind.Cross, 56, 60)]
    public void A_lone_punch_settles_at_exactly_zero_on_its_last_tick_and_inside_the_ceiling(ContactKind kind, int expectedTotal, int ceiling)
    {
        var p = Peaks(kind);
        Assert.Equal(expectedTotal, p.AttackFrames + p.HoldFrames + p.ReturnFrames);
        var r = new HitReaction(Tuning.Reaction);
        r.Register(kind, StruckPart.Head, BodySide.Left, 1);
        var poses = new List<ReactionPose>();
        for (var t = 0; t < ceiling; t++)
        {
            poses.Add(r.Step());
        }

        Assert.All(Channels(poses[expectedTotal - 2]), v => Assert.True(v > 0));
        Assert.Equal(new double[] { 0, 0, 0, 0 }, Channels(poses[expectedTotal - 1]));
        Assert.False(r.IsActive);
        for (var t = expectedTotal - 1; t < ceiling; t++)
        {
            Assert.Equal(new double[] { 0, 0, 0, 0 }, Channels(poses[t]));
        }

        // Visibly at guard: first tick where every channel is below 10 percent of peak.
        var peaks = PeakChannels(p);
        var visible = Enumerable.Range(0, ceiling).First(t => Enumerable.Range(0, 4).All(i => Channels(poses[t])[i] < 0.1 * peaks[i] && t > p.AttackFrames));
        _output.WriteLine($"{kind}: exactly 0 after {expectedTotal} ticks = {expectedTotal / 60.0:0.00} s; every channel below 10 percent of peak from tick {visible + 1} = {(visible + 1) / 60.0:0.00} s");
    }

    // Peaks, attack frames, stack cap and ceiling are the ones shipped at ef32bb3 (the first QA PASS): pinned literally.
    [Fact]
    public void Peaks_attack_frames_stack_cap_and_ceiling_are_unchanged_since_the_first_qa_pass()
    {
        Assert.Equal(12, Tuning.Reaction.Jab.HeadPitchDeg);
        Assert.Equal(4.5, Tuning.Reaction.Jab.HeadYawDeg);
        Assert.Equal(4, Tuning.Reaction.Jab.TorsoPitchDeg);
        Assert.Equal(0.012, Tuning.Reaction.Jab.RockBackH);
        Assert.Equal(4, Tuning.Reaction.Jab.AttackFrames);
        Assert.Equal(20, Tuning.Reaction.Cross.HeadPitchDeg);
        Assert.Equal(8, Tuning.Reaction.Cross.HeadYawDeg);
        Assert.Equal(8, Tuning.Reaction.Cross.TorsoPitchDeg);
        Assert.Equal(0.025, Tuning.Reaction.Cross.RockBackH);
        Assert.Equal(6, Tuning.Reaction.Cross.AttackFrames);
        Assert.Equal(1.3, Tuning.Reaction.StackCapShare);
        Assert.Equal(0.25, Tuning.Reaction.MaxHeadDisplacementM);
        Assert.Equal(0.25, Tuning.Reaction.BodyHitHeadShare);
    }

    // Design notes ask QA to check AC7 with the new residuals: a punch thrown while the struck body is still displaced by the (now longer) reaction,
    // on every tick of the second punch (not only the first 12 ticks of each reaction), at every 2 cm gap that lets both punches land.
    // The glove must never be inside the displaced surface by more than the tolerance, and a plan that is not capped must touch at the contact tick.
    [Theory]
    [InlineData(ContactKind.Jab, ContactKind.Cross)]
    [InlineData(ContactKind.Cross, ContactKind.Jab)]
    public void The_second_punch_never_enters_the_surface_displaced_by_the_running_reaction(ContactKind first, ContactKind second)
    {
        var firstMove = Moves.Get(first == ContactKind.Jab ? FighterState.Jab : FighterState.Cross);
        var secondMove = Moves.Get(second == ContactKind.Jab ? FighterState.Jab : FighterState.Cross);
        var maxDelay = MaxDelay(first);
        var skip = Skip(first);
        var checkedTicks = 0;
        var capped = 0;
        var worstInside = double.NegativeInfinity;
        var worstShort = 0.0;
        var worstShortBody = 0.0;
        foreach (var attacker in Roster.Fighters)
        {
            foreach (var struck in Roster.Fighters)
            {
                var surface = BodySurface.Build(Roster.Body, struck.Look, Roster.BaseHeight, Roster.BaseWidth);
                var hStruck = Roster.BaseHeight * struck.Look.HeightScale;
                foreach (var stance in new[] { Stance.Orthodox, Stance.Southpaw })
                {
                    var side = StanceRules.PunchSide(second == ContactKind.Jab ? FighterState.Jab : FighterState.Cross, stance);
                    var (arm, pivot) = PunchContactTests.Rest(attacker, side);
                    var contact = new PunchContact(Tuning.Contact, Tuning.Aim, surface, 1, pivot);
                    var upper = new UpperState(second == ContactKind.Cross ? Moves.Visual.CrossTorsoTurnDeg * StanceRules.MirrorSign(stance) : 0, default);
                    for (var d = 0; d <= maxDelay; d += 3)
                    {
                        var g = firstMove.ActiveFrames + secondMove.StartupFrames - skip + d;

                        // Struck-pose timeline: first contact at tick 0, second at tick g. pose[T] is the pose the attacker reads on global tick T.
                        var reaction = new HitReaction(Tuning.Reaction);
                        reaction.Register(first, StruckPart.Head, BodySide.Left, 1);
                        var press2 = g - (secondMove.StartupFrames - skip);
                        var poses = new List<StruckPose>();
                        for (var t = 0; t < g + secondMove.TotalFrames + 1; t++)
                        {
                            if (t == g)
                            {
                                reaction.Register(second, StruckPart.Head, BodySide.Right, 1);
                            }

                            var read = reaction.Step();
                            poses.Add(new StruckPose(-read.RockBackH * hStruck, 0, read.TorsoPitchDeg, read.HeadPitchDeg));
                        }

                        // Head-reach check (Design 3a) at the tick the second punch starts, against the pose it sees then.
                        var headLimit = contact.HeadReachLimit(arm, poses[Math.Max(0, press2)], upper, Moves.MinSeparationM, secondMove.ReachM);
                        foreach (var target in new[] { PunchTarget.Head, PunchTarget.Body })
                        {
                            foreach (var cm in Enumerable.Range(0, 100).Select(i => (int)Math.Round(Moves.MinSeparationM * 100) + (i * 8)).Where(c => c <= (int)Math.Round(secondMove.ReachM * 100)).Append((int)Math.Round(secondMove.ReachM * 100) - 1))
                            {
                                var gap = cm / 100.0;
                                if (target == PunchTarget.Head && gap > headLimit + 1e-9)
                                {
                                    continue;
                                }

                                var blends = Blends(second, stance, gap).Skip(skip).ToList(); // a flow punch starts part-way through its startup
                                for (var m = 1; m <= blends.Count; m++)
                                {
                                    var pose = poses[Math.Max(0, press2 + m - 1)];
                                    var plan = contact.Plan(arm, gap, pose, upper, target);
                                    var amount = blends[m - 1].Amount;
                                    var local = contact.Pose(arm, plan.TravelM, plan.Stretch, amount, plan.LeanDeg, upper.YawDeg * (second == ContactKind.Cross ? amount : 0), default, plan.AimDyM, new Clearance(gap, pose));
                                    var front = PunchContact.GloveFront(arm, local);
                                    var centre = PunchContact.GloveCentre(arm, local);
                                    var surfaceF = gap - HeadBodyPunchTests.Deepest(surface, centre.Y, pose);
                                    var inside = front.X - surfaceF;
                                    worstInside = Math.Max(worstInside, inside);
                                    checkedTicks++;
                                    Assert.True(inside <= Tuning.Contact.PenetrationToleranceM, $"{attacker.Id}->{struck.Id} {first}+{second} {stance} {target} d={d} gap {gap:0.00} move tick {m}: glove {inside:0.0000} m inside the displaced surface");
                                    if (blends[m - 1].Contact)
                                    {
                                        // A Head punch the check let land may stop short by at most aim.maxShortfallM (idle bounce, last ticks of the rise).
                                        var own = front.X - (gap - TargetDepth(surface, target, centre.Y, pose));
                                        if (plan.Capped)
                                        {
                                            capped++;
                                            if (target == PunchTarget.Head)
                                            {
                                                worstShort = Math.Max(worstShort, -own);
                                            }
                                            else
                                            {
                                                worstShortBody = Math.Max(worstShortBody, -own);
                                            }

                                            // A Head punch the check let land stays within aim.maxShortfallM. A Body punch on a surface still rocking back may stop short by at most the torso's own displacement behind rest at this tick plus the touch tolerance (and never more than maxHeadDisplacementM plus the touch tolerance); with no displacement it must touch.
                                            var displacement = target == PunchTarget.Body ? Math.Max(0, surface.Depth(StruckPart.Torso, centre.Y, default) - surface.Depth(StruckPart.Torso, centre.Y, pose)) : 0.0;
                                            var bound = target == PunchTarget.Head ? Tuning.Aim.MaxShortfallM : Math.Min(displacement, Tuning.Reaction.MaxHeadDisplacementM) + Tuning.Contact.TouchToleranceM;
                                            Assert.True(-own <= bound, $"{attacker.Id}->{struck.Id} {first}+{second} {stance} {target} d={d} gap {gap:0.00}: contact tick {-own:0.0000} m short, bound {bound:0.0000} m (torso displacement {displacement:0.0000} m)");
                                        }
                                        else
                                        {
                                            Assert.True(Math.Abs(own) <= Tuning.Contact.TouchToleranceM, $"{attacker.Id}->{struck.Id} {first}+{second} {stance} {target} d={d} gap {gap:0.00}: contact tick {own:0.0000} m off (centreY {centre.Y:0.000} span {surface.Span(target.Part(), pose)} deepest {HeadBodyPunchTests.Deepest(surface, centre.Y, pose):0.000} target {TargetDepth(surface, target, centre.Y, pose):0.000} plan lean {plan.LeanDeg:0.0} stretch {plan.Stretch:0.000} pose {pose} m {m})");
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        _output.WriteLine($"{first} then {second}: {checkedTicks} glove ticks checked; worst glove-inside {worstInside:0.0000} m (tolerance {Tuning.Contact.PenetrationToleranceM}); capped contact ticks {capped} (Head: glove stops short by at most {worstShort:0.0000} m, ceiling {Tuning.Aim.MaxShortfallM}; Body on a displaced surface: at most {worstShortBody:0.0000} m)");
        Assert.True(checkedTicks > 1000);
    }

    private static double TargetDepth(BodySurface surface, PunchTarget target, double y, StruckPose pose) => surface.Depth(target.Part(), y, pose);

    private static List<(double Amount, bool Contact)> Blends(ContactKind kind, Stance stance, double gap)
    {
        var f = new PlayerFighter(Moves, Roster.OpponentX - gap, Roster.OpponentX);
        var state = kind == ContactKind.Jab ? FighterState.Jab : FighterState.Cross;
        var side = StanceRules.PunchSide(state, stance);
        var list = new List<(double, bool)>();
        for (var i = 0; i < Moves.Get(state).TotalFrames; i++)
        {
            f.Tick(i == 0 ? Press(kind) : default);
            var pose = PoseBlend.From(f, Moves, stance);
            list.Add((side == BodySide.Left ? pose.LeftExtend : pose.RightExtend, f.Contact != ContactKind.None));
        }

        return list;
    }
}
