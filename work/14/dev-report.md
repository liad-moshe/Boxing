# Dev report, task 14 round 2
Core: new src/Core/UpperBodyLean.cs (Raw + slew-limited Step for yaw, roll, dip; reuses Footwork.Slew, now internal). SmoothingTuning.UpperBodyFrames parsed/validated. Removed unused Footwork.UpperDipH (AC12 now covered by the settled head-height test).
Adapter: FighterFootwork.Lean, FighterAnimator.Apply(pose, offset, UpperBodyPose?) (null = raw blend as on main), FightController/OpponentController pass it.
Tests: UpperBodyLeanTests (AC26-AC31; repro failed 11 tests with raw behaviour before the fix), tuning tests (AC1). Smoke: AC33 head/torso per-tick rotation for 4 slip/punch combos x 2 stances.
Not verifiable headless: how it looks (visual feel), smoke limit is the summed yaw+roll limit as one rotation angle.
