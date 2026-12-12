# Task 38 findings (from the developer's report, written by the Producer)

## Measured
- Main smoke today: 13,324 frames, 222,382 ms. The engine paces physics at 60 ticks per real second even headless, so it takes about frames / 60 s.
- `godot --headless --fixed-fps 60 ...` (no real-time sync, one physics tick per frame): the same 13,324 frames, per-section frame counts identical to the baseline. Five runs in a row: 18, 14, 16, 15, 15 s, all `SMOKE: PASS`, 0 ERROR lines. About 6% of the 300 s CI limit.
- In-process stepping is not possible: the tick pacing is in the engine main loop and a node cannot disable it.
- `dotnet test` takes about 2 min. #34 added about 830 lines of tests, which slow `dotnet test`; it did not change the smoke length.

## Agent hang: root cause NOT reproduced
- Both the smoke (222 s) and `dotnet test` (about 2 min) pass the Bash tool's 180 s auto-background point, even with an explicit timeout of 600000. Until the agent waits for the completion notice, the command looks hung and godot or dotnet is left running. This is a likely explanation, not a proven one.
- Ruled out: godot hanging, godot surviving a `timeout` kill, a leftover testhost.
- Found: `dotnet build` and `dotnet test` leave idle `dotnet.exe` (MSBuild server) and `VBCSCompiler.exe` processes. `dotnet build-server shutdown` stops them.
- Would settle the rest: the transcript or process list of an actual hung QA run.

## Choice
`--fixed-fps 60` for the smoke. It changes protected files (commands.md, the CI workflow, agent definitions): see governance-proposal.md. Only a comment in game/scenes/smoke/SmokeFight.cs changed in code.
