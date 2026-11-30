# QA report: task 14, boxer footwork

VERDICT: PASS

First QA cycle on this task (not a repeat FAIL).

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 | `FootworkTuningTests` (shipped keys and values; bad-data theory names the key; zero walkBob valid; invalid JSON) | PASS |
| AC2 | `git diff main...HEAD` shows no change to data/balance/player-moves.json; no existing test file modified (only new test files, csproj link, TestData helpers added); 251 tests pass | PASS |
| AC3 | `FootworkTests.Rest_pose_at_tick_zero_is_all_zero`, `Bounce_peaks_at_half_period_and_returns` | PASS |
| AC4 | `Guard_sinks_the_hips_and_calms_the_bounce` | PASS |
| AC5 | `Walking_one_cycle_returns_the_feet_and_follows_the_formulas`, `Lift_peaks_in_the_middle_of_each_swing` | PASS |
| AC6 | `Planted_foot_does_not_slide` | PASS |
| AC7 | `Forward_lead_foot_first_backward_rear_foot_first_and_feet_never_cross` | PASS |
| AC8 | `Same_distance_gives_the_same_pose_whatever_the_speed` | PASS |
| AC9 | `Stopping_eases_the_feet_home_in_settle_frames`, `Walking_again_during_the_settle_reverses_the_blend` | PASS |
| AC10 | `A_boxer_that_does_not_move_never_steps` | PASS |
| AC11 | `Jab_shifts_weight_and_leaves_the_feet`, `Cross_pivots_the_rear_foot_and_turns_the_pelvis_with_the_torso` | PASS |
| AC12 | `Slip_shifts_toward_the_own_side_in_both_stances`, `Slip_dip_plus_hip_drop_keeps_the_head_drop_of_the_data` | PASS |
| AC13 | `Southpaw_is_the_mirror_of_orthodox_over_a_mixed_script` | PASS |
| AC14 | SmokeFootwork: bounce head range 0.0205 m (needs 0.0164), both stances, player and opponent; feet fixed | PASS |
| AC15 | SmokeFootwork opponent phase check (smoke PASS) | PASS |
| AC16 | SmokeFootwork per-tick leg watch: "footwork ok (3000 per-tick leg checks)" | PASS |
| AC17 | SmokeFootwork: walked 1.01 m, 17 planted-foot samples, settle back, both stances | PASS |
| AC18 | SmokeFootwork cross rear-foot pivot, both stances | PASS |
| AC19 | SmokeFootwork slip checks (pelvis side, head height within 1 cm of off height minus bounce) | PASS |
| AC20 | SmokeFootwork `CheckFootworkChangesNoRules`: per-tick X, state, contact identical with footwork off and on | PASS |

Smoke ACs are verified from the developer's SmokeFootwork script (which exits 1 on any failed Expect) and its PASS output. I did not add separate tests; I found no gap in coverage. Limit: the smoke is the developer's own script; its assertions were read, not independently re-derived. Look and feel is not judged here (see playtest).

## Commands
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed 0, Passed 251 |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | ok |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | `SMOKE: PASS after 2787 physics frames`; no ERROR, SCRIPT ERROR, Unhandled exception |

Working tree clean afterwards (Main.cs not rewritten by the headless editor).

## Other checks
- API-drift scan (added lines of changed .cs in game/ and src/ for Spatial, KinematicBody, .Translation, yield, string Connect, Godot.Object, OS.GetTicksMsec, EditorHint, [Remote], [Puppet]): no hits.
- No external assets: diff adds no image, model, font or audio files (only .cs, .uid, .json, .md, .csproj).
- Protected paths: none modified.
- No gameplay change: player-moves.json untouched; FightController footwork code only reads state; AC20 smoke proves bit-identical results; existing smoke scripts run with footwork off.
- KB: all backticked paths in docs/kb exist; every project.godot [input] action is in docs/kb/input-map.md (no input change). Note: kb-keeper has not yet documented the new Footwork files.
- Note: the diff is about 1450 lines, over the ~400 trigger. The brief records this as disclosed.

## Defects
None.

## Playtest checklist for the client (G3)
1. Start a fight and touch nothing for five seconds: both boxers bounce gently with flexing knees, feet stay planted, and the two bounces are visibly out of step (opponent half a period late).
2. Hold D toward the opponent, then A to back away: front foot moves first going forward, back foot first going back; a planted foot does not skate; the feet settle into the normal stance shortly after you release. Judge whether the cadence feels calm or busy (`step.cycleDistanceM`, `step.maxGapWideningM`). Also note the small hip dip while stepping (reach correction, a known side effect of the shipped step width).
3. Throw J then K in orthodox and again in southpaw: jab leans weight onto the front leg with no stepping; on the cross the back foot turns on its toes with the heel lifting and the hips turn with the shoulders (left foot in southpaw).
4. Hold S: the boxer sinks and the bounce calms; walking while guarding still steps, slower. Press Q and E: the body sinks and shifts to that side with bending knees, feet stay put, head height looks as before.
5. Play a minute in either stance: no leg stretches, bends backwards, sinks through the floor or crosses the other; timing, walking speed and contact text feel exactly as before. Also confirm the head and gloves bobbing by about 2 cm is acceptable (open question 3 in the spec).

VERDICT: PASS
