# Plan: task 14 playtest fixes (PR #15)

- [x] 1. Tuning: parse `smoothing.transitionFrames` (Core record `SmoothingTuning`, positive int, bad data throws naming the key). Test: FootworkTuningTests (shipped value 12, missing, 0).
- [x] 2. Core slew limit in `Footwork.Step` for sideways shift, forward shift, pelvis yaw, rear foot yaw, rear heel lift. Tests AC21 (settled == steady state), AC22 (per-tick limits slip->cross, both stances, converges), AC23 (mirror sequences, no overshoot, Left->Right flip within 2x frames). Existing AC11/12/13 tests evaluated after settling.
- [x] 3. Adapter keeps using Core (no change needed); smoke AC25: slip then opposite punch, pelvis (Waistband) per-tick world move below the AC22 limit in metres.
- [x] 4. Flicker: find root cause, add repro check (smoke: waistband/shorts/torso do not overlap coplanar surfaces; in-scene check) and fix.
- [x] 5. Shorts: tapered/rounded procedural shape, smaller; legs do not clip (smoke check: leg tops inside shorts only at the hip, sizes vs hips). Adapter still moves `Shorts`/`Waistband` nodes by name.
- [x] 6. Run build, tests, build-solutions, smoke. Write dev-report.md.
