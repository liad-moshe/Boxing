using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Boxing.Core;
using Godot;

namespace Boxing.Game.Smoke;

/// <summary>
/// The dynamic fight camera part of the smoke test (issue #16, docs/specs/dynamic-fight-camera.md AC14 to AC17 and AC24).
/// The camera maths is covered by the xUnit tests; here the real engine checks the frustum, the node wiring and that the camera
/// changes no gameplay. The same scripted input runs twice (live camera, then a camera frozen at the old framing) with fixed
/// frame counts and the gameplay traces are compared.
/// </summary>
public partial class Smoke
{
    private static readonly Vector3[] FloorSigns =
    {
        new(-1f, 0f, -1f), new(1f, 0f, -1f), new(-1f, 0f, 1f), new(1f, 0f, 1f),
    };

    private int _cameraFrameChecks;

    /// <summary>AC14: checked right after the ring loads, before any physics frame has run.</summary>
    private static void CheckCameraFirstFrame(Node main)
    {
        var tuning = GameSession.Camera;
        var cameras = new List<Camera3D>();
        foreach (var child in main.GetChildren())
        {
            if (child is Camera3D camera && camera.Current)
            {
                cameras.Add(camera);
            }
        }

        Expect(cameras.Count == 1, $"expected exactly one current Camera3D, found {cameras.Count}");
        var cam = cameras[0];
        Expect(main.GetViewport().GetCamera3D() == cam, "the viewport is not using the ring camera");
        Expect(Math.Abs(cam.Position.Z - (float)tuning.Intro.StartDistanceM) < 1e-3f, $"first frame camera Z {cam.Position.Z}, expected {tuning.Intro.StartDistanceM}");
        Expect(Math.Abs(cam.Fov - (float)tuning.Intro.StartFovDeg) < 1e-3f, $"first frame camera Fov {cam.Fov}");
        Expect(cam is FightCamera { Phase: CameraPhase.IntroHold }, "the camera does not start in IntroHold");
        for (var i = 0; i < FloorSigns.Length; i++)
        {
            var corner = new Vector3(FloorSigns[i].X * (float)tuning.Ring.HalfWidthM, 0f, FloorSigns[i].Z * (float)tuning.Ring.HalfDepthM);
            Expect(cam.IsPositionInFrustum(corner), $"first frame: floor corner {corner} is not in frame");
        }

        ExpectHeadsInFrame(main, cam, "first frame");
    }

    private static void ExpectHeadsInFrame(Node main, Camera3D cam, string when)
    {
        foreach (var name in new[] { "PlayerFighter", "OpponentFighter" })
        {
            var head = main.GetNode<Node3D>(name).GetNode<Node3D>("Head");
            Expect(cam.IsPositionInFrustum(head.GlobalPosition), $"{when}: the {name} head {head.GlobalPosition} is outside the frame (camera {cam.GlobalPosition}, fov {cam.Fov}, view {cam.GetViewport().GetVisibleRect().Size})");
        }
    }

    private async Task CameraScript()
    {
        var live = await CameraRun(frozen: false);
        var frozen = await CameraRun(frozen: true);

        // AC17: the camera changes no gameplay: root X per tick, state timings and Contact results are identical.
        Expect(live.Count == frozen.Count, $"camera traces differ in length ({live.Count} vs {frozen.Count})");
        for (var i = 0; i < live.Count; i++)
        {
            Expect(live[i] == frozen[i], $"gameplay differs with the camera at script frame {i}: '{live[i]}' vs '{frozen[i]}'");
        }

        GD.Print($"SMOKE: camera ok ({live.Count} gameplay frames identical with a frozen camera, {_cameraFrameChecks} frame checks)");
    }

    private async Task<List<string>> CameraRun(bool frozen)
    {
        await ReloadMain(Stance.Orthodox, Stance.Orthodox);
        var main = _main ?? throw new InvalidOperationException("no Main");
        var fight = main.GetNode<FightController>("Fight");
        var fighter = fight.Fighter;
        var camera = main.GetNode<FightCamera>("Camera");
        var tuning = GameSession.Camera;
        var moves = GameSession.Moves;
        var roster = GameSession.Roster;
        camera.Frozen = frozen;
        var trace = new List<string>();

        void Record()
        {
            trace.Add($"{fighter.X:0.000000}|{fighter.State}|{fighter.Phase}|{fighter.PhaseFrame}|{fight.ContactLabel.Visible}|{fight.ContactLabel.Text}");
            if (!frozen)
            {
                ExpectHeadsInFrame(main, camera, "scripted fight");
                Expect(Math.Abs(camera.Position.X) <= (float)tuning.Follow.MaxCameraOffsetM + 1e-3f, $"camera X {camera.Position.X} left the clamp");
                _cameraFrameChecks++;
            }
        }

        // AC17: the floor is built from ring.halfWidthM and halfDepthM.
        var floor = (BoxMesh)main.GetNode<MeshInstance3D>("RingFloor").Mesh;
        Expect(Math.Abs(floor.Size.X - (2f * (float)tuning.Ring.HalfWidthM)) < 1e-4f && Math.Abs(floor.Size.Z - (2f * (float)tuning.Ring.HalfDepthM)) < 1e-4f, $"floor is {floor.Size.X} x {floor.Size.Z} m");

        if (!frozen)
        {
            // AC15: once hold + zoom + 0.1 s have run, the camera is at the end framing, side-on, with part of the floor cut off.
            await WaitUntil(() => camera.Phase == CameraPhase.Follow, 600, "the camera intro to finish");
            await Frames((int)Math.Ceiling(0.1 * Engine.PhysicsTicksPerSecond) + 1);
            Expect(Math.Abs(camera.Position.Z - (float)tuning.Intro.EndDistanceM) < 1e-3f, $"end framing Z {camera.Position.Z}, expected {tuning.Intro.EndDistanceM}");
            Expect(Math.Abs((-camera.GlobalTransform.Basis.Z).X) < 1e-4f, "the camera view is not side-on (forward has an X part)");
            var cornersIn = 0;
            foreach (var sign in FloorSigns)
            {
                var corner = new Vector3(sign.X * (float)tuning.Ring.HalfWidthM, 0f, sign.Z * (float)tuning.Ring.HalfDepthM);
                cornersIn += camera.IsPositionInFrustum(corner) ? 1 : 0;
            }

            Expect(cornersIn < 4, "the whole ring still fits in the zoomed-in framing");
            ExpectHeadsInFrame(main, camera, "end framing");
        }
        else
        {
            await Frames(10); // no intro to wait for; the idle check below and the identical scripted frames after it are what the trace comparison needs
        }

        await WaitUntil(() => fighter.State == FighterState.Idle, 60, "idle before the camera script");

        // AC16: hold D for 1 s then A for 2 s. Fixed frame counts, identical in both runs.
        var second = Engine.PhysicsTicksPerSecond;
        var startX = camera.Position.X;
        var previousX = startX;
        var maxStep = 0f;
        Input.ActionPress(InputActions.FightForward);
        for (var i = 0; i < second; i++)
        {
            await NextFrame();
            Record();
            Expect(camera.Position.X >= previousX - 1e-4f || frozen, "the camera moved back while D was held");
            maxStep = Math.Max(maxStep, Math.Abs(camera.Position.X - previousX));
            previousX = camera.Position.X;
        }

        Input.ActionRelease(InputActions.FightForward);
        var afterD = camera.Position.X;
        Input.ActionPress(InputActions.FightBack);
        for (var i = 0; i < 2 * second; i++)
        {
            await NextFrame();
            Record();
            maxStep = Math.Max(maxStep, Math.Abs(camera.Position.X - previousX));
            previousX = camera.Position.X;
        }

        Input.ActionRelease(InputActions.FightBack);
        var afterA = camera.Position.X;
        if (!frozen)
        {
            Expect(afterD > startX + 0.2f, $"holding D moved the camera only from {startX:0.000} to {afterD:0.000}");
            Expect(afterA < afterD - 0.5f, $"holding A moved the camera only from {afterD:0.000} to {afterA:0.000}");
            Expect(maxStep < 0.06f, $"the camera X jumped {maxStep:0.000} m in one frame");
        }

        // Walk to the minimum separation, settle (about 10 smoothing constants), then land a jab and a cross.
        Input.ActionPress(InputActions.FightForward);
        for (var i = 0; i < 3 * second; i++)
        {
            await NextFrame();
            Record();
        }

        Input.ActionRelease(InputActions.FightForward);
        Expect(Math.Abs(fighter.X - (roster.OpponentX - moves.MinSeparationM)) < 1e-9, "the scripted walk did not end at the minimum separation");
        for (var i = 0; i < 3 * second; i++)
        {
            await NextFrame();
            Record();
        }

        // AC24: a landed jab, then a landed cross, push the camera in by about their configured amounts and ease back.
        foreach (var (action, kind, amount) in new[]
        {
            (InputActions.FightJab, ContactKind.Jab, tuning.PunchIn.JabM),
            (InputActions.FightCross, ContactKind.Cross, tuning.PunchIn.CrossM),
        })
        {
            var restZ = camera.Position.Z;
            var restX = camera.Position.X;
            camera.ResetPeak();
            var contactFrame = -1;
            var restoredFrame = -1;
            var lowestZ = restZ;
            await Tap(action);
            for (var i = 0; i < 60; i++)
            {
                await NextFrame();
                Record();
                if (contactFrame < 0 && fight.ContactLabel.Visible)
                {
                    contactFrame = i;
                }

                lowestZ = Math.Min(lowestZ, camera.Position.Z);
                if (!frozen)
                {
                    Expect(Math.Abs(camera.Position.X - restX) < 1e-3f, $"{kind}: the camera X moved by {camera.Position.X - restX:0.0000} during the push-in");
                    if (contactFrame >= 0 && restoredFrame < 0 && camera.PeakPushInM > 0.5 * amount && Math.Abs(camera.Position.Z - restZ) < 1e-3f)
                    {
                        restoredFrame = i;
                    }
                }
            }

            Expect(contactFrame >= 0, $"{kind}: no Contact text appeared");
            if (!frozen)
            {
                Expect(Math.Abs(camera.PeakPushInM - amount) <= 0.02, $"{kind}: peak push-in {camera.PeakPushInM:0.000} m, expected about {amount} m");
                Expect(restZ - lowestZ >= 0.5f * (float)amount, $"{kind}: the Camera3D Z only dropped by {restZ - lowestZ:0.000} m");
                var framesToRestore = restoredFrame - contactFrame;
                var allowed = (int)Math.Ceiling((tuning.PunchIn.AttackSeconds + tuning.PunchIn.HoldSeconds + tuning.PunchIn.ReturnSeconds + 0.1) * Engine.PhysicsTicksPerSecond);
                Expect(restoredFrame >= 0 && framesToRestore <= allowed, $"{kind}: the camera was back after {framesToRestore} frames, expected within {allowed}");
                Expect(Math.Abs(camera.Position.Z - restZ) < 1e-3f, $"{kind}: the camera did not return to its rest Z");
            }
            else
            {
                Expect(Math.Abs(camera.Position.Z - restZ) < 1e-6f && lowestZ >= restZ - 1e-6f, "the frozen camera moved on contact");
            }

            await Frames(30);
        }

        return trace;
    }
}
