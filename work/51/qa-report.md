# QA report: task 51 (slice F2, health, wear, KO, points)

VERDICT: PASS

First QA cycle for this task (not a repeat FAIL). 0 defects.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 | Core: HealthTuningTests (EveryShippedKeyIsReadWithItsShippedValue, missing key / wrong type / out of range / cross rules / all weights 0 / roundSeconds x tickRate not whole; messages name the key) | PASS |
| AC28.1 | Core: HealthBoutTests.AC28_1 (6 kinds x Fresh/Tired/Exhausted x 5 stat pairs; expected value built from the parsed data, within 1e-9, loss on exactly one tick) | PASS |
| AC28.2 | Core: AC28_2 body share, Blocked/Slipped/out-of-reach no loss, stamina off gives mult 1 | PASS |
| AC28.3 | Core: AC28_3 wear formula every tick, health never rises, wearShare 0 keeps max; HealthTuningTests wear and floor | PASS |
| AC28.4 | Core: AC28_4 (1500 ticks, health on vs off, state/phase/position/stamina/condition/strikes/brain equal) | PASS |
| AC34 | Core: mirrored same-stat traces equal tick for tick; Anvil/Ghost ratio equals factor-product ratio (read from roster and data) | PASS |
| AC-F2-1 | Core: player KO, CPU KO, double KO, KO on the last tick beats the decision (EndTick == round ticks) | PASS |
| AC-F2-2 | Core: AC_F2_2 (real brain, draws > 0 before the end, 600 more ticks with every key / override; snapshot of positions, states, phases, health, max, stamina, conditions, points, clock, result, AiRandom.Draws unchanged) | PASS |
| AC41.1 | Core: AC41_1 (6 kinds x head/body x stats x Exhausted; Blocked 0; CPU points; jab run count x weight) | PASS |
| AC41.2 | Core: AC41_2 round scored for player and CPU, even margin, draw, ended bout | PASS |
| AC-F2-3 | Core: AC41_2_AC_F2_3 (tick R x tickRate exactly, remaining seconds, 3:00, 0:01, 0:00, no change after end) | PASS |
| AC-F2-4 | Core: AC_F2_4 (11000 ticks health off vs no setup, seeded double run equal), AC28_4, per-tick budget test with health on; existing tests unchanged (diff touches only TestData.cs +3 lines). QA added tests/Core.Tests/HealthQaTests.cs: full 3-minute per-tick trace (states, phases, positions, strikes, stamina, AI draws) health-off vs no health setup under the real seeded brain, which the developer test only compared by X position | PASS |
| AC-F2-5 | Core: HealthFeelTests 5a (KO in all 10 seeds, not before 40 s), 5b (guard only, never KO'd), 5c (fundamentals script wins at least 8 of 10) on shipped data | PASS |
| AC-F2-6 | Smoke section "health": layout at 1280x720 and 960x720, fill widths each frame, six end texts, hidden when health off, New Game clean, keys dead after end | PASS (`SMOKE: health ok`) |
| AC41 (AC41.1/.2 above) | see above | PASS |
| AC-F2-7 | Playtest by the client (checklist below) | PENDING client |

Spec rules R1-R9 were read against src/Core/Bout.cs, Health.cs, BoutResult.cs: order of steps (damage and points of both strikes, then KO check, then stamina settle, then clock/decision) matches R5; the frozen early return in `Bout.Tick` precedes all ticking so no AI draws occur after the end; the first-tick-of-bout KO beats time-up (`else if`).

## Commands
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) (re-run after adding the QA test: still 0/0) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed 0, Passed 1862, Skipped 1 (pre-existing CameraQaTests skip, qa-report D1 of an earlier task); the new QA test and HealthFeel tests also pass in a filtered run |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | ok |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` (timeout 300 s, finished in ~289 s) | 0 | `SMOKE: PASS after 17341 physics frames`; no `ERROR`, `SCRIPT ERROR`, `Unhandled exception` |

No Godot process of mine is left running. Working tree after the runs: only the new QA test file and this report.

## Other checks
- API-drift scan (changed .cs in src/ game/ tests/): no Godot 3 names (`Spatial`, `KinematicBody`, `.Translation`, `yield`, string `Connect`, `Godot.Object`, `OS.GetTicksMsec`, `EditorHint`, `[Remote]`, `[Puppet]`). Only "hit" was the substring in `uid://` lines of `.cs.uid` files (false positive). PASS.
- No external assets: no image, model, font, audio or .tres/.res file in the diff. PASS.
- Absolute or user-specific paths in changed code and data: none. PASS.
- Protected paths (.claude/, .github/, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes): not touched by the diff. PASS.
- Magic numbers: all tunables are read from data/balance/fight-feel.json (headDamage retuned 3/6/7/7 to 2/4/5/5 per spec, `boutEnd.roundSeconds` 180 replaces `Main.RoundSeconds`). Parser ranges are the spec's validation ranges. HUD layout constants are named (`ClockHeight`, `BarY`, `BarHeight`, `ClockY`, `FillColor`). Observations only, no defect: SmokeHealth.cs computes the expected "Round time" with literals 3600 and 60 (the 60 Hz tick rate) instead of reading `tickRate`; the HUD end-text size 56 and clock size 36 are inline font sizes in the same style as the existing labels.
- KB: every backticked path in docs/kb exists; every project.godot [input] action is in docs/kb/input-map.md; project.godot unchanged. docs/kb has no health, KO or clock entry yet (kb-keeper step is next; ui-map.md and feature-map.md should get the health bars, clock and end text).
- Diff size note: ~1550 lines, 3 systems; G1 re-ask was answered by the client (accepted).

## Defects
None.

## Playtest checklist for the client (AC-F2-7, all PENDING)
1. Start a fight: above each stamina bar there is a full blue health bar (YOU top-left, CPU top-right), and a clock at the top centre counts down from 3:00. The Contact, Combo and Hit text sit below the clock.
2. Land jabs, then crosses and hooks on the CPU: its bar shrinks a little with each jab and more with each power punch; a punch it blocks or slips does not move the bar. Pick Anvil against Ghost, then Ghost against Anvil: Anvil's punches take clearly bigger bites.
3. Stand still with your hands down and let the CPU hit you: your bar shrinks (a KO in about a minute); then hold guard (S) and it barely moves (only body jabs get through). After mashing until you are EXHAUSTED, your punches take visibly smaller bites than when FRESH.
4. Empty the CPU's bar: the fight stops at once, nobody moves, and the screen shows "KO - YOU WIN" with the round time; Escape returns to the menu, and New Game starts with both bars full and the clock at 3:00.
5. Play to 0:00 without a KO (or just guard): the fight stops and the screen shows "YOU WIN ON POINTS", "CPU WINS ON POINTS" or "DRAW" with a 10-9 or 10-10 card and both punch-point totals; the side that landed more clean punches wins.

VERDICT: PASS
