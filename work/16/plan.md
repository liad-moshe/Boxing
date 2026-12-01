# Plan: task 16 dynamic fight camera (developer)

Rule: each step = failing test first, then code, then `dotnet test tests/Core.Tests` green, then tick.

## Core (src/Core, xUnit in tests/Core.Tests)
- [x] 1. CameraTuning.Parse of shipped camera.json yields every key (AC1, AC18 happy path). Test data link for camera.json in Core.Tests.csproj + TestData helpers.
- [x] 2. CameraTuning validation: each bad case throws CameraDataException naming the key (AC1, AC18).
- [x] 3. CameraEasing (easeOutCubic, smoothstep, linear): value + max slope (AC6, AC7 helpers).
- [x] 4. CameraProjection pinhole helper + visible width (used by AC3, AC5, AC11, AC22 tests).
- [x] 5. FightCameraRig intro: IntroHold pose exact, X 0, corners in frame at 16:9/4:3/21:9 (AC3).
- [x] 6. Intro zoom end pose + phase Follow + closer than baseline (AC4); whole ring never fits at end for any X (AC5).
- [x] 7. Zoom distance monotone, midpoint ease value, reaches end on first tick at/after hold+zoom (AC6); per-tick slope bound (AC7).
- [x] 8. Follow: settles at playerShare blend, sweep monotone (AC8); exponential response and frame-rate independence (AC9).
- [x] 9. Limits: clamp |X| <= maxCameraOffsetM with extremes (AC10); both-in-frame guard with scripted walk at 16:9, 21:9, 4:3 (AC11).
- [x] 10. Camera never faster than walk speed in Follow; no yaw/roll, look X = X (AC12).
- [x] 11. Reset + dt<=0 + dt cap (AC13).
- [x] 12. Punch-in: RegisterContact Jab/Cross/None ramp, return curve, frame-rate independence (AC19).
- [x] 13. Punch-in stacking and cap, no jump (AC20); only distance changes (AC21).
- [x] 14. Punch-in worst cases keep both roots in frame, a corner outside, distance >= end - maxM (AC22).
- [x] 15. Contacts ignored in intro; Reset clears push-in (AC23).
- [x] 16. AC2: data files for gameplay unchanged (git diff check) and all old tests green.

## Godot adapter (game/)
- [x] 17. GameSession.Camera loads data/balance/camera.json (res://), parsed by Core.
- [x] 18. FightCamera node (Camera3D): feeds rig in _Process with delta, root X values, viewport aspect; applies pose. FightController raises ContactLanded in the physics tick -> RegisterContact.
- [x] 19. Main.cs: floor built from ring.halfWidthM/halfDepthM (AC17 floor size), uses FightCamera instead of the fixed Camera3D; no input change. Round clock still ticks from frame 1.
- [x] 20. Smoke (SmokeCamera.cs): AC14 first frame, AC15 end framing, AC16 follow script, AC17 identical gameplay trace vs frozen camera + floor size, AC24 punch-in on jab and cross.
- [x] 21. Run all four checks from docs/process/commands.md; commit `*.uid` files for new scripts.

## QA notes (AC not automated)
- Look/feel (smoothness, no shake, narrow window) stays with the G3 playtest checklist (items 1 to 5 in the spec).

## Result notes
- Core tests: 440 pass (about 340 new camera cases). Smoke: PASS including `SMOKE: camera ok (660 gameplay frames identical with a frozen camera)`.
- AC14: Smoke._Ready (`CheckCameraFirstFrame`). AC15, AC16, AC17, AC24: `game/scenes/smoke/SmokeCamera.cs`. AC2: `git diff` shows no change under data/ (camera.json is untouched).
- Headless windows are 64 x 64 (aspect 1, where the both-in-frame guard is infeasible by design), so Smoke sets the window to 1280 x 720 before any camera check.
- AC20 first sentence ("Jab then Cross within attackSeconds peaks at min(jab + cross, max)") conflicts with the explicit formula P = min(a + m, maxM) when the cross lands mid-ramp (a < jabM). Implemented the formula (also in camera.json _comment); tests cover the cross landing at the end of the jab ramp (peak 0.30) and mid-ramp (peak = a + cross).
- Remaining for the G3 playtest: feel (smoothness, no shake), resizing to a narrow window.
