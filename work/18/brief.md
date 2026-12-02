# Task 18: Smooth the camera on narrow windows (no sideways snap, keep opponent in view)
Issue: #18   Branch: task/18-narrow-window-camera   Type: ui   Route: table (label type:ui set by client)

## Request
From playtest of PR #17 (dynamic fight camera). At the closer zoom (3.1 m) the "keep both boxers in frame"
limit is infeasible on narrow windows (about 4:3 or squarer) once the boxers are more than ~3 m apart. The
current rule skips the limit, so the camera X snaps sideways (~0.7 m at 4:3, 0.63 m at 1:1) in one tick and
the opponent can leave the frame. Widescreen (16:9, 21:9) is unaffected.
Needs a spec decision: continuous fallback (e.g. midpoint of the two limit roots, then the existing clamp) or
blend the limit in over a margin around the feasibility boundary. Keep AC11/AC12 true or reword them.
Acceptance idea: at 4:3 and 1:1 the camera never moves faster than the walk step per tick, and both boxers
stay in frame whenever feasible.
Un-skip D2 (The_follow_camera_is_never_faster_than_the_walk_on_narrow_windows) in
tests/Core.Tests/CameraQaTests.cs when fixed. Optional bundle: D1 (two contacts latched in the same render
frame do not stack; unreachable with shipped timings; has its own skipped test).

## Roles run (in order)
- game-designer · sonnet (light) · spec decision on the fallback; amend docs/specs/dynamic-fight-camera.md (AC11/AC12) and data/balance/camera.json if needed
- developer · sonnet · plan.md, TDD, fix src/Core/FightCameraRig.cs (+ CameraTuning/CameraProjection), un-skip D2
- qa · sonnet · acceptance + full build/test/headless smoke, qa-report.md
- kb-keeper · haiku · only if diff touches src/, game/ or project.godot (likely src/Core only; decide at that point)

## Roles skipped
- boxing-consultant · no real-boxing claim (pure camera framing)
- tech-artist · Milestone 1, never routed

## Gates
G1 (route includes game-designer), G2, G3, G4

## Model overrides
none

## Constraints
- Milestone 1 scope; no external assets; free tooling only.
- Files likely touched: docs/specs/dynamic-fight-camera.md, data/balance/camera.json, src/Core/FightCameraRig.cs,
  src/Core/CameraProjection.cs, src/Core/CameraTuning.cs, tests/Core.Tests/Camera*Tests.cs.
- Pure logic stays in src/Core; game/scripts/FightCamera.cs remains a thin adapter.
- Labels: type:ui present. needs:boxing / needs:art not applied.
