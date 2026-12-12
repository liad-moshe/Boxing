# Governance proposal 38 (protected paths: client applies)

## 1. docs/process/commands.md, check 4
Reason: the smoke is paced by the wall clock (222 s). With `--fixed-fps 60` it takes about 17 s with the same 13,324 frames and checks.
```diff
-| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit code 0, ...
+| 4 | `godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn` | exit code 0, ...
```
and in the one-liner: `out=$(godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn 2>&1)`.
Also fix "about 120 physics frames" to "about 13,300 physics frames (about 17 s)".

Add a section:
```
## Long commands (agents)
- Timings on the reference machine: dotnet build about 10 s, dotnet test about 2 min, smoke about 17 s (with --fixed-fps 60; about 222 s without it).
- The Bash tool moves any command over 180 s to the background even when timeout is set (max 600000 ms).
  Run long commands in the foreground with an explicit timeout (up to 600000), and if one is moved to the background,
  wait for its completion notice. Never start a second copy meanwhile.
- At the end of a run no godot, dotnet, testhost or VBCSCompiler process you started may be left running
  (check with tasklist; `dotnet build-server shutdown` stops the build servers).
```

## 2. .github/workflows/ci.yml, smoke step
```diff
-          out="$(timeout 300 godot --headless --path . res://game/scenes/smoke/Smoke.tscn 2>&1)"
+          out="$(timeout 300 godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn 2>&1)"
```
The 300 s timeout stays as it is (not raised).

## 2b. .github/workflows/release.yml, smoke step (line 72; found by QA, same command as ci.yml)
```diff
-          out="$(timeout 300 godot --headless --path . res://game/scenes/smoke/Smoke.tscn 2>&1)"
+          out="$(timeout 300 godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn 2>&1)"
```
Apply it together with section 2, so the release build and the PR build run the same smoke.

## 3. .claude/agents/qa.md and developer.md
Add under the rules:
```
- The smoke is run as in docs/process/commands.md (with --fixed-fps 60, about 17 s). `dotnet test` takes about 2 min.
- Run long commands in the FOREGROUND with an explicit timeout (tool max 600000 ms). Never run_in_background.
  If the tool moves a command to the background (after 180 s), wait for its completion notice; do not start it again.
- Before you report, no godot, dotnet, testhost or VBCSCompiler process that you started may still run
  (tasklist; `dotnet build-server shutdown`). Kill only your own processes.
```
