VERDICT: PASS

# QA report, task 31 (bug: headless smoke camera checks flaky), branch task/31-smoke-deflake

This is the first QA cycle on this task.

## Acceptance (from brief.md; there is no feature spec, it is a bug)
| # | Criterion | How verified | Result |
|---|---|---|---|
| 1 | Smoke camera checks stop failing randomly; 5 consecutive smoke passes | 5 sequential headless smoke runs | PASS, 5 of 5 |
| 2 | The real game is unchanged (camera still ticks from `_Process` with the render delta) | Diff read: `PhysicsDriven` defaults to false; `_Process` calls `Step(delta)` when false; `_PhysicsProcess` is a no-op when false. Only `Smoke._Ready` sets it. | PASS |
| 3 | No assertion weakened | Diff grep for changed tolerances: the only change is the body-key camera comparison, 0.05f to 1e-3f (tighter). SmokeCamera.cs is untouched. | PASS |
| 4 | Smoke well under the 300 s CI limit | 214 to 215 s per run, 12844 frames each (same frame count as main) | PASS |
| 5 | Timing dependence is demonstrated by a test | CameraFrameTimeTests, 3 tests, all pass (see below) | PASS |
| 6 | No protected path, no external asset | Diff file list: only game/scenes/smoke/Smoke.cs, SmokeAim.cs, game/scripts/FightCamera.cs, tests/Core.Tests/CameraFrameTimeTests.cs, work/31/*. Nothing in .github, docs/process, CLAUDE.md, .claude, global.json, .gitignore, .gitattributes, project.godot or docs/kb. No image, model, font, audio or .tres file. | PASS |

## Commands (docs/process/commands.md, in order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 1040, Skipped 1 (`CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`, an existing skip, not in this diff), Total 1041 |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn`, run 5 times in a row (not in parallel) | see below |

Smoke runs (each run: exit code 0, exactly one `SMOKE: PASS`, zero lines matching `ERROR`, `SCRIPT ERROR` or `Unhandled exception`):
| Run | Exit | Frames | Seconds |
|---|---|---|---|
| 1 | 0 | 12844 | 215 (214.1 in-game timer) |
| 2 | 0 | 12844 | 215 |
| 3 | 0 | 12844 | 215 |
| 4 | 0 | 12844 | 215 |
| 5 | 0 | 12844 | 215 |

5 passes out of 5 runs. No flake seen. (The dev reported 3 of 3, so 8 of 8 across the two sets.) The earlier failure rate was about 5 of 6 on the PR #30 branch, so 5 consecutive passes is meaningful but not proof. The deterministic argument below is the stronger evidence.

The worktree was clean after the headless editor run (`git status --short` empty).

## CameraFrameTimeTests
`dotnet test --filter CameraFrameTimeTests`: Passed 3, Failed 0.
- `The_measured_peak_depends_on_the_frame_schedule`: 60 Hz frames measure a jab peak within 0.02 below the real peak. One 0.1 s frame (the cap) right after the contact measures well under peak minus 0.02. This reproduces the failure mechanism deterministically.
- `A_fixed_step_always_measures_the_same_peak_within_the_smoke_tolerance` (Jab, Cross): two fixed-step runs give identical values, and they are within the smoke's 0.02 tolerance of the configured peak.

Note: the tests exercise `FightCameraRig` (Core) with a fixed step. They do not exercise the Godot adapter wiring (`PhysicsDriven` branch). That wiring is covered only by the smoke runs.

## API-drift scan
Grepped the changed .cs files in game/ (FightCamera.cs and everything under game/scenes/smoke) for `Spatial`, `KinematicBody`, `.Translation`, `yield`, string `Connect(..., this, ...)`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`: 0 hits. The only `GetTicksMsec` use is the Godot 4 `Time.GetTicksMsec()` (SmokeFight.cs, not changed in this diff). The test file has no Godot references. Clean.

## No external assets
No added image, model, font, audio or resource files. Clean.

## KB
The diff touches neither docs/kb nor project.godot, so the KB path and input-map checks are unaffected (not re-run).

## Defects
None.

## Remaining wall-clock dependence (observations, none blocking, no fix applied)
1. `Main._Process` still ticks `RoundClock` by render delta, which the smoke does not constrain beyond `Smoke.cs:119`, which only checks `RemainingSeconds < RoundSeconds` after the first physics frames. Any positive render delta passes it, so this is stable unless the first render frame is delayed past the check. It has not occurred in 8 runs. Low risk.
2. `FightCamera.Aspect()` reads the viewport size each tick. The smoke sets the window to 1280x720 in `_Ready`; if the headless window resize applied late, the first camera ticks would use another aspect. This was already the case before the change and is not related to frame time.
3. Camera tick order within the physics frame: `Fight` is added before `Camera` in `Main`, so the camera sees the fighter's already-updated X each physics frame, and the smoke's `NextFrame` reads at the start of the next physics frame. This is deterministic by tree order, not wall-clock.
4. Frame counts of "wait until" loops (`WaitUntil(... camera.Phase == Follow, 600)`) are now physics frames for the camera as well. The intro takes far fewer than 600 ticks, so no timeout risk. Smoke total frames are unchanged (12844).
5. Coverage trade-off to know about: in the smoke the camera no longer runs from `_Process`, so the render-frame path with the 0.1 s cap (`follow.maxFrameDeltaSeconds`) is not exercised by the smoke; it is covered only by the Core unit tests. That is the intended trade-off for determinism.
6. Because the flag is static and set once in `Smoke._Ready`, it persists across the whole smoke process. If a future test needs a render-driven camera, it must reset it.

## Playtest checklist for the client (nothing visible to the player changed)
1. Start the game from the menu: the camera opens on the whole ring, dollies in, then follows the player as before (no new jerk, no frozen camera).
2. Walk forward and back (D and A): the camera follows smoothly, same feel as before this change.
3. Throw a jab (J) and a cross (K, or the keys in docs/kb/input-map.md) that land: the camera pushes in a little and eases back, as on main.
4. Throw a body punch (hold L) and a head punch: the camera reacts to both the same way.
5. Check the PR's CI run: the headless smoke job is green. Re-run it two or three times if you want extra confidence, as it should no longer fail with "peak push-in" or "the body key moved the camera".
