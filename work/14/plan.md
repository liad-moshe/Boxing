# Plan: task 14, boxer footwork (spec docs/specs/boxer-footwork.md)

Each step is test-first (xUnit in tests/Core.Tests) unless marked smoke. Commits are made by the Producer.

- [x] 1. `FootworkTuning.Parse` + `FootworkDataException` (src/Core/FootworkTuning.cs); tests: shipped values (AC1), every bad-data case names its key. Test project copies footwork.json.
- [x] 2. `FootworkPose` / `FootPose` value types and `Footwork` class skeleton: rest = all zero (AC3 tick 0).
- [x] 3. Idle bounce + guard crouch/bounce share (AC3, AC4).
- [x] 4. Walking: stride phase by distance, swing windows, lift, both stances by role (AC5, AC7, AC8).
- [x] 5. Planted foot fixed in world, both directions, wrap tick handled (AC6); no stepping in place (AC10).
- [x] 6. Settle blend, direction change, bounce blend-out while walking (AC9).
- [x] 7. Jab / cross / slip weight shift, pelvis yaw, foot pivot, heel lift (AC11, AC12 Core part).
- [x] 8. Mirror property over a mixed input script (AC13).
- [x] 9. `LegReach.Sink` (keeps the legs within reach when the stance opens) and `Footwork.SlipDipH` (upper dip reduced so total head drop stays slipHeadDropH, AC12).
- [x] 10. AC2: player-moves.json untouched, existing tests untouched (check with git diff at the end).
- [x] 11. Godot adapter: `GameSession.Footwork` loader, `FootworkSwitch`, `FighterFootwork` (legs, pelvis, solve), `FighterAnimator.Apply` upper offset and dip reduction, `FightController` wiring, `OpponentController` tick source, `Main` wiring.
- [x] 12. Smoke: existing script runs with footwork off; new `FootworkScript` for AC14 to AC19 (AC20 by construction + off/on root X check).
- [x] 13. Run all four checks from docs/process/commands.md; write work/14/dev-report.md.
