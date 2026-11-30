# Dev report: task 14, boxer footwork

Checks (commands.md): build 0 warnings 0 errors | tests 251 passed | build-solutions exit 0 | smoke PASS, no ERROR lines.

## Built
- Core: `src/Core/FootworkTuning.cs` (parse + validation, `FootworkDataException`), `src/Core/Footwork.cs` (`Footwork.Step`, `FootworkPose`, `FootPose`, `LegReach.Sink`).
- Adapter: `game/scripts/FighterFootwork.cs` (legs via `TwoBoneArm`, pelvis, `FootworkSwitch`), `OpponentController.cs` (per-tick source for the opponent bounce), wiring in `FightController`, `Main`, `GameSession.Footwork`, `FighterAnimator.Apply(pose, upperOffset, slipDipReductionH)` (defaults give the old behaviour).
- Tests: `FootworkTuningTests` (AC1), `FootworkTests` (AC3 to AC13 plus leg reach). AC2: player-moves.json untouched, existing tests untouched.
- Smoke: `SmokeFootwork.cs` (AC14 to AC20; per-tick leg checks AC16). Existing smoke scripts run with `FootworkSwitch.Enabled = false` (same as main).

## Decisions and notes
- Foot yaw / pelvis yaw sign: positive = rotation about +Y, the same sense as `PoseBlend.TorsoTurn` positive; the rear foot yaw is `MirrorSign x pivot x cross blend`.
- Foot pivots about a point a quarter foot ahead of the box centre on the floor; the foot is lifted if a corner would go under the floor.
- Reach: with the shipped 0.6 m / 0.25 m step the stance opening exceeds the leg slack by about 1 cm, so the adapter sinks the hips just enough (`LegReach.Sink`) while a step is open. Legs never stretch (solver keeps lengths); the planted foot stays put. It adds a small hip dip twice per cycle even though `walkBobH` is 0.
- The spec's AC5 text about lift at u = w/2 holds; note the two swing windows overlap, so the other foot may also be lifted at that u (tests do not assert it is 0).
- AC12 / AC19 head height: the head is the pre-footwork slip height minus the live bounce (up to 2.2 cm), checked in smoke as (off height - bounce) within 1 cm.
- No tuning values changed in footwork.json.
- Not verifiable headless: how it looks. Playtest checklist items 1 to 5 still need the client's eyes (G3).
