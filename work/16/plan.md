
## Playtest tweak (closer zoom) - developer note, 2026-12-01
Data retuned by the designer (endDistanceM 3.1, endHeightM 1.6, endLookHeightM 1.0, edgeMarginM 0.4). No src/Core or game/ change was needed: the rig already matches the reworded spec. Tests updated to the new spec wording, expected values computed from the spec formulas (width = 2 x tan(fov/2) x distance x aspect; limit (a) bounds; clamp (b)), not from rig output.
- [x] CameraTuningTests: shipped literals 3.1 / 1.6 / 1.0 / 0.4; maxM boundary 0.44 -> 0.31 (0.1 x 3.1); extra bad case maxM 0.32.
- [x] CameraRigFollowTests AC8: settled X equals the spec value (raw target where no limit binds, p >= about -1.84 m at 16:9; the constant lowest X of -0.67 m where limit (a) binds); monotone-sweep test is now "never larger, strictly smaller while no limit binds, constant while (a) holds". AC9: added precondition that no limit binds for -1.5 -> -0.5. AC11: the "check ran" count is computed from the formula (4:3 is only feasible for gap <= about 3.05 m), no more "> 100". Removed unused WalkTickCount.
- [x] CameraPunchInTests AC21: contacts and walk now stay within cross reach (neither limit binds there; before, the script walked to minX where limit (a) binds and the narrower push-in frame moved X). AC22 worst case: gap = cross reach (player X 0.25), frame rules asserted at 4:3 too.
- [x] CameraQaTests: D1 and D2 stay Skip-marked; D2 reason updated with the new snap numbers (0.73 m per tick at 4:3 at player X about -1.55 m, 0.63 m at 1:1).
- [x] CameraRigIntroTests, CameraProjectionTests, SmokeCamera (1280x720 already set): unchanged, still green.
Checks: build 0 warnings / 0 errors; dotnet test 447 passed, 0 failed, 2 skipped; build-solutions ok; smoke SMOKE: PASS, grep clean.
Noticed, not changed (out of scope): 4:3 snap is 0.73 m in one tick (spec text says "up to about 0.5 m").
