# QA report, task 14 playtest fix round 2 (upper-body lean smoothing)

VERDICT: PASS

This is the first QA FAIL-free pass of round 2. There were no defects.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 | FootworkTuningTests: shipped values (`upperBodyFrames` = 5), missing, zero and negative cases for the new key. | PASS |
| AC2-AC11, AC13-AC18, AC20-AC25 | Unchanged footwork tests (287 tests, 0 failed) and the smoke footwork checks (4760 per-tick leg checks, pelvis step limits met). | PASS |
| AC12, AC19 | The removed test `Slip_dip_plus_hip_drop_keeps_the_head_drop_of_the_data` was replaced by the settled head-height test `Head_never_dips_deeper_than_the_slip_pose_plus_bounce_and_settles_on_the_data_value`. See the note below. | PASS |
| AC26 | `Held_input_settles_on_the_raw_values` (both stances, 2 x upperBodyFrames ticks, 1e-9). | PASS |
| AC27 | `Slip_cancelled_into_a_punch_never_jumps_and_reaches_the_punch_pose_by_contact`: slip side x punch x stance, per-tick limit L and no overshoot. | PASS |
| AC28 | `Slip_flip_reaches_the_other_side_within_the_upper_body_frames` and `Slip_finishing_into_idle_eases_to_zero_without_a_drop`. | PASS |
| AC29 | Same theory as AC27, with the first Active tick as the contact tick. Raw values by the contact tick: jab startup 6 and cross startup 8 in `player-moves.json`, and `upperBodyFrames` = 5, so the pose is complete by the contact tick. The glove extension is not routed through the smoother (`FighterAnimator.Apply` only changes the lean). | PASS |
| AC30 | `Head_never_dips_deeper_...` (bound and settled value within 1 cm). | PASS |
| AC31 | `Upper_body_frames_do_not_exceed_the_shortest_punch_startup` (5 <= 6). | PASS |
| AC32 | Diff review: no change to the state machine, `data/balance/player-moves.json` or Contact. `git diff HEAD~1 -- data` is empty. The only gameplay-adjacent change is the lean values passed to the animator. | PASS |
| AC33 | Smoke "worst upper-body turn 3.8 deg per tick (limit 16.2)" for 4 slip/punch combos x 2 stances. With footwork off, `Apply(pose, offset, null)` uses `UpperBodyLean.Raw(..., 0)`, the same formula as main. This is by code reading, not a diff run. | PASS |

AC12 and AC19 note: both were relaxed to steady state, which the spec section "Upper-body lean smoothing" explicitly allows. The transient is bounded by AC30. The only other test change is the removed `UpperDipH` helper test (the production method was also removed, as unused), and the settled head-height test covers it. No other assertion was weakened.

Repro: the new theory runs the same slip-cancel-punch sequences through `UpperBodyLean.Raw`, which is the unsmoothed main behaviour. By code reasoning, on the cancel tick the slip lean drops to the punch lean in one tick, far above L. The dev reports 11 failures with raw behaviour before the fix. I did not re-run that, because I may not edit production code.

## Commands
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Passed 287, Failed 0 |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | OK |
| 4 | smoke `Smoke.tscn` | 0 | `SMOKE: PASS after 3227 physics frames`. No ERROR, SCRIPT ERROR or Unhandled exception. |

## Other checks
- API-drift scan of the changed .cs files: no Godot 3 API hits. The "yield" matches are C# `yield return` in tests, not the Godot 3 `yield(obj, "signal")`.
- No external assets added. No protected paths touched.
- Fix-round diff excluding work/: 11 files, +310 / -36, under the ~400-line limit.
- KB check (docs/kb paths and input map): this round adds no inputs and no kb change, so nothing was re-run.

## Caveats
- The smoke limit (16.2 deg) is the summed yaw+roll limit applied as one rotation angle, so it is loose. The measured 3.8 deg per tick is well under it. The precise per-channel limits are enforced in the Core tests.
- The opponent's Head and Torso are not sampled in the smoke. The opponent only gets idle lean, which is 0 without a pose. This is a low risk.
- Look and feel cannot be judged headless.

## Client playtest checklist (5 items)
1. Press Q, then right away the jab or cross. The torso and head should ease across, with no snap to the other side.
2. Press E, then the opposite hand. Check the same thing.
3. Slip Q then E quickly (and E then Q). The lean should flip smoothly in about 0.1 s, with no teleport.
4. Slip and let go to Idle. The head should rise smoothly back to the guard, with no pop.
5. Check the punches still feel like they connect on time (no lag in the lean at the hit), and that the idle bounce, walking and legs look as before. Try both stances.
