# QA report: task 55, slice F4 "Overcommit and counters" (commit ecbbefa)

VERDICT: FAIL

One defect, low severity: AC-F4-1 does not hold while the CPU is inside its own combo reset. All other criteria checked pass
(AC-F4-4 is the client playtest). This is the first FAIL on this task.

The four tests that reproduce the defect are left failing in `tests/Core.Tests/QaOvercommitAcceptanceTests.cs`, so
`dotnet test` (and CI) stays red until the defect is fixed or the designer changes the criterion.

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
| AC-F4-1 | `Qa_AC_F4_1_...` (five kinds on W + delay, one draw, Counter; guarding CPU; broken conditions; shipped chance gave 542 of 1000); `Qa_R6_...` (Tired and Exhausted timing) | **FAIL** (defect 1) |
| AC23 | `Qa_AC23_...`, independent scripts: fundamentals better in 10 of 10 seeds, M = 83, F = 0. Same numbers as `work/55/ac23.md`. Shipped values unchanged | PASS |
| AC-F4-2 | Golden hash recomputed on an export of `main` (7092d0f): `16685237770633258676`, same on the branch. 40 extra random-input seeds (87168 ticks) also identical between `main` and branch. `Qa_AC_F4_2_...` (determinism, inert without setup); developer's budget test passes. The only change to an existing test file is 3 added lines in `TestData.cs` | PASS |
| AC-F4-3 | `Qa_AC_F4_3_TheForgivingBandsOfF2StillHold`, without and with range | PASS |
| AC-F4-4 | Playtest checklist below | Client, at G3 |

## Command results

| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 warnings, 0 errors |
| 2 | `dotnet test tests/Core.Tests`, developer's tree | 0 | 2191 passed, 0 failed, 1 skipped (pre-existing) |
| 2 | same, with the QA tests added | 1 | 2280 passed, **4 failed** (all defect 1), 1 skipped, 2285 total |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | no tracked file rewritten |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | `SMOKE: PASS`, no `ERROR` / `SCRIPT ERROR` / `Unhandled exception`, 391 s |
| 4b | same with `--fixed-fps 60` (as CI) | 0 | `SMOKE: PASS`, no forbidden strings, 28 s |

Run 4 uses the wall clock (issue #38) and needs more than 300 s on this machine; CI uses `--fixed-fps 60`, so it is not affected.

## Scans

- API drift (17 changed `.cs` files in game/ and src/): **no hits**.
- External assets: none added. No `#pragma` or warning suppression. No protected path changed.
- KB: no missing backticked path; every `[input]` action is in `docs/kb/input-map.md`.

## Defects

### 1. AC-F4-1: the CPU's punish starts late, or not at all, inside its own combo reset (low)

AC-F4-1 says that with chance 1 and every R6 condition met, the CPU **starts** the cross on tick W + delay. In the 10-tick reset
(rule C7) after its own cross, the CPU fighter is Idle, so every R6 condition holds, but a cross is not a named follow-up of a
cross. The brain still draws, enters Recover and presses; the press only goes into the 8-tick input buffer.

Reproduce: `dotnet test tests/Core.Tests --filter "FullyQualifiedName~AnIdleCpuInsideItsOwnReset"`.
1. The CPU presses cross on tick 100 (it lasts 20 ticks).
2. The player presses a lead hook that misses (short head miss), timed so W + 3 falls on reset tick k.

| Reset tick k | Cross starts |
|---|---|
| 2 | never (the buffered press expires), although the draw is used and the brain backs off |
| 3 | 8 ticks late |
| 6 | 5 ticks late |
| 10 | 1 tick late |

After a CPU **jab** the cross is a named follow-up and starts on time.

How often in ordinary play (temporary probe, shipped data, 200 bouts per style, then deleted): masher 2 late of 1482 punishes,
random input 9 late of 890, hook-misser 0 of 1785; none lost. A client is unlikely to notice it.

It needs a decision (game-designer), because R6 says the brain "presses" and AC-F4-1 says the CPU "starts":
- (a) a fighter that cannot start the counter punch is not free: no draw, no punish (developer change and one R6 line); or
- (b) keep the behaviour and reword AC-F4-1 ("presses on W + delay; rule C7 still applies"). No code change; QA rewrites the four
  tests and the verdict becomes PASS.

Changing rule C7 itself is out of scope in the spec.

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
