# QA report, task 18 (narrow-window camera fallback)

Branch task/18-narrow-window-camera, diff main...HEAD: src/Core/FightCameraRig.cs (ApplyLimits only), 3 test files edited/added, spec, camera.json comment. No game/ or project.godot change. QA wrote no tests and changed no code (only this report).

## Verdict
VERDICT: PASS

## Acceptance criteria
| AC# | How verified | Result |
|---|---|---|
| AC11 | `CameraRigFollowTests.Both_boxers_stay_inside_the_frame_edges_while_the_frame_can_hold_them` (16:9, 21:9, 4:3; now also asserts equal root placement on infeasible ticks) and `CameraNarrowWindowTests.Feasible_ticks_keep_both_roots...` (4:3 and 1:1, per tick) | PASS |
| AC12 | `CameraRigFollowTests.The_camera_follows_slower_than_the_walk_and_never_yaws_or_rolls` (16:9, 21:9, 4:3; the old `aspect > 1.7` exemption is removed, bound is walk*dt + 1e-9), `CameraNarrowWindowTests.The_camera_never_moves_more_than_one_walk_step_per_tick...` (4:3, 1:1), un-skipped `CameraQaTests.The_follow_camera_is_never_faster_than_the_walk_on_narrow_windows` (4:3, 1:1) | PASS |
| AC25 (1) to (3) | `CameraNarrowWindowTests` tests 1 and 2: own width formula independent of the rig, per-tick walk, asserts centring to (p+o)/2 within 1e-9 on infeasible ticks, step bound on every tick, and requires at least 2 boundary crossings and more than 20 ticks on each side (not vacuous) | PASS |
| AC25 (4) | `CameraNarrowWindowTests.A_settled_rig_has_the_same_X_just_above_and_just_below_the_boundary` (gap +-1e-10 around the boundary, within 1e-9) | PASS |
| AC26 | `GoldenFollowTraceTests.The_widescreen_walk_matches_the_camera_X_recorded_before_amendment_18` (16:9 and 21:9, 1e-12, length also asserted) | PASS |
| Playtest items | Not run by QA (needs a window); see checklist below | n/a |

Evidence the new tests are real and the golden trace is from the unmodified rig: I exported main (`git archive main`, unmodified FightCameraRig.cs) to a scratch dir, copied in GoldenFollowTraceTests.cs and CameraNarrowWindowTests.cs and ran the suite there. Result on main's rig: golden trace tests PASS (the trace matches the pre-change rig to 1e-12; the trace is non-trivial, it contains the limit-binding plateau at -0.66987 at 16:9), and all 6 AC25 cases FAIL (jumps of 0.43 m at 4:3 and 0.63 m at 1:1 per tick, 0.46 m / 0.31 m across the boundary at settled state). So AC25 fails before and passes after; AC26 holds before and after.

D1: `Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap` is still `Skip` (the only Skip in tests/). D2: un-skipped and passing.

## Commands (repo root, in the order of docs/process/commands.md)
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed 0, Passed 463, Skipped 1 (D1), Total 464 |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | git status clean afterwards (Main.cs not rewritten) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn`, run 4 times | 0, 0, 0, 0 | every run: `SMOKE: PASS after 4909 physics frames (fight script included)`, 0 lines matching ERROR / SCRIPT ERROR / Unhandled exception |

Smoke flakiness: the developer's single failure (exit 1, output not captured) did not reproduce. I ran build-solutions and then the smoke immediately, as the developer did, and got 4 of 4 passes. At the start of my run one godot.exe (started about 19:47, presumably the developer's background smoke) was still alive; it had exited before my commands ran, so my runs did not overlap with it. A plausible cause is two godot processes sharing the same project/assembly (concurrent run) or first-run assembly noise right after build-solutions, but this is not proven. Whether it also flakes on main is UNVERIFIED (not run: a scratch copy of main would need its own import and build, not cheap). The smoke does not exercise the changed code path at a narrow aspect (headless viewport is the default), so the camera change cannot plausibly cause a smoke failure. Each smoke run takes roughly 1 to 3 minutes on this machine.

## API-drift scan (changed .cs files)
Patterns: Spatial, KinematicBody, .Translation, yield, Connect("..."), Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]. Only hits: C# `yield return` iterators in tests (CameraNarrowWindowTests.cs:34, CameraRigFollowTests.cs:181,187). These are the C# keyword, not the Godot 3 / GDScript `yield`: false positives. No Godot 3 API anywhere. src/Core has no Godot reference. Result: clean.

## Other checks
- No external assets: no image/model/font/audio file added by the diff.
- KB: diff touches no docs/kb files and no project.godot; every backticked path in docs/kb exists and every project.godot [input] action is in docs/kb/input-map.md (script check, no output = no misses).
- `game/scripts/FightCamera.cs` needs no change: `_Process` calls `_rig.Tick(delta, player X, opponent X, Aspect())` every frame with Aspect() = viewport visible-rect width/height, so a window resize is picked up each frame and the fix lives entirely in Core.
- Advisory (not a defect, Producer's file): docs/specs/dynamic-fight-camera.md header line still reads "Amendment (issue #18 ...): DRAFT, awaiting G2", while G2 was approved (log.md). Update the status text when shipping.
- Residual from the spec, accepted: at 4:3 the widest gap (4.3 m) is wider than the whole frame (3.85 m), so both boxers cannot be fully in frame at that gap; the camera centres between them instead.

## Defects
None. Not a repeat FAIL (first QA pass on this task).

## Playtest checklist for the client (G3; spec checklist adjusted to the build)
1. Start a New Game in a normal wide window: the intro zooms in from far away to the close framing, the round starts, and the fight plays as before.
2. When the push-in has finished, the camera feels close to the boxers and you can still see both heads and gloves; jab (J) and cross (K) landings give a small push-in that eases back, with no sideways shake.
3. Hold D to walk toward the opponent, then hold A to back away to the far end: the camera slides with you, then stops sliding while your boxer drifts toward the left edge; both boxers stay on screen, motion smooth, no snapping.
4. Stand still for a few seconds: the camera settles and stops with no drift. Guard and slips (S, Q, E) do not move the camera.
5. Press Escape, start a New Game again (also the other stance): intro replays every time. Then resize the window to roughly 4:3 (or a square) and repeat item 3: walking back, the camera never jumps sideways at any point (no snap, no shake); when the boxers are far apart the camera settles in the middle between them so both stay on screen as much as the narrow window allows (at 4:3 the far-apart pair is wider than the frame, so a boxer can touch or pass an edge; that is expected), with the same smooth motion as the wide window.

VERDICT: PASS
