# Plan, task 18 (narrow-window camera fallback)

Rule (spec 4a): in Follow, X = clamp(S, min(lo, mid), max(hi, mid)), lo = R + m - W/2, hi = L - m + W/2, mid = (L + R) / 2; then limit (b).
Feasible (gap + 2m <= W): lo <= hi so min(lo,mid)=lo, max(hi,mid)=hi: identical to before. Infeasible: both bounds = mid.

- [x] 1. Golden trace (AC26): capture camera X per tick of the walk (ring.playerX -> minX -> minimum-separation point -> minX) at 16:9 and 21:9 from the UNMODIFIED rig; commit as tests/Core.Tests/GoldenFollowTrace.cs. Test: Widescreen_trace_matches_golden (within 1e-12). Passes before and after.
- [x] 2. Failing tests, AC25 (CameraNarrowWindowTests.cs): 4:3 and 1:1 walk, per tick (1) feasible => both roots inside margins; (2) infeasible => X == (p+o)/2 within 1e-9; (3) |dX| <= walk*dt + 1e-9 on every tick incl. boundary crossings both ways; (4) settled rig, gap just above and just below the boundary => same X within 1e-9. Must fail on the old rig.
- [x] 3. Reword existing tests for AC11/AC12: AC11 test also asserts the infeasible-tick centring for 4:3 (and 1:1); AC12 test asserts the walk-step limit at every aspect (drop the `aspect > 1.7` exemption); `The_aspect_is_read_every_frame` expects the midpoint at aspect 1.0 instead of the plain blend.
- [x] 4. Implement the rule in FightCameraRig.ApplyLimits (src/Core only).
- [x] 5. Un-skip D2 (The_follow_camera_is_never_faster_than_the_walk_on_narrow_windows); D1 stays skipped.
- [x] 6. Full checks: dotnet build Boxing.sln -warnaserror, dotnet test tests/Core.Tests, godot build-solutions and smoke. Write dev-notes.md.
