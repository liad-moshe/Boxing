# QA report: task 16, dynamic fight camera, playtest fix (closer zoom)

Scope: the delta since ae74055 (camera.json retune, spec rewording, 5 test files) plus a regression check of everything else. Production code (src/, game/) did not change since main for this fix.

VERDICT: PASS

This is the first QA cycle of this playtest fix, not a 2nd FAIL.

## Commands (docs/process/commands.md, in order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) (re-run after my test additions: still 0/0) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 453, Skipped 2 (the developer's 447 plus 6 new QA test cases; 455 total) |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (git status clean afterwards, Main.cs not rewritten) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: camera ok (660 gameplay frames identical with a frozen camera, 660 frame checks)`, `SMOKE: PASS after 4910 physics frames`; grep for `ERROR`, `SCRIPT ERROR`, `Unhandled exception` found nothing |

## Test review of the delta (expected values from spec formulas, not from the rig)
- CameraTuningTests: shipped literals updated to 3.1 / 1.6 / 1.0 / 0.4; the `maxM` boundary moved 0.44 to 0.31 (= 0.1 x 3.1); an extra bad case `maxM` 0.32 was added. No assertion removed or weakened.
- CameraRigFollowTests: new helpers `EndWidth` (2 x tan(fov/2) x d x aspect), `SpecX` (raw blend, limit (a) bounds, clamp (b)) and `WideLowestCameraX` are written from the spec text, with no rig or `CameraProjection` call. AC8 now asserts the spec value for every p (the raw blend where nothing binds, the constant lowest X where (a) binds). The monotone sweep went from "strictly larger always" to "never larger, strictly smaller while no limit binds, constant while (a) holds", with a guard that both parts were covered; this matches the reworded AC8 and is not a weakening. AC9 gained a precondition that no limit binds. AC11 now counts the checked ticks from the formula and asserts equality with the checked count (stronger than the old "> 100").
- CameraPunchInTests: AC21 walks and contacts only within cross reach, with a contact-count guard. AC22 worst case is at gap = cross reach (1.25 m, player X 0.25), and the frame rules are now asserted at 4:3 as well (previously skipped there). Both match the reworded spec.
- CameraQaTests: D1 and D2 are still Skip-marked. The reasons are accurate (D1: two contacts in one render frame do not stack; D2: the 4:3 / 1:1 snap, now 0.73 m / 0.63 m). I recomputed the 4:3 feasibility boundary as gap <= 3.055 m, player X about -1.555 m, which agrees with the comment and the spec.

## Independent recomputation (hand arithmetic, then locked into new QA tests in tests/Core.Tests/CameraQaTests.cs with own pinhole maths and literal numbers)
- Visible width at 16:9, d = 3.1, fov 50: 2 x tan 25 deg x 3.1 x 16/9 = 5.140 m. Widest gap 4.3 + 2 x 0.4 = 5.1 <= 5.140, so limit (a) is feasible (0.04 m slack). It is also feasible at 21:9.
- Lowest camera X with (a) binding: 1.5 + 0.4 - 2.570 = -0.670 m, reached at player X = -1.838 m. This matches the spec's "about -1.8 m". At player X -2.8 the camera is at -0.670, so the player keeps 0.44 m to the left edge and the opponent exactly 0.40 m to the right edge.
- `punchIn.maxM` 0.3 <= 0.1 x 3.1 = 0.31, which is valid. With the full push-in (d 2.8) the 16:9 width is 4.626 m. That fits gap 1.25 + 0.8 (the AC22 worst case) but not the full 4.3 m gap, as the spec says.
- 4:3 width 3.855 m: both-in-frame is feasible only up to gap 3.055 m. Matches the spec edge-case text ("about 3.0 m / about -1.5 m", the snap "about 0.7 m").
- Start pose (9.5, 3.0, look 0.5): all four floor corners are in frame at 16:9, 4:3 and 21:9. End pose (3.1, 1.6, look 1.0) and the full push-in pose (2.8): at no camera X in +-1.5 m sampled every 0.25 m are all four corners in frame, at any of the three aspects.
- Vertical framing at the end pose: feet (y 0), 1.98 m and the head top 2.01 m fit at both d 3.1 and 2.8 (about 17 and 19 degrees of the 25 degree half-FOV used).
- The new QA tests are in the table below as AC3/AC5/AC8/AC9 helpers. They all pass.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 | CameraTuningTests (shipped literals at 3.1/1.6/1.0/0.4 plus every bad-key case, new maxM 0.32 case) | PASS |
| AC2 | Data files for fighters, player-moves and footwork not in the diff; whole existing suite green | PASS |
| AC3 | CameraRigIntroTests; QA `The_start_pose_shows_the_whole_ring_and_the_end_pose_never_does` | PASS |
| AC4, AC5 | CameraRigIntroTests; QA end-pose test (own projection, 3 aspects, d 3.1 and 2.8) | PASS |
| AC6, AC7 | CameraRigIntroTests (unchanged, green) | PASS |
| AC8 | CameraRigFollowTests (SpecX from spec formulas, monotone sweep); QA `At_16_9_the_settled_follow_camera...` (-0.670 m) | PASS |
| AC9 | CameraRigFollowTests with the no-limit precondition (1 - exp(-1), 60 vs 30 tick) | PASS |
| AC10 | CameraRigFollowTests (extremes +-50, all phases) and QA random play | PASS |
| AC11 | CameraRigFollowTests at 16:9, 21:9, 4:3 (checked-tick count from the formula) | PASS |
| AC12 | CameraRigFollowTests and QA back-and-forth walk at 16:9 and 21:9 (never faster than the walk). 4:3 stays in the documented D2 skip | PASS |
| AC13 | CameraRigIntroTests / follow tests (Reset, dt 0, dt capped) | PASS |
| AC18 | CameraTuningTests (maxM 0.32 and 0.45 rejected, 0.31 accepted) | PASS |
| AC19, AC20 | CameraPunchInTests (unchanged, green) | PASS |
| AC21 | CameraPunchInTests, within cross reach, exact equality apart from distance | PASS |
| AC22 | CameraPunchInTests, walk with a cross every tick in reach, plus the worst case at reach on 16:9, 21:9 and 4:3 | PASS |
| AC23 | CameraPunchInTests (unchanged, green) | PASS |
| AC14 | Smoke `CheckCameraFirstFrame` (1280x720, one current Camera3D, Z 9.5, Fov 50, 4 corners and both Heads in frustum) | PASS |
| AC15 | Smoke (Z within 1 mm of 3.1, side-on, fewer than 4 corners in, Heads in) | PASS |
| AC16 | Smoke (D 1 s then A 2 s: camera X rises, falls, step under 0.06 m, Heads in frustum on every frame, within the clamp) | PASS |
| AC17 | Smoke: 660 gameplay frames identical with a frozen camera; floor size from ring.half* | PASS |
| AC24 | Smoke (jab and cross push-in peaks within 2 cm, return in time, X does not move, Heads in) | PASS |

## API-drift scan
Changed `.cs` files under game/ and src/ (origin/main...HEAD) scanned for `Spatial`, `KinematicBody`, `.Translation`, `yield`, `Connect("..", this, ..)`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`: no hits.

## Hard rules and other checks
- No external assets: the diff adds no image, model, font or audio file.
- No absolute or user-specific paths in the delta (data, docs and tests). No protected path touched (`.claude/`, `.github/`, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes). The remaining diff since ae74055 is camera.json, the spec, the 5 test files and work/16 notes.
- No input or control change: project.godot and docs/kb/input-map.md are unchanged. Every `project.godot` [input] action is listed in input-map.md, and every backticked path in docs/kb exists.
- src/Core has no Godot reference (grep for `using Godot` / `Godot.` found nothing).
- Round clock not delayed: `FightController` only gained the `ContactLanded` event, and the clock is untouched. The spec and smoke confirm nothing waits for the intro.
- kb-keeper can be skipped: `git diff --name-only ae74055..HEAD` shows no src/, game/, project.godot or docs/kb change (only data/balance/camera.json, the spec, tests and work/16).

## Defects
None.

## Notes for the Producer and client (not defects)
1. 4:3 and narrower windows: at the closer zoom the both-in-frame guard becomes infeasible once the gap is over about 3.05 m (player X below about -1.55 m), so camera X snaps by about 0.73 m in one tick and the opponent can leave the frame. The spec now says so (spec ESCALATE: producer; QA tests D2 stay Skip). The fix would be a rule change (midpoint when infeasible), which is outside this task. Show it to the client at G3.
2. The 16:9 slack at the widest gap is only 0.04 m, so any future tuning of `edgeMarginM` or `endDistanceM` can break feasibility. The retune comment in camera.json records this, and the new QA arithmetic test would fail loudly.

## Playtest checklist for the client (G3, window 16:9 or wider; keys A, D, J, K, S, Q, E, Escape)
1. New Game, touch nothing for the first two seconds: the camera opens zoomed out with the whole ring floor visible (all four corners), holds briefly, then pushes in fast and settles very close, with both boxers about twice as big as before and filling most of the screen height.
2. After the push-in: the near edge of the floor is out of view (the whole ring no longer fits), it feels real close, and you can still see both boxers' heads, gloves and feet.
3. Hold D to walk toward the opponent, then hold A to back away to the far end: the camera follows you at first, then stops sliding (about when you are 1.8 m left of centre) and your boxer drifts toward the left edge of the screen. Both boxers stay fully on screen at both extremes, and the motion is smooth with no snapping or shaking.
4. Stand still after walking: the camera settles and stops, with no drifting. Walk up and land J (jab) then K (cross) until "Contact:" shows. Each landing gives a quick small push-in that eases back in about half a second (the cross a bit bigger). A fast J then K stacks but never zooms in much further, and the camera never shakes or moves sideways. S (guard), Q and E (slips) do not move the camera, and the fight plays as before (same timing, same walking speed, same contact text).
5. Escape to the menu, then New Game again (also try the other stance): the intro replays from the zoomed-out view every time. In a wide window both boxers stay in view however far apart they are. If you shrink the window to nearly square and back far away, the opponent may leave the frame and the camera may jump sideways once. That is the known 4:3 limit (note 1), not a new bug.

VERDICT: PASS
