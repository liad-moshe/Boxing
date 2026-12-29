# Task 57 QA report: points-decision end text cut off on narrow windows

VERDICT: PASS

No defects. Verified on branch task/57-end-text-fit at ef737f6.

## Acceptance criteria (the brief's "Done" line)
| AC# | Criterion | How verified | Result |
|---|---|---|---|
| 1 | Every outcome text fits at 800x600, 960x720, 1024x768, 1280x720, 1920x1080 | Smoke `end-text` section (`SmokeEndText.cs`): KO win, KO loss, double KO, both decisions, draw, plus decimal totals | PASS |
| 2 | It overlaps no other HUD text, bar or clock | Same section, against the clock, Contact, Combo, Hit, Counter, Target, hint, both health and stamina bars, tags and words | PASS |
| 3 | Resize while the text is showing | Same section ends each bout at 800x600, then grows to 1920x1080 and shrinks back to 800x600 | PASS |
| 4 | The smoke check fails before the fix | Scratch copy with `HealthHud.cs` from main: smoke exit 1, `SMOKE: FAIL`, 20 "does not fit" entries (points decisions and draws at 800, 960 and 1024 wide; text 1042 to 1168 px at font 56) | PASS |
| 5 | Wording and rules unchanged (brief constraint) | Diff review: only the label's font size changes; `BoutReadout.EndLines` untouched | PASS |
| 6 | Unit coverage of the sizing rule | `TextFitTests` | PASS |

Extra check (scratch probe, not committed): the same eight cases also at 960x600, 1000x648, 1100x650, 1152x648 (the default
window) and 2560x1440: no failure.

## Readability
Font size of the end text at 800x600 (the narrowest required size):

| Text | Font size |
|---|---|
| KO, KO loss, double KO | 56 (unchanged) |
| You / CPU wins on points, three-digit totals | 41 |
| Draw, three-digit totals | **40**: smallest reachable with the shipped scoring data (whole-number weights) |
| Decimal totals ("120.5"), win / draw: needs a data change | 37 / **36**: smallest reached in any test |

All stay larger than the other in-fight texts (Combo 32, Target 28, hint 20). At 1280 wide and up the size is 56 in every case.
At 800x600 the text ends 10 px above the "Target:" line. Headless runs check geometry only, so the look is for the playtest.

## Commands
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 warnings, 0 errors |
| 2 | `dotnet test tests/Core.Tests` | 0 | 2307 passed, 0 failed, 1 skipped (a camera test, not from this task) |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | ok |
| 4 | smoke (documented command, with `timeout 590`) | 0 | `SMOKE: PASS`, `SMOKE: end text ok`, no `ERROR` / `SCRIPT ERROR` / `Unhandled exception`; 399 s |
| 4b | smoke as CI runs it (`--fixed-fps 60`, `timeout 300`) | 0 | `SMOKE: PASS`, no error lines; 25 s (the new section adds 480 frames) |

No Godot process was left running, and the working tree was clean after the runs.

## Scans
- API drift (changed `.cs` files in game/ and src/): no Godot 3 names.
- External assets in the diff: none.
- KB: every backticked path exists and every project.godot input action is listed. The KB text is now out of date for this
  task (`docs/kb/ui-map.md` says the EndText label is 56 pt; `TextFit` and `SmokeEndText.cs` are not in
  `docs/kb/feature-map.md`), so the kb-keeper step applies.

## Outside this task (not defects of the fix)
- The bottom controls hint is cut off in windows narrower than 1034 px (developer's figure, not re-measured). Unchanged.
- In a window less than about 590 px tall, the end text would reach the "Target:" line. This comes from the fixed top position
  and was the same before the fix; all the required sizes are 600 px tall or more.

## Playtest checklist (client)
Keys: A / D move, J / K jab / cross, U / I hook, M / , uppercut, L body (hold), S guard, Q / E slip, Esc menu.
To resize the game window, drag its edge or corner with the mouse, or use the maximize button. In Windows, Win + Left arrow
snaps it to half the screen, which is a quick way to get a narrow window.

1. Make the window narrow (about half a 1920 screen), start a fight and last the full 3 minutes (hold S, tap J now and then).
   The result, the score line with "Punch points" and "Esc: menu" are all fully visible, with space on both sides.
2. While that result is still on screen, drag the window narrower, then wider, then maximize it. The text shrinks and grows
   with the window and is never cut off.
3. At the narrowest size you would really play at, the result is still easy to read and does not cover the health bars, the
   clock, any other message or the "Target:" line. (The key list at the very bottom may be cut off: known, not part of this fix.)
4. In a new fight, stand still with your hands down until you are knocked out (about a minute). "KO - CPU WINS" shows large and
   fully visible in both a narrow and a wide window.
5. Press Esc, choose New Game: the new fight starts with full bars, 3:00 on the clock and no result text, and plays as before.
