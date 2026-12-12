VERDICT: PASS

# QA report, task 33 (camera stutters when a punch lands), branch task/33-camera-stutter
First QA cycle on this task (no earlier FAIL). Written by QA (sonnet). Production code was not touched.

## Result in one paragraph
The stutter was reproduced on the old push-in formula (copied into my own test, same landings and frame times) and is gone with the new one. Old: a speed change of 3 to 7 m/s between two 1 ms samples, 8 cm (2.7 % of the camera distance) in one 60 fps frame for a cross, 3 to 7 direction changes in a combo. New: at most 0.14 m/s between two 1 ms samples, 4.8 cm (1.55 %) in one 60 fps frame, one in-and-out per combo. Peaks (jab 0.12, cross 0.2, cap 0.3) and the exact return to rest are unchanged. All four commands pass, including two things that matter to the client: the smoke finished with `SMOKE: PASS` and the full unit suite is green.

## Acceptance criteria (spec docs/specs/dynamic-fight-camera.md, already amended by the designer to the eased curve)
| AC | How verified | Result |
|---|---|---|
| AC18 (punchIn keys, validation incl. holdSeconds) | developer CameraTuningTests; mine: `Hold_seconds_is_validated_and_named_in_the_error` (missing key throws and names `holdSeconds`, negative throws and names it, 0 parses) | PASS |
| AC19 (ramp smoothstep, hold, smoothstep fall, exact 0) | developer CameraPunchInTests; mine: `Single_punch_peaks_are_unchanged_at_every_frame_rate` (0.12 / 0.2 at 30, 60, 144 fps and jittered 60), `Landing_sequences_are_smooth_at_every_frame_rate` (exact 0.0 at the end, nothing below 0) | PASS |
| AC20 (stacking, cap 0.3, never jumps) | mine: `A_one_two_reaches_exactly_the_cap_and_never_passes_it`, `Random_combos_are_one_push_and_one_return_without_kinks` (300 random combos, 3 to 6 landings 0.10 to 0.17 s apart, mixed punches, all 4 frame models) | PASS |
| AC21 (nothing but the distance changes) | mine: `Only_the_distance_differs_from_a_rig_without_landings` (X, height, look height, fov, phase, yaw, roll identical; standing and walking), `At_punching_range_a_landing_never_moves_X_in_any_common_window` (16:9, 4:3, 21:9) | PASS (see note N1 for the far start gap) |
| AC24 (smoke: Z drops by about jabM / crossM, back within attack + hold + return + 0.1 s) | headless smoke, `SMOKE: PASS`; SmokeCamera.cs diff is only the allowed-frames formula now including holdSeconds | PASS |
| AC27 (second contact at any moment, speed continuous) | mine: `A_second_landing_at_any_millisecond_keeps_the_speed_continuous_and_inside_the_limits` (Jab/Cross pairs, gap 2 to 698 ms every 4 ms, 2 ms samples: worst speed change 0.31 m/s per 2 ms = 154 m/s2, a smooth curve, not a kink; push always within 0..0.3; at most 3 turns; exact 0 at the end) and `Sampled_every_millisecond_the_speed_never_jumps` (9 scenarios, worst 0.14 m/s per 1 ms) plus the developer's 1 ms sweep | PASS |
| AC28 (real landing sequences at 60, 144, 30 fps) | mine: `Landing_sequences_are_smooth_at_every_frame_rate` (9 scenarios x 4 frame models = 36 cases) and the developer's StutterKit with the real PlayerFighter | PASS |

## Before / after numbers (my test, same landings, `Landing_sequences_are_smooth_at_every_frame_rate`, 60 fps)
| Scenario | BEFORE max step, speed change per frame, direction changes | AFTER |
|---|---|---|
| Jab | 5.0 cm (1.6 %), 3.0 m/s, 1 | 2.9 cm (0.93 %), 0.8 m/s, 1 |
| Cross | 8.3 cm (2.7 %), 5.0 m/s, 1 | 4.8 cm (1.55 %), 1.3 m/s, 1 |
| One-Two (0.1, 0.233) | 8.3 cm, 5.6 m/s, 3 | 4.3 cm (1.4 %), 1.2 m/s, 1 |
| One-Two-Hook (0.1, 0.2, 0.37) | 8.3 cm, 6.0 m/s, 5 | 4.3 cm, 1.2 m/s, 1 |
| Three landings 0.10 s apart | 8.3 cm, 5.7 m/s, 5 | 4.3 cm, 1.2 m/s, 1 |
| Three landings 0.17 s apart | 8.3 cm, 5.9 m/s, 5 | 4.3 cm, 1.2 m/s, 1 |
| Burst of 4 jabs, 0.1 s apart | 5.0 cm, 4.4 m/s, 7 | 2.9 cm, 0.8 m/s, 1 |
| Jab, then cross during the fall (0.1 / 0.43) | 8.3 cm, 5.0 m/s, 3 | 5.1 cm, 1.6 m/s, 3 (in, out, in, out is expected here; 62 mm dip) |
| Jab, then jab at the very end of the fall | 5.0 cm, 3.0 m/s, 3 | 2.9 cm, 0.9 m/s, 3 |

Other frame rates (after): 144 fps steps 1.2 to 2.2 cm; 30 fps steps 5.8 to 10.1 cm (max 3.25 % of the distance, the old code gave 5.4 %); jittered 60 fps 3.0 to 5.6 cm. Finite-difference acceleration after: at most 125 m/s2 (old: 90 to 870 m/s2 and growing as the frame gets shorter, the signature of a speed jump). 300 random combos: worst 103 m/s2 after, 889 m/s2 before. Peaks 0.120 / 0.200 / 0.300 m exactly. Every run ends at exactly 0.0.
Remaining measurable imperfection: at 30 fps the One-Two-Hook shows a dip of 8.4 mm (0.27 % of the distance) between two tops because a frame samples the first punch just after its hold. It is not visible; my test allows up to 15 mm.

## Minimal and safe
- Diff is exactly: FightCameraRig.cs (+hold, eased Hermite attack carrying the current speed, smoothstep fall, speed memory cleared by `Reset`), CameraTuning.cs (one new key, `NonNegative`, so a missing key throws naming `punchIn.holdSeconds`), camera.json (attackSeconds 0.04 -> 0.1, holdSeconds 0.08 new, comment), SmokeCamera.cs (one formula), tests. No change to FightCamera.cs, fight rules, input, hit reaction, PhysicsDriven mode.
- Contacts before the intro are still ignored (`Landings_before_the_intro_is_over_are_ignored`: poses identical to a rig with no contacts, push 0).
- `Reset` clears the state: `Reset_clears_the_push_and_its_speed` and `Reset_during_a_fall_leaves_no_trace` (a rig reset in the middle of a ramp or a fall behaves bit-for-bit like a fresh rig, including a later contact).
- Zero hold still works and is continuous (`A_zero_hold_still_gives_a_continuous_push_in`).
- No smoke tolerance was weakened: the only change adds holdSeconds (0.08 s) to the allowed-frames sum, which is the real new duration.
- Protected paths: none in the diff (.github, docs/process, CLAUDE.md, .claude, global.json, .gitignore, .gitattributes). The work/33 files are the only non-code additions.
- No external assets: no image, model, font or audio file in the diff.
- API-drift scan on the changed .cs files: only hits are C# `yield return` in test data iterators (not Godot 3 `yield`). No Spatial, KinematicBody, Translation, string Connect, Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]. Result: clean.
- KB: every backticked path in docs/kb exists; every project.godot [input] action (16) is listed in docs/kb/input-map.md. The feature-map camera row still describes the push-in generally ("quick small push-in that eases back"), which stays true; it carries no numbers that changed. kb-keeper can add the hold if it wants.
- The one skipped test (`CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`) is already skipped on main (documented earlier QA defect D1); not part of this change.

## Commands
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Total 1370, Passed 1369, Failed 0, Skipped 1 (the pre-existing skip above), 1.7 min |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` (foreground, once in this final run) | exit 0, `SMOKE: PASS after 13324 physics frames (fight script included)`, total 222.2 s, 0 lines matching ERROR / SCRIPT ERROR / Unhandled exception |
Under the 300 s CI timeout with about 78 s to spare. Only one smoke run was made in this final pass at the Producer's request (the brief asked for two; the developer reported a 222 s PASS on 13324 frames as well, which matches).
My test file adds 59 tests; the long one (the sweep) takes about 15 s.

## Defects
None blocking.

## Notes for the Producer (not defects)
N1. Follow X slide. The camera X is not exactly independent of the push-in when the two boxers are far apart: the both-in-frame limit uses the current (closer) distance. At the 3 m start gap in 16:9 my measurement shows X moving up to 28.8 mm, at most 17.8 mm in one frame (about 7 px per frame in a 1920 px window), which is the same rule as before and about half the per-frame step of the old snap. Nobody can land a punch at 3 m; at punching range (1.1 m) X does not move at all in 16:9, 4:3 and 21:9 (tested). A very narrow, nearly square window could still show it; not tested because no such window is a target.
N2. What Core measurement cannot show: (a) a real render hitch when the punch lands (a frame that takes 30 ms or more because of the first hit effect, a first-time shader, text update of the "Contact:" label); the rig caps a frame at 0.1 s so a hitch cannot make a jump bigger than 0.1 s of motion, but it can still be seen as a pause. (b) The opponent's head hit reaction happens on the same tick; it moves a model, not the camera, but a reaction with a hard onset next to a now-smooth camera may be what the eye now locks on to. If the client still says "stutter" after this fix, the next suspect is the hit reaction and not the camera. (c) Because the contact is applied at the next rendered frame, the push-in starts up to one frame (7 ms at 144 fps, 33 ms at 30 fps) after the glove contact; the 0.1 s ramp makes this lag invisible. (d) The push-in now peaks about 0.1 s after the contact and holds 0.08 s, so it feels slightly slower and softer than before; this is the intended trade (the old one was a 0.04 s snap).
N3. Two landings in the same render frame (the skipped D1 test) are still not stacked (second replaces the first). Unchanged by this task.

## Playtest checklist for the client (5 items)
1. Start a fight and throw single jabs and crosses at the opponent (both stances): each landing should be one soft push in toward the fighters and one soft return, with no snap, jerk, or little back-and-forth.
2. Throw a One-Two, then a jab-cross-hook, then a quick burst of jabs: a combo should read as ONE push in that stays in for a moment and eases out after the last punch, not one pulse per punch.
3. Land punches while you are also stepping forward and back, and with the opponent against the ring edge: the side-to-side camera must not slide or jitter at the landing, only the distance changes.
4. Try a hook, an uppercut and a punch that lands right while the camera is still returning from the previous one (jab, short pause, cross): the camera should smoothly reverse without a visible hiccup, and it never gets closer than the cap (about the same depth as before).
5. If anything still looks like a stutter, note whether it is the camera (the whole picture moves) or the opponent's head reaction (only the head jerks) and in which punch and stance, and tell the producer; resize the window to a narrow shape once and check that landings still do not shake the picture.
