# QA report, task 38

VERDICT: PASS

## Verification
| Item | How verified | Result |
|---|---|---|
| Smoke with `--fixed-fps 60`, 3 runs | foreground runs | PASS x3, exit 0, 16 / 15 / 15 s, 13324 physics frames each, 0 ERROR lines |
| Section frame counts identical run to run | diff of `SMOKE: timing` lines (ms removed) | identical, 18 sections: select 14, fight 674, stance-orthodox 902, stance-southpaw 972, footwork 1574, camera 1572, contact 6036 (no-rule-change 930, 4 landed 623 each, missed 352, body-key 918, short-head-miss 474, mixed-one-two 870), hooks 1454, total 13324 |
| Without flag (1 run) | foreground, auto-backgrounded at 180 s, waited for notice | exit 0, 222.4 s (222353 ms), `SMOKE: PASS after 13324 physics frames`, 0 ERROR lines |
| Flag vs no flag | diff of all non-ms output | frame counts per section and all other SMOKE lines identical (143 lines); no check skipped |
| Assertions/thresholds untouched | `git diff main...HEAD -- game` | only a comment in SmokeFight.cs (3+/2-); nothing else in game/ or src/ |

## Commands
1. `dotnet build Boxing.sln -warnaserror`: exit 0, 0 Warning(s), 0 Error(s)
2. `dotnet test tests/Core.Tests`: exit 0, Failed 0, Passed 1369, Skipped 1 (a CameraQaTests skip, not in this diff), 2 m 13 s
3. `godot --headless --path . --build-solutions --quit`: exit 0, working tree stayed clean
4. smoke: see above

API-drift scan: no hits (the only changed .cs lines are a comment). External assets: none added. KB: all backticked paths in docs/kb exist; every project.godot input action is listed in input-map.md.

## Governance proposal check (read only)
- commands.md: the quoted check-4 row, the one-liner and "about 120 physics frames" all exist as quoted. OK.
- ci.yml line 89 matches the quoted old text. OK.
- **Gap:** `.github/workflows/release.yml` line 72 has the same smoke command (`timeout 300 godot --headless --path . ...`) and is not in the proposal. Without the flag it stays on the 222 s wall-clock path. Recommend adding it as item 2b.
- qa.md and developer.md: the "Rules" sections exist in both (qa.md line 63, developer.md line 62), and the proposed text fits. In qa.md, "Never run_in_background" matches the Producer's instruction; the 15-line report format is unaffected.
- The "Bash moves commands over 180 s to the background" note is confirmed: the no-flag smoke and `dotnet test` (139 s, below the limit here) behave as described. The 222 s smoke was moved to the background.
- Agent hang root cause: not independently reproduced, and I did not try. After my runs, no stray godot/testhost/VBCSCompiler was left. Two idle dotnet.exe (MSBuild server) processes existed after the build and test, and `dotnet build-server shutdown` removed them, as the findings say.

## Cleanup
Final tasklist: no godot, dotnet, testhost or VBCSCompiler process running.

## Playtest checklist (client)
This task changes no gameplay. Optional sanity check:
1. Run the game from the editor: the fight scene loads as before.
2. Orthodox and southpaw stances, footwork, jab/cross and hooks respond as before.
3. Camera push-in during combos looks as in #34.
4. After the client applies the proposal, CI smoke finishes in about 20 s instead of about 222 s.
5. A QA run's progress notes show it waiting for a backgrounded command instead of restarting it.
