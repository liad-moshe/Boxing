using System;
using Xunit;

namespace Boxing.Core.Tests;

public class CameraProjectionTests
{
    private static CameraPose Level(double x = 0, double distance = 5, double fov = 90) =>
        new(x, 1.0, 1.0, distance, fov, CameraPhase.Follow);

    [Fact]
    public void Visible_width_is_twice_tan_half_fov_times_distance_times_aspect()
    {
        Assert.Equal(2 * Math.Tan(25 * Math.PI / 180) * 4.4 * (16.0 / 9.0), CameraProjection.VisibleWidth(4.4, 50, 16.0 / 9.0), 12);
        Assert.Equal(2.0 * 10.0 * 2.0, CameraProjection.VisibleWidth(10, 90, 2.0), 9); // tan(45 deg) = 1
    }

    [Fact]
    public void A_point_on_the_view_axis_is_at_the_centre_of_the_frame()
    {
        var p = CameraProjection.Project(Level(x: 2), 1.0, 2.0, 1.0, 0.0);
        Assert.NotNull(p);
        Assert.Equal(0.0, p!.Value.X, 12);
        Assert.Equal(0.0, p.Value.Y, 12);
    }

    [Fact]
    public void A_level_camera_at_90_degrees_puts_a_point_one_distance_to_the_side_on_the_edge()
    {
        // Distance 5 from the plane z = 0: a point 5 m to the right on the plane is exactly on the right edge at aspect 1.
        var p = CameraProjection.Project(Level(), 1.0, 5.0, 1.0, 0.0);
        Assert.Equal(1.0, p!.Value.X, 12);
        Assert.True(CameraProjection.IsInFrame(Level(), 1.0, 4.99, 1.0, 0.0));
        Assert.False(CameraProjection.IsInFrame(Level(), 1.0, 5.01, 1.0, 0.0));
        Assert.True(CameraProjection.IsInFrame(Level(), 2.0, 9.99, 1.0, 0.0), "a wider aspect widens the frame");
        Assert.False(CameraProjection.IsInFrame(Level(), 2.0, 10.01, 1.0, 0.0));
    }

    [Fact]
    public void Up_is_up_and_left_is_left()
    {
        var up = CameraProjection.Project(Level(), 1.0, 0.0, 3.0, 0.0);
        Assert.True(up!.Value.Y > 0);
        var left = CameraProjection.Project(Level(), 1.0, -2.0, 1.0, 0.0);
        Assert.True(left!.Value.X < 0);
    }

    [Fact]
    public void A_downward_looking_camera_sees_the_floor_lower_than_the_look_point()
    {
        var pose = new CameraPose(0, 3.0, 0.5, 9.5, 50, CameraPhase.IntroHold);
        var floorNear = CameraProjection.Project(pose, 1.0, 0.0, 0.0, 3.0);
        var floorFar = CameraProjection.Project(pose, 1.0, 0.0, 0.0, -3.0);
        Assert.True(floorNear!.Value.Y < floorFar!.Value.Y, "the near floor edge appears below the far one");
        Assert.True(CameraProjection.IsInFrame(pose, 16.0 / 9.0, 0, 0.5, 0));
    }

    [Fact]
    public void Points_behind_the_camera_are_never_in_frame()
    {
        Assert.Null(CameraProjection.Project(Level(), 1.0, 0.0, 1.0, 20.0));
        Assert.False(CameraProjection.IsInFrame(Level(), 1.0, 0.0, 1.0, 20.0));
    }
}
