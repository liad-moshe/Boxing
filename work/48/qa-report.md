# QA report, task 48 (stamina F1), playtest fix 1 re-check

## Playtest fix 1 re-check
Change under test: `tiredStartupExtraFrames` 1 to 3 and `exhaustedStartupExtraFrames` 2 to 6 in data/balance/fight-feel.json, plus spec wording (R5, Balance values, playtest item 2). No code change.

VERDICT: PASS

### Commands (docs/process/commands.md, in order, Git Bash)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 1755, Skipped 1 (pre-existing CameraQaTests skip), Total 1756 |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `timeout 300 godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS after 16783 physics frames`, `SMOKE: stamina ok`, 0 hits for ERROR / SCRIPT ERROR / Unhandled exception |

After adding the QA test file below: the 6 new tests pass (total 1762 with the skip: 1761 pass). No Godot process was left running.

### Criteria still holding with the new values
| AC | How verified | Result |
|---|---|---|
| AC33.7 extra Startup | StaminaFighterTests (Startup = base + Extra(condition), read from data), StaminaBoutTests `AnExhaustedCpuPressIsNotRefusedAndStartsWithTheExhaustedExtraStartup` (Exhausted CPU press, jab Startup 5+6 = 11), QA `AJabPressedOnATickStartsOnThatTickAndSpendsExactlyTheConditionStartup` (Startup 5 / 8 / 11, press tick unchanged) | PASS |
| AC-F1-3 smooth pose | StaminaFeelTests `ALongerStartupSpreadsTheWindUpWithNoOvershootAndNoBiggerStepThanTheNormalPunch`, Tired and Exhausted, all six punches including the slowest (rear hook, rear uppercut: Startup 14 ticks Exhausted): no overshoot, no step bigger than the Fresh punch | PASS |
| AC-F1-4 masher and patient boxer | StaminaFeelTests masher (Tired < 8 s, Exhausted < 12 s, presses still work at 0) and paced-jab / one-two tests (never leave Fresh). QA measured the masher: Tired at 4.00 s, Exhausted at 5.75 s (matches the spec's hand estimate of about 4 s and 6 s) | PASS |
| Slips and guard unchanged | QA `SlipsAndGuardGetNoExtraStartupWhenExhausted` (both slips keep base Startup at 0 stamina); player-moves.json not in the diff; guard has no Startup extra in code (only punches read `StartupExtraFrames`, PlayerFighter.cs:435) | PASS |
| Stamina smoke section | `SMOKE: stamina ok` in the smoke output | PASS |

Hard-coded old values: grep of src/, game/ and tests/ for `StartupExtraFrames` shows every test reads the value from `TestData.Stamina()`. The only literal numbers are the parser ranges (0 to 4, 0 to 6; unchanged) and the new QA test, which pins 3 and 6 on purpose. No `1` / `2` hard-coded for the extra frames.

### Spec numbers re-derived (player-moves.json startups: jab 5, cross 7, lead hook 7, lead uppercut 7, rear hook 8, rear uppercut 8; tickRate 60; 1 tick = 16.67 ms)
- Jab 5 / 8 / 11 ticks = 83 / 133 / 183 ms; +50 ms and +100 ms; +60% and +120%. Correct.
- Cross, lead hook, lead uppercut 7 / 10 / 13 = 117 / 167 / 217 ms; +43% and +86%. Correct.
- Rear hook, rear uppercut 8 / 11 / 14 = 133 / 183 / 233 ms; +38% (37.5) and +75%. Correct.
- Whole jab 14 to 17 and 20 ticks (5+2+7); whole rear hook 24 to 27 and 30 (8+3+13). Correct.
- Wording: no place says tired boxers punch slower as a boxing fact; fight-feel.json comment and spec R5 keep GAMEPLAY ABSTRACTION labels ([S23][S24], "game penalty, not a boxing claim"). The playtest item 2 says "take clearly longer to land", describing the game, not boxing.

### API-drift scan
No `src/` or `game/` `.cs` change in this fix (diff is data and docs only); the only new `.cs` is the QA test, which uses no Godot API. 0 hits.
Other checks: no asset files added; no protected path touched; KB unaffected (no src/game change).

### Defects
None.

### Files written
- tests/Core.Tests/QaStaminaPlaytestFix1Tests.cs (6 test cases, QA acceptance for the new values; untracked, the Producer commits it)
- work/48/qa-report.md

### Playtest checklist for the client (updated)
1. Start a fight: YOU bar (top-left) and CPU bar (top-right) are full and say FRESH; two small marks on each bar show where TIRED and EXHAUSTED begin.
2. Tap jab (J) as fast as you can for about 6 seconds. The word turns TIRED after about 4 s and EXHAUSTED after about 6 s. Feel the wind-up: a Fresh jab starts in 83 ms, a Tired jab in 133 ms, an Exhausted jab in 183 ms (about twice as long to reach the target; the glove visibly winds up more slowly). Every key press still throws a punch at once.
3. Stop and stand still: after about half a second the bar refills and the word returns to FRESH after a few seconds. Repeat while holding guard (S): it refills noticeably slower.
4. Play patiently (one jab or one-two, then wait a moment): the bar is full before each punch and you never see TIRED. Slipping (Q or E) and blocking CPU punches with guard each cost a small bite. Slips and guard are not slower when tired (that idea is issue #50, not built).
5. Watch the CPU bar: it drops when the CPU punches, slips or blocks and refills when it backs off; its word changes too. Go back to the menu and start New Game: both bars are full again.

VERDICT: PASS
