# Task 31: Headless smoke camera checks fail randomly
Issue: #31   Branch: task/31-smoke-deflake   Type: bug   Route: table (bug)

## Request
Client: "do this task here: De-flake the headless camera smoke checks" (proposed by the Producer after QA on PR #30 saw 5 of 6 branch runs and 1 of 2 main runs fail).
Failures seen: "Jab: peak push-in 0.081 m, expected about 0.12 m", "Cross: peak push-in 0.128 m, expected about 0.2 m", "the body key moved the camera at sample 103". A rerun with no change passes.
Suspected cause (QA code read): FightCameraRig advances by real render-frame time (capped by follow.maxFrameDeltaSeconds in data/balance/camera.json), while the headless smoke steps by physics frames, so the measured peak push-in and jitter samples depend on wall-clock timing. Checks live in game/scenes/smoke/SmokeCamera.cs and SmokeAim.cs.
Based on main (PR #30 not merged yet, it does not touch these files). Separate PR from #30.

## Roles run (in order)
- developer · sonnet · repro first (show the flake or a deterministic proof of the timing dependence), then fix the smoke (or the thin adapter) so the camera is driven by a fixed time step; keep every assertion's intent
- qa · sonnet · repeated smoke runs (at least 5 consecutive passes), the four checks, confirm no assertion weakened

## Roles skipped
- game-designer, boxing-consultant, tech-artist · no gameplay, no realism claim, M1
- kb-keeper · skipped if the diff is only game/scenes/smoke (no player-facing or input/UI/feature change); re-decide from `git diff --name-only main...HEAD` before shipping (CLAUDE.md rule: run it if src/, game/ behaviour or project.godot changes)

## Gates
G3 playtest (nothing visible to the player; the check is CI green) and G4 merge. No G1/G2.

## Model overrides
none

## Constraints
- .github/** and docs/process/** are protected: do NOT change ci.yml; fix the smoke instead.
- The whole smoke must stay well under the 300 s CI timeout (about 222 s locally, 13325 frames on task/27-uppercuts; main is 12844 frames).
- Do not weaken assertions; if a tolerance is changed, justify it with measurements.
- Prefer a deterministic drive (fixed delta fed to the rig) over loosening tolerances. If the fix needs a change in FightCameraRig (src/Core), keep behaviour in the real game identical.
- No external assets. Files likely touched: game/scenes/smoke/SmokeCamera.cs, SmokeAim.cs, possibly Smoke.cs and a thin game/ camera adapter.
