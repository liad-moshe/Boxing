using System;
using System.Collections.Generic;
using Xunit;

namespace Boxing.Core.Tests;

/// <summary>
/// AC25 (issue #18, narrow-window fallback): at 4:3 and 1:1 the both-in-frame limit is infeasible once the gap is large; the camera
/// then centres on the middle of the two boxers instead of skipping the limit, so X is continuous and never faster than the walk.
/// </summary>
public class CameraNarrowWindowTests
{
    private static readonly CameraTuning T = RigKit.Tuning;
    private const double Dt = RigKit.Dt;

    public static IEnumerable<object[]> NarrowAspects() => new[] { new object[] { 4.0 / 3.0 }, new object[] { 1.0 } };

    // Own formula, independent of the rig: visible width at the fight plane in Follow.
    private static double Width(double aspect) => 2 * Math.Tan(T.Intro.EndFovDeg * Math.PI / 360.0) * T.Intro.EndDistanceM * aspect;

    private static bool Feasible(double p, double o, double aspect) => Math.Abs(o - p) + (2 * T.Follow.EdgeMarginM) <= Width(aspect);

    /// <summary>ring.playerX to movement.minX, on to the minimum-separation point, and back to movement.minX.</summary>
    private static IEnumerable<double> Walk()
    {
        var moves = TestData.Moves();
        var o = RigKit.OpponentX;
        var x = RigKit.PlayerStartX;
        foreach (var target in new[] { moves.MinX, o - moves.MinSeparationM, moves.MinX })
        {
            while (Math.Abs(x - target) > 1e-12)
            {
                x = RigKit.Step(x, target);
                yield return x;
            }
        }
    }

    [Theory]
    [MemberData(nameof(NarrowAspects))]
    public void Feasible_ticks_keep_both_roots_inside_the_margins_and_infeasible_ticks_centre_on_the_middle(double aspect)
    {
        var o = RigKit.OpponentX;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var feasibleTicks = 0;
        var infeasibleTicks = 0;
        foreach (var p in Walk())
        {
            var pose = rig.Tick(Dt, p, o, aspect);
            if (Feasible(p, o, aspect))
            {
                feasibleTicks++;
                var half = (RigKit.Width(pose, aspect) / 2) - T.Follow.EdgeMarginM;
                Assert.True(Math.Abs(p - pose.X) <= half + 1e-9, $"player outside the margin at X {p:0.000}, aspect {aspect:0.00}");
                Assert.True(Math.Abs(o - pose.X) <= half + 1e-9, $"opponent outside the margin at player X {p:0.000}, aspect {aspect:0.00}");
            }
            else
            {
                infeasibleTicks++;
                Assert.True(Math.Abs(pose.X - ((p + o) / 2)) <= 1e-9, $"camera X {pose.X:0.00000} is not the middle {(p + o) / 2:0.00000} at player X {p:0.000}, aspect {aspect:0.00}");
            }
        }

        Assert.True(feasibleTicks > 20 && infeasibleTicks > 20, $"the walk did not cover both sides of the boundary ({feasibleTicks} feasible, {infeasibleTicks} infeasible)");
    }

    [Theory]
    [MemberData(nameof(NarrowAspects))]
    public void The_camera_never_moves_more_than_one_walk_step_per_tick_including_the_boundary_crossings(double aspect)
    {
        var o = RigKit.OpponentX;
        var limit = TestData.Moves().WalkSpeedMps * Dt;
        var rig = RigKit.Settled(RigKit.PlayerStartX, o, aspect);
        var previous = rig.Pose.X;
        var previousFeasible = Feasible(RigKit.PlayerStartX, o, aspect);
        var crossings = 0;
        foreach (var p in Walk())
        {
            var pose = rig.Tick(Dt, p, o, aspect);
            Assert.True(Math.Abs(pose.X - previous) <= limit + 1e-9, $"camera moved {Math.Abs(pose.X - previous):0.00000} m in a tick (limit {limit:0.00000}) at aspect {aspect:0.00}, player X {p:0.000}");
            var feasible = Feasible(p, o, aspect);
            if (feasible != previousFeasible)
            {
                crossings++;
            }

            previousFeasible = feasible;
            previous = pose.X;
        }

        Assert.True(crossings >= 2, $"the walk crossed the feasibility boundary only {crossings} times");
    }

    [Theory]
    [MemberData(nameof(NarrowAspects))]
    public void A_settled_rig_has_the_same_X_just_above_and_just_below_the_boundary(double aspect)
    {
        var o = RigKit.OpponentX;
        var boundaryGap = Width(aspect) - (2 * T.Follow.EdgeMarginM);
        var p = o - boundaryGap;
        const double Eps = 1e-10;

        var feasibleSide = RigKit.Settled(p + Eps, o, aspect).Pose.X; // smaller gap: feasible
        var infeasibleSide = RigKit.Settled(p - Eps, o, aspect).Pose.X; // bigger gap: infeasible
        Assert.True(Feasible(p + Eps, o, aspect) && !Feasible(p - Eps, o, aspect), "the samples are not on the two sides of the boundary");
        Assert.True(Math.Abs(feasibleSide - infeasibleSide) <= 1e-9, $"X jumps {Math.Abs(feasibleSide - infeasibleSide):0.000000000} m across the boundary at aspect {aspect:0.00}");
        Assert.True(Math.Abs(infeasibleSide - ((p + o) / 2)) <= 1e-9);
    }
}
