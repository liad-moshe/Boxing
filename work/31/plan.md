# Plan task 31: de-flake the headless smoke camera checks

Root cause hypothesis (QA code read): FightCamera._Process ticks the rig with the render-frame delta (capped at 0.1 s); the smoke
counts physics frames, and headless render frames are wall-clock timed, so peak push-in (sampled per render frame, ramp 0.04 s) and
the camera trace samples vary with machine hiccups.

- [x] 1. Repro A (deterministic, unit): tests/Core.Tests/CameraFrameTimeTests.cs feeds the rig the same contact with different frame
      schedules and shows the sampled peak push-in changes (1/60 s steps: ~0.112 for the jab; one 0.1 s hitch frame: ~0.077).
- [x] 2. Repro B (evidence from the real headless run): temporary diagnostic in FightCamera._Process printing frame deltas
      (histogram, max, count over 0.03 s); one background smoke run on main code; numbers pasted below. Remove the diagnostic after.
- [x] 3. Fix: FightCamera gets a static `FixedStepSeconds` (0 = off, the game). When set (smoke only) the camera ticks from
      _PhysicsProcess with that fixed step and _Process does nothing, so the camera follows physics frames exactly.
      Test: unit test of the schedule-independence the fix relies on (a fixed step always gives the same peak).
- [x] 4. Smoke.cs sets the fixed step in _Ready (to 1/PhysicsTicksPerSecond); the camera checks keep their tolerances (check 0.02 vs
      measured ~0.008/0.013); the "two live runs agree to a small jitter" comment/tolerance in SmokeAim stays (can now be tight; measure).
- [x] 5. Four checks + 3 consecutive smoke runs.

## Evidence
- Repro B, diagnostic on main code (temporary, removed), one headless smoke run: 12844 physics frames (step 0.0167 s) but 30000+
  render frames reaching FightCamera._Process, mean dt 0.0071 s (render is not tied to physics headless), 80 frames over 30 ms,
  2 frames at or over 0.1 s (max 0.15 s, in the intro hold). Typical hitches seen in Follow: 0.040 to 0.078 s. That run happened
  to pass. The 0.04 s ramp of the jab/cross is sampled by these frames, so a 0.06 to 0.1 s frame right after a contact skips the ramp
  top and the measured peak drops (0.081 and 0.128 in QA's failures; unit test shows 0.077 with one 0.1 s frame). The body-key camera
  samples compare two live runs whose hitches fall at different frames, hence the 0.05 tolerance and "sample 103".
- Repro A: tests/Core.Tests/CameraFrameTimeTests.cs (passes: pins the dependence and that a fixed 1/60 step measures the same peak
  every time, jab ~0.112 vs 0.12 and cross ~0.187 vs 0.2, both inside the smoke's unchanged 0.02 tolerance).
- Fix: static `FightCamera.PhysicsDriven` (false in the game; Smoke._Ready sets it). Camera ticks from _PhysicsProcess with the
  physics delta; _Process then does nothing. Assertions untouched, except the body-key camera comparison tolerance 0.05 -> 1e-3
  (tighter, since the two runs are now identical).
- Result: 3 consecutive smoke runs after the fix: SMOKE: PASS x3, 12844 frames, 215 s each, no ERROR lines; build 0 warn, 1040 tests passed.
