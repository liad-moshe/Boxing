# Task 33: Camera stutters when a punch lands
Issue: #33   Branch: task/33-camera-stutter   Type: bug   Route: table (bug)

## Request
Client playtest comment on PR #32 (2026-12-12): "When a punch lands, the camera stutter". Issue #33 (author liad-moshe). The playtest build was main plus a smoke-test-only change, so the stutter is in the real-game camera on main (PRs #28, #29 and #30 are all merged: faster punches, hooks, uppercuts). The client gave no further detail: which punch, and what the stutter looks like (jerk back, snap, freeze), is unknown.
Acceptance (issue): no visible stutter when punches land, in single punches and in combos, in both stances.

## Roles run (in order)
- developer · sonnet · repro first (find what the camera does per rendered frame around a landing punch, e.g. a Core test over FightCameraRig that samples the camera position / zoom per 1/60 s and per other frame rates around contacts: look for velocity jumps, direction reversals, overlap of push-in with follow, stacking of several contacts in a combo, and interaction with the opponent hit reaction and the player's own forward lean), then fix with the smallest change (data tuning in data/balance/camera.json or rig easing/stacking rules); real fight speed and every contact rule stay unchanged
- qa · sonnet · independent check of the same measurements, the four checks, regression of dynamic-fight-camera and punch-contact specs

## Roles skipped
- game-designer · bug route; if the fix needs a changed look decision beyond smoothing the same push-in (e.g. a different push-in size), the developer escalates and the Producer routes to the designer
- boxing-consultant · no real-boxing claim
- tech-artist · Milestone 1 (never routed)
- kb-keeper · decided at the end from `git diff --name-only main...HEAD` (run if src/ or game/ behaviour changes; the camera row of docs/kb/feature-map.md would need the new numbers)

## Gates
G3 playtest (the client must feel that the stutter is gone) and G4 merge. No G1/G2 unless the escalation above happens.

## Model overrides
none

## Constraints
- Milestone 1; no external assets; no protected paths (.github/**, docs/process/**, CLAUDE.md, .claude/**, global.json, .gitignore, .gitattributes).
- The camera spec is docs/specs/dynamic-fight-camera.md (and punch-contact.md for push-in); its acceptance criteria and tests must keep passing unless the developer shows (and the Producer approves) why one must change.
- Real game still follows render-frame time (FightCamera._Process); the smoke drives it by physics frames (FightCamera.PhysicsDriven, #31). Keep both working; the smoke must stay under the 300 s CI timeout (about 215 s, 12844+ frames).
- Fixes must not change fight rules, input or the opponent hit reaction timing.
- Files likely touched: src/Core/FightCameraRig.cs, data/balance/camera.json (+ CameraTuning if keys are added), game/scripts/FightCamera.cs, tests/Core.Tests (camera tests).
