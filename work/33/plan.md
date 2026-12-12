# Plan 33: camera stutters when a punch lands (bug, developer)

Hypotheses (from the Producer): H1 push-in ramp too short; H2 combo push-ins overlap / zig-zag; H3 follow x push-in interaction; H4 velocity discontinuity when contacts stack or arrive mid-return; H5 physics 60 Hz vs render-rate beating.

- [x] 1. Harness: tests/Core.Tests/StutterKit.cs drives the real PlayerFighter (chain of punches, contact ticks) and a FightCameraRig in the game's order (contacts registered at physics ticks, rig ticked per render frame) at 1/60, 1/144, 1/30 and jittered 1/60 (+-25 %); measures max step, speed jump, peak speed, reversals, X step. Camera stance does not exist in the rig (it only reads root X), so stance cannot change a result; the punch order covers lead and rear hand, hooks and uppercuts.
- [x] 2. Run it, record the numbers (below) and decide which hypotheses they support.
- [x] 3. Failing tests CameraPushInSmoothnessTests (32 of 77 failed on the old values, see below).
- [x] 4. Fix: eased attack (cubic Hermite from the current amount AND speed to the peak), new punchIn.holdSeconds, smoothstep fall; attackSeconds 0.04 -> 0.1, holdSeconds 0.08 (new). Existing camera tests green (updated ones listed below).
- [x] 5. Four checks (see report).

## Evidence (BEFORE, main values: attack 0.04 s linear ramp, fall peak x (1-u)^2), per-frame camera distance (push-in) at 16:9, player at fight gap
Contacts: Jab 0.100 s; Cross 0.133 s; One-Two 0.100, 0.233; One-Two-Hook 0.100, 0.233, 0.383; Hook,Uppercut,Hook 0.133, 0.300, 0.450 (so 0.1 to 0.17 s apart).
60 fps | max step | speed jump between two frames | peak speed | direction reversals
- Jab 5.0 cm (1.64 % of distance) | 3.0 m/s | 3.0 m/s | 1
- Cross 8.3 cm (2.76 %) | 5.0 | 5.0 | 1
- One-Two 8.3 cm | 5.6 | 5.0 | 3
- Double Jab 5.0 cm | 3.7 | 3.0 | 3
- One-Two-Hook 8.3 cm | 6.1 | 5.0 | 5
- Hook,Uppercut,Hook 8.3 cm | 6.0 | 5.0 | 5
Same at 144 fps (steps 2.1 to 3.5 cm), 30 fps (10 to 16.7 cm = 3.2 to 5.5 % of the distance in ONE frame) and jittered 60 fps. X never moved (max X step 0.00 mm in every run).
Sampled every millisecond the speed changes by 3 to 6 m/s in a single sample (a true kink) at the start of every ramp and at its peak.

Which hypotheses the numbers support:
- H1 (ramp too short): SUPPORTED. 0.04 s ramp = 0 to 3 or 5 m/s in one instant: the camera snaps 2.4 frames at 60 fps (8.3 cm for a cross).
- H2 (zig-zag in a combo): SUPPORTED. One-Two = 3 direction changes, One-Two-Hook and the hook/uppercut combos = 5: in, out, in, out, in, out for 3 punches (a pulse per punch).
- H4 (speed discontinuity): SUPPORTED. The linear ramp ends at +5 m/s and the fall starts at -1.3 m/s (a 6 m/s jump at the peak), and a contact during the fall restarts the ramp at +5 m/s.
- H3 (follow x push-in): REJECTED. The fighters stand still while punching (the player cannot walk during a punch, the opponent never moves) so the camera X step is 0 at every contact; hit reactions never move a root.
- H5 (60 Hz vs render beating): NOT the cause. Contacts are applied on the next render frame (up to one frame late: 7 ms at 144 fps, 33 ms at 30 fps), and the push-in is a function of time, so a constant step, no beat. Only the size of the per-frame step scales with the frame time.
Not measurable here: a real frame-time hitch in the Godot render loop when a punch lands (the Core measures only what the camera does for given frame times). The fix does not depend on that.

## After (shipped values: attack 0.1 s eased, hold 0.08 s, fall 0.3 s smoothstep; peaks unchanged 0.12 / 0.2 / cap 0.3)
60 fps | max step | speed jump between frames | peak speed | reversals
- Jab 2.9 cm (0.95 %) | 0.8 m/s | 1.7 m/s | 1
- Cross 4.8 cm (1.6 %) | 1.3 | 2.9 | 1
- One-Two 4.3 cm | 1.2 | 2.6 | 1
- One-Two-Hook 4.3 cm | 1.2 | 2.6 | 1
- Hook,Uppercut,Hook 4.8 cm | 1.3 | 2.9 | 1
Every 1 ms sample: speed change <= 0.35 m/s (no kink). One combo = one push in, one way back at 60, 144, 30 and jittered 60 fps.

## Tests updated deliberately (spec value pinned by the test changed: the push-in curve shape and timing)
- CameraPunchInTests.A_landed_punch_ramps_in_then_returns_along_a_squared_curve (AC19) -> ..._eases_in_holds_the_peak_then_eases_back_along_a_smoothstep: ramp smoothstep, hold, fall 1 - smoothstep.
- CameraPunchInTests.The_half_way_point_of_the_return_is_a_quarter_of_the_peak -> ..._is_half_the_peak (smoothstep(0.5) = 0.5).
- CameraPunchInTests: A_contact_is_latched..., Only_the_distance_differs... (idle window + holdSeconds); A_cross_in_the_middle_of_the_ramp... (amount at the 2nd tick is the smoothstep value).
- CameraFrameTimeTests.The_measured_peak_depends_on_the_frame_schedule -> ..._barely_depends_...: the hold makes every schedule sample the full peak.
- CameraTuningTests: new key punchIn.holdSeconds (key list, shipped numbers, negative value case), attackSeconds 0.1.
- game/scenes/smoke/SmokeCamera.cs: the "back to rest" frame allowance includes holdSeconds.
Spec text docs/specs/dynamic-fight-camera.md ("Amount a(t)" paragraph, AC18 to AC20, the "fraction of a second" sentence) still describes the old linear ramp / squared fall: needs an amendment by the Producer/designer (not in my write paths).
