# Dev notes, task 18

## What changed
- src/Core/FightCameraRig.cs, ApplyLimits (a): X = clamp(S, min(lo, mid), max(hi, mid)); lo = R + m - W/2, hi = L - m + W/2, mid = (L + R) / 2; limit (b) unchanged and still last. The "skip when infeasible" branch is gone. No tunable, camera.json untouched (the Producer/designer already updated its comment).
- tests/Core.Tests/GoldenFollowTraceTests.cs (new): AC26 golden trace (about 160 X values per aspect, 16:9 and 21:9) captured from the UNMODIFIED rig (commit 30bc3eb), compared within 1e-12. Passed before and after the change.
- tests/Core.Tests/CameraNarrowWindowTests.cs (new): AC25 (1) to (4) at 4:3 and 1:1, with own width formula; written first and failed on the old rig (0.43 m / 0.63 m jumps).
- tests/Core.Tests/CameraRigFollowTests.cs: AC11 test also checks that infeasible ticks centre the roots; AC12 test now asserts the walk-step limit at every aspect (the 4:3 exemption is gone); The_aspect_is_read_every_frame now expects the midpoint at aspect 1.0.
- tests/Core.Tests/CameraQaTests.cs: D2 un-skipped (4:3 and 1:1 pass). D1 still skipped.

## Results
dotnet build Boxing.sln -warnaserror: 0 warnings, 0 errors. dotnet test: 463 passed, 0 failed, 1 skipped (D1). godot --build-solutions exit 0. Smoke: PASS.

## Odd
- The very first smoke run right after --build-solutions exited 1 with no PASS line (output not captured); two reruns passed with exit 0 and no ERROR lines. Likely first-run assembly rebuild noise, not the camera change; flagged for QA to re-run.
- The walk used for the golden trace and AC25 is ring.playerX -> minX -> (opponentX - minSeparationM) -> minX.
