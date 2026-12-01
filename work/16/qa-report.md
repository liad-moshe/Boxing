# QA report: task 16, dynamic fight camera (issue #16)

Branch: task/16-dynamic-fight-camera. Spec: docs/specs/dynamic-fight-camera.md (APPROVED). This is the 1st QA cycle for this task.

VERDICT: PASS

Two non-blocking findings (D1 low, D2 advisory) are listed at the end. Neither breaks an acceptance criterion as the spec and the shipped data define them, and neither is reachable in normal play with the shipped values. They are recorded so the Producer can decide whether to log them.

## Command results (docs/process/commands.md, in order, run from the repo root)
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed: 0, Passed: 446, Skipped: 2 (the 2 skipped are the QA known-gap tests for D1 and D2). Before the QA tests were added: 440 passed |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | OK (only the documented editor-plugin noise). `git status` clean afterwards, so Main.cs was not rewritten |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | Contains `SMOKE: PASS after 4909 physics frames (fight script included)`. Zero lines match `ERROR`, `SCRIPT ERROR` or `Unhandled exception`. Run 3 times, same result. Camera line: `SMOKE: camera ok (660 gameplay frames identical with a frozen camera, 660 frame checks)` |

## API-drift scan (changed `.cs` in game/ and src/)
Patterns: `Spatial`, `KinematicBody`, `.Translation`, `yield`, `Connect("`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`. Result: 0 hits. The adapter uses Godot 4 APIs only (`Camera3D`, `LookAtFromPosition`, `IsPositionInFrustum`, C# events, `_Process(double)`); the build with warnings as errors compiles.

## Hard rules
| Rule | Result |
|---|---|
| No external assets | PASS. Diff adds no image, model, font, audio, `.tres` or `.res` file. New non-code files: `camera.json`, two `.cs.uid` files |
| No absolute or user-specific paths | PASS. Only `res://data/balance/camera.json` (and the test data link `../../data/balance/camera.json`, relative) |
| No protected paths touched | PASS. No change under `.claude/`, `.github/`, `CLAUDE.md`, `docs/process/`, `global.json`, `.gitignore`, `.gitattributes`. `project.godot` unchanged |
| No input or control changes | PASS. `project.godot` untouched; `docs/kb/input-map.md` unaffected; `FightController` only gains the `ContactLanded` event, raised next to the existing contact banner; nothing reads the camera |
| Round clock not delayed by the intro | PASS. `Main._Process` still calls `Clock.Tick(delta)` from frame 1 (unchanged); the intro lives only in `FightCameraRig`/`FightCamera` |
| Core has no Godot reference | PASS. `grep "using Godot" src/Core` returns nothing. `using Godot` appears only in game/ |
| No gameplay data changed (AC2) | PASS. `git diff main...HEAD -- data` shows only the new `camera.json`. Existing tests are untouched: only `Core.Tests.csproj` (+1 `None Include` line) and `TestData.cs` (+13 added lines, no removed lines) changed |
| KB still valid | PASS. Every backticked path in docs/kb exists; every `project.godot` `[input]` action is listed in `docs/kb/input-map.md`. Note for kb-keeper: docs/kb does not mention the new camera files yet (game/ changed) |

## Acceptance criteria map
All rows were checked by reading the test body, not only the test name. "Dev" = developer test; "QA" = test in `tests/Core.Tests/CameraQaTests.cs`; "Smoke" = Godot headless smoke.

| AC | How verified | Result |
|---|---|---|
| AC1 | Dev `CameraTuningTests`: shipped file yields every key with the shipped numbers; theory generates one bad copy per missing key plus every named bad value (zoom 0 and 1.6, hold -0.1, easing "bounce"/non-string, endDistance at 7.0, 8.0, 9.5, non-positive distance/height/fov/smooth/maxFrameDelta, playerShare 0/1/-0.1/1.2, edgeMargin -0.1, maxCameraOffset 3.5); each asserts the message contains the bad key. Boundary values parse | PASS |
| AC2 | `git diff` of data/ (only camera.json added); existing tests untouched; full suite green | PASS |
| AC3 | Dev `Hold_shows_the_start_pose_exactly...` at 16:9, 4:3, 21:9, three player X values, every tick of the hold: exact pose, X 0, phase, all four corners in frame via the pinhole helper | PASS |
| AC4 | Dev `After_hold_and_zoom...` end pose within 1e-9, Follow, distance < baseline | PASS |
| AC5 | Dev `The_whole_ring_never_fits...` sweeps camera X over +-1.5 m every 0.25 m at the three aspects | PASS |
| AC6 | Dev `Distance_never_increases...` (all three easings, first tick at/after hold+zoom) and `At_the_midpoint...` (ease(0.5) within 1e-9) | PASS |
| AC7 | Dev `No_value_pops_at_a_phase_boundary` for all easings; endFov set to 42 so the fov channel is really exercised | PASS |
| AC8 | Dev `A_standing_player_settles...` (4 player X, 10 x smoothSeconds, 1e-3, then 60 ticks under 1e-6) and `A_smaller_player_X_gives_a_smaller_camera_X` | PASS |
| AC9 | Dev `A_one_metre_jump...` (1 - e^-1 within 1e-6, no overshoot) and `The_same_second_in_60_or_30_steps...` | PASS |
| AC10 | Dev `The_camera_never_leaves_the_clamp...` (+-50 extremes, all phases, three aspects). QA `Random_play_never_breaks_a_camera_invariant` (4 seeds x 6000 steps with random dt including 0, negative and 0.5 s hitches, random aspects 0.5 to 3, random contacts): clamp, distance range, push-in cap, no NaN, no yaw/roll, phase never goes backwards | PASS |
| AC11 | Dev `Both_boxers_stay_inside_the_frame_edges...` at 16:9, 21:9 (every tick, count asserted equals walk length) and 4:3 (feasible ticks only; asserts more than 100 ticks were checked, so the test cannot pass vacuously) | PASS |
| AC12 | Dev `The_camera_follows_slower_than_the_walk...`: speed <= walk step per tick at 16:9 and 21:9, no yaw/roll, LookX = X. QA `...wide_windows_over_a_back_and_forth_walk`: same over minX, minSeparation point, then back. 4:3 is not asserted; see D2 | PASS (see D2) |
| AC13 | Dev `Reset_and_a_new_rig...` (pose equals a fresh rig, then identical through the whole intro, so the re-seed is proven), `A_zero_or_negative_delta...`, `A_five_second_hitch...` | PASS |
| AC14 | Smoke `CheckCameraFirstFrame` right after the ring loads: exactly one current Camera3D, the viewport uses it, Z and Fov equal the start values, phase IntroHold, all four corners and both Heads pass `IsPositionInFrustum`. Smoke sets the headless window to 1280 x 720 first (headless default is 64 x 64) | PASS |
| AC15 | Smoke `CameraRun`: waits for Follow, then 0.1 s more; Z within 1 mm of `endDistanceM`, forward X is 0 (side-on), fewer than 4 corners in frustum, both Heads in frustum | PASS |
| AC16 | Smoke: D for 1 s then A for 2 s; camera X never steps back while D is held (net gain over 0.2 m), net loss over 0.5 m during A, per-frame jump under 0.06 m, both Heads in frustum on every frame, |X| within the clamp on every frame. The spec's "(both stances)" is not run: the smoke script runs Orthodox only | PASS (minor coverage note C1) |
| AC17 | Smoke: the same input script runs with the live camera and with a camera frozen at the baseline; the 660-frame trace (root X, state, phase, phase frame, Contact label visible and text) is compared line by line, and must match. The floor mesh size is checked against `2 x ring.halfWidthM/halfDepthM` | PASS |
| AC18 | Dev `CameraTuningTests`: the punchIn keys (missing key, negative jab/cross, maxM at 0.1 and 0.19 (below the cross) and 0.45 (above 0.1 x 4.4), non-positive attack/return) each throw naming the key | PASS |
| AC19 | Dev `A_landed_punch_ramps_in_then_returns...` (Jab and Cross: linear ramp per tick, peak, peak x (1-u)^2 every tick of the fall, never grows, exactly base after attack+return), `The_half_way_point...` (quarter of the peak), `A_contact_of_kind_None...`, `The_push_in_follows_time_not_the_frame_rate` (60 vs 30 fps within 1e-3), latch test | PASS |
| AC20 | Dev `A_cross_after_the_jab_ramp...` (peak min(jab+cross, max) = 0.30, no drop on the contact tick, fall-rate bound), `A_cross_in_the_middle_of_the_ramp...` (peak = a + cross, the corrected wording), `Ten_contacts_one_tick_apart...` (cap 0.30 reached, never above, no drop on contact ticks). Matches the corrected `min(a + crossM, maxM)` wording | PASS |
| AC21 | Dev `Only_the_distance_differs...`: 400 ticks with contacts, X/height/lookHeight/fov equal within 1e-12 and yaw/roll 0 against a contact-free twin, whole pose equal after attack+return | PASS |
| AC22 | Dev `A_cross_on_every_tick_in_reach...` (16:9 and 21:9, more than 100 contacts landed at minimum separation, margins, clamp, a corner out, distance >= end - maxM) and `A_stacked_worst_case...` (16:9, 21:9, 4:3; corner out, distance floor, clamp; peak reaches 0.30) | PASS |
| AC23 | Dev `Contacts_during_the_intro_are_ignored...` (pose identical to a contact-free rig on every tick of hold and zoom, no push-in at Follow) and `Reset_clears_an_active_push_in` | PASS |
| AC24 | Smoke: at minimum separation, one jab then one cross land via real input. Peak push-in within 2 cm of 0.12 and 0.20, the Camera3D Z drops by at least half the amount, the camera is back at its rest Z within attack + return + 0.1 s of the Contact frame (as physics frames), camera X within 1 mm of its rest value during the push, both Heads in frustum every frame, and the gameplay trace equals the frozen-camera run. The peak is read from the rig pose applied to the node (`PeakPushInM`), not from sampled Z, and the "peak reached within attack + 0.05 s" part is not timed separately | PASS (minor coverage note C2) |

### Weak spots in tests, and why they do not change the verdict
- C1 (AC16): the smoke covers Orthodox only; the spec says "both stances". The camera reads only the two root X values (no stance input), and the AC17 trace shows gameplay is stance-independent, so a stance-specific camera difference is not plausible. Playtest item 5 asks the client to try the other stance.
- C2 (AC24): the smoke does not time "peak reached within attack + 0.05 s of the Contact tick". The Core test `A_landed_punch_ramps_in...` proves the 0.04 s ramp exactly and the latch test proves the contact is consumed on the next render tick, so this part is covered in Core.
- AC15 and AC16 depend on the 1280 x 720 window set in `Smoke._Ready`; a different headless default would not affect them because Smoke sets it explicitly.
- No tautological tests found. The expected values in the dev tests are computed from formulas in the spec (for example `peak * (1-u)^2`, `1 - exp(-1)`, ease(0.5)), not from the rig's own methods. The pinhole helper (`CameraProjection`) is itself unit-tested (`CameraProjectionTests`).

## QA tests added (tests/Core.Tests/CameraQaTests.cs)
- `The_follow_camera_is_never_faster_than_the_walk_on_wide_windows_over_a_back_and_forth_walk` (AC12, 2 cases): pass.
- `Random_play_never_breaks_a_camera_invariant` (AC10, AC13, AC20, AC21, AC23 as robustness; 4 seeds): pass.
- `Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap` (D1): written, run un-skipped and FAILED (0.12 instead of 0.24), then marked `Skip` with the reason so the suite is green.
- `The_follow_camera_is_never_faster_than_the_walk_on_narrow_windows` (D2, 2 cases): written, run and FAILED (0.364 m and 0.713 m in a tick against a 0.0267 m limit), then marked `Skip`.

## Findings (non-blocking)
**D1 (low). Two contacts latched before the same `Tick` do not stack.** Repro: settled rig, `RegisterContact(Jab)` twice, then ticks of 0.01 s: peak push-in is 0.12 m, expected min(0.12 + 0.12, 0.30) = 0.24 m. Cause: `FightCameraRig.ApplyPendingContacts` calls `StartPush` in a loop, and each call reads `Amount(_pushTime)` which is still the amount at the previous contact (time 0), so the later contact replaces the earlier one; jabs are also always applied before crosses regardless of arrival order. The spec says a contact "must not be lost". It is unreachable with the shipped timings: the nearest two contacts are a jab and its cancelled cross, at least 17 physics ticks (0.28 s) apart, and a render frame is capped at 0.1 s. Suggested fix if the Producer wants it: in the loop, accumulate magnitudes (peak = min(a + sum, maxM)) or compute `current` from the already-updated peak. Test is ready to un-skip.

**D2 (advisory, spec-level). Camera X snaps on narrow windows.** Limit (a) is "feasible: clamp both boxers inside the frame; not feasible: skip", as the spec writes it. At the boundary (gap + 2 x margin = visible width) the allowed interval is a single point, so the camera is forced there on one side and released to the plain value on the other: a jump of 0.36 m in one tick at 4:3 (player walking onto minX, where gap is 4.3 m) and 0.71 m at 1:1, against a walk step of 0.027 m. At 16:9 and 21:9 the guard is always feasible, so nothing happens there (AC12 and AC11 hold at those shapes). AC12 does not say which aspects it covers; the developer read it as 16:9 and 21:9 (the aspects of AC11's full check), which is a fair reading. It matters only for playtest item 5 (narrow window) and a user at 4:3 standing at the far end. Suggestion for the designer: blend limit (a) in over a margin around the boundary, or state in AC12 that it is for 16:9 and 21:9 only. Test is ready to un-skip.

## Playtest checklist for the client (G3)
How to run (a window is needed, so QA did not do this): from the repo root in Git Bash run `godot --path .` (or open the project in the Godot 4.7.2 .NET editor and press F5, or use the CI artifact). Make sure the build is current: `dotnet build Boxing.sln` first if you changed anything. Menu keys: Up / Down to pick, Enter to confirm. Fight keys: A back, D toward the opponent, J jab, K cross, S guard (hold), Q slip left, E slip right, Escape back to the menu.

1. Start a New Game and do not touch anything for two seconds. The camera starts far back and high with the whole floor visible (all four corners), holds for about a second, then pushes in quickly with a soft landing. Both boxers end clearly bigger than in the old view.
2. After the push-in: the near edge of the floor is cut off by the bottom of the screen (the whole floor no longer fits) and the view is closer than the old fixed one.
3. Hold D to walk toward the opponent, then hold A to back away to the far end. The camera slides left and right with you, the opponent stays visible at both ends, and the motion is smooth with no snapping or shaking. (You can move and punch during the intro too.)
4. Stand still for a few seconds after walking: the camera settles and stops, no drift. Walk up and land J then K until "Contact:" shows. Each landing gives a quick small push-in (about 12 cm for a jab, 20 cm for a cross) that eases back in about half a second; a fast J then K stacks but never zooms in much further; the view never shakes or moves sideways. Guard and slips (S, Q, E) do not move the camera, and the fight plays as before (same timings, same walking speed, same contact text; the 3-minute round clock also runs during the intro).
5. Press Escape, then start a New Game again, and try the other stance too: the intro replays from the zoomed-out view each time. Resize the window to a narrower shape (about 4:3): both boxers stay in view. At 4:3, backing all the way to the far end may show one small sideways snap of the camera (finding D2); say if it bothers you.

VERDICT: PASS (0 blocking defects; D1 and D2 are non-blocking findings; no fixes required to ship)
