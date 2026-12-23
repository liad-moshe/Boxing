# QA report: task 53, slice F3 (range bands and live reach)

VERDICT: FAIL

Date: 2026-12-24. Branch: task/53-range-bands-reach. This is the 1st QA FAIL on this task.

One defect: the smoke check of AC-F3-5 was not delivered. No wrong behaviour was found: every rule passes, and the glove
geometry at the edge of reach passes in a Core test. QA cannot add the smoke check (game/ is production code).

## Acceptance criteria
| AC# | How verified (test or check) | Result |
|---|---|---|
| AC1.1 | RangeBandTests `AC1_1_*` (values, missing key, wrong type, ranges, cross rules) | PASS |
| AC1.2 | RangeBandTests `AC1_1_And_AC1_2_*`, `AC1_2_E3_*`; QA `Qa_AC1_2_E3_*` (edited ai-opponent.json copy; equality allowed) | PASS |
| AC12.1 | RangeBandTests `AC12_1_*` (scripted sequence, real bout, probe once per tick) | PASS |
| AC12.2 | RangeBandTests `AC12_2_*` (oscillation, start band) | PASS |
| AC12.3 | RangeBandTests `AC12_3_*` | PASS |
| AC13.1 | RangeReachTests `AC13_1_*` (stats 1..10, six kinds, both boxers, share 0, Ghost/Anvil) | PASS |
| AC13.2 | RangeReachTests `AC13_2_*`; QA `Qa_AC13_2_*` (Landed on the first Active tick, all six kinds, player and CPU) | PASS |
| AC13.3 | RangeReachTests `AC13_3_E1_*`, `AC13_3_E2_*`; existing AC31 to AC34 tests | PASS |
| AC-F3-1 | RangeReachTests `AC_F3_1_*`; QA `Qa_AC_F3_1_*` (CPU punching, punch end, GuardRaising and Guarding); StaminaQa `AC33_3_*` | PASS |
| AC-F3-2 | RangeReachTests `AC_F3_2_*`; QA `Qa_AC_F3_2_*` (all six kinds, head and body, shared tuning not changed) | PASS |
| AC-F3-3 | RangeReachTests `AC_F3_3_*` (compared with the same build with no range rules); all older tests pass, only F1 AC33.3 changed | PASS |
| AC-F3-4 | RangeReachTests `AC_F3_3_AnvilAgainstAnvil...`; QA `Qa_AC_F3_4_*` (shipped values, two runs equal; 10800 ticks with range on: 9.5 ms of 200 ms) | PASS |
| AC-F3-5 (S) | Smoke scene: not implemented as specified (defect 1). QA substitute `Qa_AC_F3_5_*` (Core, 12 cases) passes | **FAIL** |
| AC-F3-6 (P) | Client playtest at G3 (checklist below) | PENDING |

What the QA substitute for AC-F3-5 covers: a real bout at gap = effective reach and that minus 0.01 m; Ghost/Anvil,
Anvil/Ghost and Ghost/Ghost; both stances; head and body; six kinds for the player, jab and cross for the CPU (Ghost
included); head-reach checks wired as the adapters wire them; every tick checked for penetration, arm stretch, touch at
contact and short miss. What it does not cover: built Godot nodes, the footwork bounce offset and the hit-reaction pose.

## Command results
| # | Command | Result | Exit |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` (also `--no-incremental`) | 0 warnings, 0 errors | 0 |
| 2 | `dotnet test tests/Core.Tests` (developer's tree) | Failed 0, Passed 1908, Skipped 1, Total 1909 | 0 |
| 2 | same, with the QA tests added | Failed 0, Passed 1929, Skipped 1, Total 1930 | 0 |
| 3 | `godot --headless --path . --build-solutions --quit` | ok | 0 |
| 4 | smoke scene (time-limited) | `SMOKE: PASS` after 17341 frames; no `ERROR`, `SCRIPT ERROR` or `Unhandled exception` line | 0 |

- The developer log's "1953 passed" is wrong. The real figure before the QA tests is 1908 passed, 0 failed, 1 skipped
  (`CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`).
- No Godot or testhost process was left. The three .NET build servers started by the QA builds were stopped by process id.
- The smoke printed "longest fight-node tick 13.14 ms, 6 of 434 ticks over the 4 ms limit (measured only, not enforced)".

## Scans
- **API drift:** clean. No Godot 3 name in the 8 changed `.cs` files of game/ and src/; no warning suppression added.
- **External assets:** none added.
- **Protected paths:** none touched.
- **KB:** every path named in docs/kb exists; project.godot is unchanged and every input action is in input-map.md.
- **Data:** the only value change on the branch is `rangeBands.midMaxM` 1.25 to 1.33 (designer). After the designer's
  commit, fight-feel.json and fighters.json changed in `_comment` text only.
- **Tuning in code:** none. The literals in `RangeTuning.Parse` are the parser ranges from the spec.
- **R2.4 and AC9:** passing the scaled reach inside `AiTuning` (`ai with { PunchReachM = ... }`) meets both. The brain
  still takes only the tuning, holds plain numbers, and the shared tuning object is not changed. A new constructor
  argument would have broken the existing AC9 reflection test.

## Defects
1. **AC-F3-5 smoke check missing.** Reproduce:
   1. `game/scenes/smoke/SmokeAiGlove.cs`, `CpuGloveStops`: the only pairing is player Ghost, CPU Anvil. No pass has the
      CPU as Ghost, and no throw is at the effective reach (it uses the table limits and the base jab reach). The smoke
      output confirms it: "ai-glove ... limits jab 0.83 cross 1.00" are Anvil's.
   2. `game/scenes/smoke/SmokeContact.cs`, `LandedPunches`: the player sweep runs at `end - 0.02`, not at the effective
      reach and that minus 0.01, and with the AI off (the spec says on).
   3. Expected: AC-F3-5 as written, for Ghost vs Anvil and Anvil vs Ghost, the CPU's jab and cross included.

   Note for the fix: walking moves about 3.3 cm a tick and `PlayerFighter.X` has a private setter, so an exact gap needs a
   small smoke-only placement hook. The other option is for the client or designer to amend AC-F3-5 to a Core criterion,
   which the QA test already meets. That is not QA's call.

## Observations (not defects)
- **The faster refill needs timing in real play.** Both boxers walk at 2.0 m/s and the CPU follows once the gap is above
  0.90 m. Holding A for 3 s as soon as TIRED appeared reached Outside in only 2 of 8 seeded runs. Starting while the CPU winds up
  or punches, with ring behind the player, reached it in 16 of 16 runs (TIRED to about 84 to 98 of 100 in 3 s). The
  spec's playtest items 2 and 3 are adjusted below. CPU range tactics are F21.
- docs/specs/stamina-condition.md AC33.3 still says "no rest multiplier before slice F3". Known doc gap, not a code failure.
- The spec header still reads "Status: DRAFT" although G2 approved it.

## Files QA wrote
- tests/Core.Tests/QaRangeAcceptanceTests.cs
- work/53/qa-report.md

## Playtest checklist (for the client, after the defect is closed)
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
   farther than Anvil's (deliberately small; you may not see it). Every landing glove stops on the face or body, never
   sinking in or hovering short.
5. **In both matchups** the CPU still walks in to its usual distance, its jabs and one-twos still reach you, it never
   stands far away punching the air, and it still blocks or slips some of your jabs, including Ghost's longest ones.
