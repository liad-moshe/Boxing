# Plan: task 14 round 2, upper-body lean smoothing

- [x] 1. SmoothingTuning.UpperBodyFrames parsed + validated (>= 1, named in error). Test: FootworkTuningTests (AC1).
- [x] 2. Repro test first: slip then jab/cross, both stances/sides, per-tick change of yaw/roll/dip <= L (AC27). Fails before the fix.
- [x] 3. Core `UpperBodyLean` (raw targets + slew limit, reuses Footwork.Slew). Tests: steady state AC26, flip/idle AC28, contact AC29, head height AC30, shipped caps AC31.
- [x] 4. Adapter: FighterFootwork/FightController/OpponentController feed the lean to FighterAnimator.Apply; footwork off = raw blend as on main.
- [x] 5. Update AC12 test (UpperDipH steady-state) to match smoothed dip.
- [x] 6. Smoke AC33: slip cancelled into cross/jab, Head/Torso yaw+roll per-tick change <= L.
- [x] 7. Run build, test, build-solutions, smoke.
