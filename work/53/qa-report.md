# QA report: task 53, slice F3 (range bands and live reach)

VERDICT: PASS

Date: 2026-12-24. Branch: task/53-range-bands-reach (at 230e130). This is the re-verification after the 1st FAIL.

The earlier defect (the AC-F3-5 smoke check was missing) is closed. No new defect found. AC-F3-6 is the client playtest.

**AC-F3-5 wording changed after G2 (tell the client in the PR).** For a landing Head punch, the glove may now stop short
by `aim.maxShortfallM` + 0.01 m (6 cm) instead of `contact.touchToleranceM` + 0.01 m (2 cm). Body punches stay at 2 cm.
This matches the checks it cites (`SmokeContact.LandedPunches`, the `shortAllowed` line, and the same line in
`SmokeAiGlove` for AC36), but it relaxes the G2 wording for Head punches. It matters in practice: Anvil's lead hook to
the head at his full reach gets no closer than 2.4 cm, which the G2 wording would have failed.

## Acceptance criteria
| AC# | How verified (test or check) | Result |
|---|---|---|
| AC1.1 | RangeBandTests `AC1_1_*` | PASS |
| AC1.2 | RangeBandTests `AC1_1_And_AC1_2_*`, `AC1_2_E3_*`; QA `Qa_AC1_2_E3_*` | PASS |
| AC12.1 | RangeBandTests `AC12_1_*` | PASS |
| AC12.2 | RangeBandTests `AC12_2_*` | PASS |
| AC12.3 | RangeBandTests `AC12_3_*` | PASS |
| AC13.1 | RangeReachTests `AC13_1_*` | PASS |
| AC13.2 | RangeReachTests `AC13_2_*`; QA `Qa_AC13_2_*` | PASS |
| AC13.3 | RangeReachTests `AC13_3_E1_*`, `AC13_3_E2_*`; existing AC31 to AC34 tests | PASS |
| AC-F3-1 | RangeReachTests `AC_F3_1_*`; QA `Qa_AC_F3_1_*`; StaminaQa `AC33_3_*` | PASS |
| AC-F3-2 | RangeReachTests `AC_F3_2_*`; QA `Qa_AC_F3_2_*` | PASS |
| AC-F3-3 | RangeReachTests `AC_F3_3_*`; all older tests pass | PASS |
| AC-F3-4 | RangeReachTests `AC_F3_3_AnvilAgainstAnvil...`; QA `Qa_AC_F3_4_*` | PASS |
| AC-F3-5 (S) | Smoke section `range-edge` (SmokeRange.cs), 64 throws, 1264 per-tick checks; QA `Qa_AC_F3_5_*` (Core); whole smoke for the Anvil checks | PASS |
| AC-F3-6 (P) | Client playtest at G3 (checklist below) | PENDING |

## AC-F3-5 smoke: coverage and whether it can fail
Coverage, read in the code and in the output: Ghost against Anvil (orthodox) and Anvil against Ghost (southpaw), AI on
(attack chance 0, CPU scripted through `CpuInputOverride`), six kinds for the player, jab and cross for the CPU
(Ghost included), head and body, at effective reach and 0.01 m inside. Checks: exact gap and rule reach, penetration and
arm stretch on every punch tick, distance to the surface on the contact tick, contact count, and the short miss when the
gap is more than 0.05 m past the head-reach limit.

Failability: each row broke a temporary copy of the project (under tests/_mutation, deleted afterwards), with the range
section run first.
| Mutation | Range section |
|---|---|
| none (control) | passes |
| glove 5 cm deeper | FAILS: 0.040 m inside the body |
| glove 8 cm short | FAILS: 0.090 m short on the contact tick |
| arm limbs over-stretched | FAILS: stretch 0.2500 |
| placement hook does nothing | FAILS: gap is 3.0000 |
| rule reach uses the base reach | FAILS: out of rule reach |
| player's head-reach check uses the base reach | **passes** (observation 1) |
| CPU's head-reach table uses the base reach | **passes** (observation 1) |

## Placement hook
- `Bout.PlacePlayerAtGap` (and the internal `PlayerFighter.PlaceAt`) is called only by `SmokeRange.cs` in src/ and game/.
  New QA test `Qa_ThePlacementHookIsUsedOnlyByTheSmokeScene` keeps it that way. No menu or scene path loads Smoke.tscn.
- The Core change since the first run is only these two additive members. They change nothing unless called; the
  determinism tests (AC-F3-3, AC-F3-4) and the whole smoke pass.

## Command results
| # | Command | Result | Exit |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` (with `--no-incremental`) | 0 warnings, 0 errors | 0 |
| 2 | `dotnet test tests/Core.Tests` | Failed 0, Passed 1931, Skipped 1, Total 1932 | 0 |
| 3 | `godot --headless --path . --build-solutions --quit` | ok | 0 |
| 4 | documented smoke command (real time, time limit 580 s) | `SMOKE: PASS` after 22499 frames, 376 s; no error line | 0 |
| 4b | the same with `--fixed-fps 60`, as CI runs it | `SMOKE: PASS` after 22499 frames, 22 s; no error line | 0 |

The `range-edge` result lines are identical in 4 and 4b. No godot, dotnet or testhost process was running afterwards.

## Scans
- **API drift:** clean. No Godot 3 name and no warning suppression in the 10 changed `.cs` files of game/ and src/.
- **External assets:** none added.
- **Protected paths:** none touched.
- **KB:** every path named in docs/kb exists; every project.godot input action is in input-map.md.

## Observations (not defects)
1. **The smoke does not guard the adapters' head-reach wiring.** If `FightController.HeadReachLimit` or
   `OpponentController`'s table went back to the base reach, Ghost's long head punches would turn into short misses about
   1 cm from the face and the range section would still pass (it takes the limit from the code under test). Core tests do
   not build the adapters. The wiring is correct today: the real run prints Ghost's jab and cross limits as 1.1330 and
   1.2875 (base 1.10 and 1.25), for the player and the CPU. Possible follow-up: the smoke expects Ghost's head jab and
   cross at effective reach to land.
2. **Real-time smoke time (issue #38).** The documented command still works, but takes 376 s here, longer than the 300 s
   limit CI applies to its own `--fixed-fps 60` run. A role that limits it to 300 s would see a false failure. The comment
   above `RunFightScript` in SmokeFight.cs (about 13 000 frames) is out of date; so is "about 120 physics frames" in
   docs/process/commands.md (protected).
3. **A head punch can miss by about 1 cm near the edge.** The head-reach limit moves a few centimetres with the idle
   bounce (Anvil's rear hook landed at 0.96 m and was a short miss at 0.95 m, ending 1.2 cm short). That is the existing
   head-reach rule, not F3; playtest item 4 says so.
4. **The faster refill needs timing in real play** (as in the first run): the CPU follows a retreat, so start it while
   the CPU winds up or punches. CPU range tactics are F21.

## Files QA wrote
- tests/Core.Tests/QaRangeAcceptanceTests.cs (one test added in this run)
- work/53/qa-report.md

## Playtest checklist (for the client)
How to run: on the PR open Checks, pick the build-test run, download the playtest zip under Artifacts, unzip and run.
(Before a PR exists: open the project in the Godot 4.7.2 .NET editor and press F5.)
Keys: D forward, A back, J jab, K cross, U and I hooks, M and comma uppercuts, S guard (held), Q and E slip,
L aim at the body (held), Esc back.

1. **Anvil against Anvil, a short round as usual.** The CPU walks in to the same distance and attacks with the same rhythm,
   jabs land and miss at the same distances as before, and nothing new is on the screen. (The stamina bars of both boxers
   do refill faster whenever you are far apart.)
2. **Faster refill.** Tap J until your word says TIRED. Keep some ring behind you (walk forward first if you are near your
   edge). When the CPU stops to wind up or starts punching, hold A and keep holding, with no punches. Your bar should
   climb clearly faster than when you stand still in front of the CPU: nearly full in about 3 seconds.
3. **Guard while far.** Repeat item 2 but add S once you are well away, still holding A. The bar still refills, visibly
   slower than with your hands down. You walk slower with the guard up, so the CPU will catch you. A punch stops all refill
   for half a second, as before.
4. **Ghost against Anvil, then Anvil against Ghost.** At the very end of range Ghost's punches land a few centimetres
   farther than Anvil's (deliberately small; you may not see it). A landing glove stops on the face or body and never sinks
   in. A head punch from the very edge may stop just short of the face with no Contact text: that is a miss, not a fault.
5. **In both matchups** the CPU still walks in to its usual distance, its jabs and one-twos still reach you, it never
   stands far away punching the air, and it still blocks or slips some of your jabs, including Ghost's longest ones.
