# QA report: task 55, slice F4 "Overcommit and counters" (re-check of commit cf6b5ba)

VERDICT: PASS

The one defect of cycle 1 (AC-F4-1 inside the CPU's own combo reset) is fixed, following the R6 clarification after G2
(game-designer, option a). All criteria pass. AC-F4-4 is the client playtest.

## Acceptance criteria

"QA" tests are in `tests/Core.Tests/QaOvercommitAcceptanceTests.cs`, written from the spec without the developer's test helpers.

| AC | How verified | Result |
|---|---|---|
| AC1 | `Qa_AC1_EveryKeyIsReadWithItsShippedValue`, `Qa_AC1_AMissingWrongTypedOrOutOfRangeKeyThrowsNamingIt` (76 damaged copies, edges accepted) | PASS |
| AC21.1 | `Qa_AC21_1_...` (five punches, head and body, both boxers; out of reach, short head miss, slipped cross); `Qa_R1_ContactOnAnyActiveTickIsNotAWhiff` | PASS |
| AC21.2 | `Qa_AC21_2_...` (tick-by-tick equal to a bout without the setup, both boxers) | PASS |
| AC21.3 | `Qa_AC21_3_WhiffExtraIsPaidOnce...`, `Qa_AC21_3_ACancelOnAnyRecoveryTick...` (every Recovery tick, slips and named follow-ups), `Qa_R2_...OnW...` | PASS |
| AC21.4 | `Qa_AC21_4_TheC7ResetStartsAfterTheLongerRecovery`, `Qa_AC21_4_ThePoseEasesBack...` (both stances) | PASS |
| AC22.1 | `Qa_AC22_1_...` (5004 contact ticks per side: every tick of each window and around it, whiffed, Landed and Blocked, every attacker punch and target, Tired and Exhausted; slip, guard, Idle, flow punch, slip-counter) | PASS |
| AC22.2 | `Qa_AC22_2_...` (health, wear and points; Fresh, Tired, Exhausted; equal to F2 when not a Counter); `Qa_R4_...` (no stun, no charge) | PASS |
| AC22.3 | `Qa_AC22_3_...` (all power punch pairs, contact offsets -3 to +3) | PASS |
| AC22.4 | `Qa_AC22_4_...` (all punches, head and torso, frame counts, 3000 ticks of stacking) | PASS |
| AC22.5 | Headless smoke section `counter` (developer's `SmokeCounter.cs`, assertions reviewed: text, colour, duration, hidden on ordinary/blocked/slipped, layout at 1280x720, 960x720, 1152x648); `Qa_R5_ANewerCounterReplacesTheText...`; QA layout measurement (below) | PASS |
| AC-F4-1 | `Qa_AC_F4_1_...` (five kinds on W + delay, one draw, Counter; guarding CPU; broken conditions, now including the CPU's own reset; shipped chance gave 542 of 1000; 3000 random CPU histories; 60 ordinary bouts); `Qa_R6_...` (Tired and Exhausted timing) | PASS |
| AC23 | Re-run after the fix. `Qa_AC23_...`, independent scripts: fundamentals better in 10 of 10 seeds, M = 83, F = 0. The developer test's per-seed rows are identical to `work/55/ac23.md`. Shipped values unchanged | PASS |
| AC-F4-2 | Golden hash recomputed on an export of `main` (7092d0f): `16685237770633258676`, same on the branch (rechecked at cf6b5ba). 40 extra random-input seeds (87168 ticks) also identical between `main` and branch. `Qa_AC_F4_2_...` (determinism, inert without setup); developer's budget test passes. The only change to an existing test file is 3 added lines in `TestData.cs` | PASS |
| AC-F4-3 | `Qa_AC_F4_3_TheForgivingBandsOfF2StillHold`, without and with range | PASS |
| AC-F4-4 | Playtest checklist below | Client, at G3 |

## Command results

| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 warnings, 0 errors |
| 2 | `dotnet test tests/Core.Tests` | 0 | 2303 passed, 0 failed, 1 skipped (pre-existing), 2304 total |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | no tracked file rewritten |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | `SMOKE: PASS`, no `ERROR` / `SCRIPT ERROR` / `Unhandled exception`, 392 s |
| 4b | same with `--fixed-fps 60` (as CI) | 0 | `SMOKE: PASS`, no forbidden strings, 26 s |

Run 4 uses the wall clock (issue #38) and needs more than 300 s on this machine; CI uses `--fixed-fps 60`, so it is not affected.

## Scans

- API drift (17 changed `.cs` files in game/ and src/): **no hits**.
- External assets: none added. No `#pragma` or warning suppression. No protected path changed.
- KB: no missing backticked path; every `[input]` action is in `docs/kb/input-map.md`.

## Re-check of defect 1 (AC-F4-1), fixed

The fix: the brain's view has a new yes/no value, `CpuCanCounter`, from `PlayerFighter.CanStartNextTick`. A CPU that cannot start
the cross draws nothing, presses nothing, does not enter Recover and does not check that whiff again. The brain still receives only
numbers and yes/no values.

Verified independently (all in `tests/Core.Tests/QaOvercommitAcceptanceTests.cs`):
- `Qa_AC_F4_1_AnIdleCpuInsideItsOwnResetNeitherDraws...` (replaces the four old tests; reset ticks 2 to 10): every tick equals a
  bout whose punish chance is 0.
- `Qa_AC_F4_1_ACpuThatCanStartTheCross...`: it still punishes on the check tick after the reset, and inside the reset after a jab.
- `Qa_AC_F4_1_ThePunishHappensExactlyWhenARealCrossPressWouldStart`: 3000 random CPU histories; the punish happens exactly when a
  real cross press on that tick would start (329 punished, 434 free but in reset, 2237 busy).
- `Qa_AC_F4_1_InOrdinaryPlayEveryPunishPressStartsOnItsOwnTick`: 60 bouts, 423 punish presses, none late or lost.
- Against the pre-fix `src/` (ecbbefa, in a scratch copy), 11 of the 22 `Qa_AC_F4_1` tests fail, so they detect the defect.

No open defects.

## Observations (not defects of this slice)

- **End text position** (moved to y = 262): all end texts are 237 px high (y 262 to 499), below the "Counter!" line (ends 259), and
  clear of the "Target:" label at 1280x720, 1152x648, 1920x1080, 960x720, 1024x768 and 800x600. By calculation, a window under
  about 590 px high would make it run into that label.
- **End text width, older than F4:** the points-decision line is about 980 to 1075 px wide at the existing 56 pt font, so it does not
  fit a 960 px wide 4:3 window (and with three-digit totals or a draw, not 1024 px either). This branch changes only the vertical
  position. Worth a follow-up issue. KO and double-KO texts fit everywhere checked.
- The longer Recovery is 3 or 5 ticks (0.05 to 0.08 s): playtest item 1 may be hard to see.

## Playtest checklist for the client (pick Anvil for both boxers)

1. Stand just out of range and throw a hook (U or I). After a miss the glove comes back a little slower than after a hit (under a
   tenth of a second, so look closely). A missed jab (J) comes back as quickly as ever.
2. Tap A to step back just out of hook range and throw a hook at once, five or six times. About half the time the CPU answers with
   a cross (its rear hand), a red "CPU Counter!" shows, and your health drops more than from a normal cross.
3. Make the CPU miss its cross (a missed jab never opens it): slip (Q or E) just as it comes, or step back (A), then punch at once
   (step in with D first if needed). When you catch it, a white "Counter!" shows and its health bar loses more than from the same
   punch normally.
4. Hold guard (S), block a CPU cross and punch back: no "Counter!" for that punch, and no text covers another. When a fight ends
   (try a KO and, if you can, a points decision), the end lines sit lower than before: check they are readable and cover nothing
   at your normal window size. (On a narrow 4:3 window the long points line is cut off; that is older than this change.)
5. Play one round mashing every punch key and one round with jabs, guard and slips. Judge by **how much health you lose** and how
   often "CPU Counter!" shows, **not by who wins**: mashing should cost you clearly more. Still winning by mashing, even faster, is
   expected in this slice.
