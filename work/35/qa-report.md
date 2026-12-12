# QA report: task 35, step 1a (the opponent moves)

VERDICT: PASS

Scope: step 1a only (AC1 to AC12 of docs/specs/ai-opponent.md). First QA cycle for this step (not a repeat FAIL). Nothing was committed or pushed; production code was not touched.

## Acceptance criteria

| AC | How verified | Result |
|---|---|---|
| AC1 data + validation | `AiTuningTests` (shipped values vs the JSON, 24 invalid copies). Added `Qa_AC1_*` (5 tests): every key of the file removed in turn throws `AiDataException` naming the key (plan keys too); non-whole and string values for all 10 integer keys; every range from the file comments accepted at both ends and rejected one step outside; `engageGapM` limit follows the smallest first-punch reach (cross-only plans allow 1.25); chances below 0 / above 1, bad punch names/suffixes, invalid JSON | PASS |
| AC2 seeded RNG | `AiRandomTests` (same 1000 numbers, [0,1), pinned first five, other seed, no `System.Random` field). Added `Qa_AC2_*`: after 10800 bout ticks the brain's generator is still at its first number (no draw in 1a) | PASS |
| AC3 determinism, 3 min | `BoutTests.TwoFreshBouts...` (10800 ticks, brain state, input, fighter state, phase, world X compared). Trivially strong in 1a because no draws happen; also covered by the AC8 and AC7 runs | PASS |
| AC4 moving opponent | Existing suite unchanged and green (1369 old tests, none edited); `MovingOpponentTests` (opponent walks in: bound, reach, contact tick). Added `Qa_AC4_*`: opponent retreating before the Active tick turns a hit into a miss (control with fixed opponent lands); walk bound follows the opponent out and in | PASS |
| AC5 bout order + mirror | `BoutTests.ANewBoutStarts...` (start positions, mirror, order of B3, gap, bound over 10800 ticks). Added `Qa_AC5_*`: start gap, player walks in 20 s (stopped at minSeparation, CPU still), player walks to the back wall and CPU follows without passing a bound | PASS |
| AC6 walk-in/stalk/hysteresis | `BoutTests.ACpuWalksIn...`. Added `Qa_AC6_*` (3 tests, expectations from geometry, not from the brain): axis 0 for exactly `delayFrames`, then exactly 60 walking ticks (gap 3.0 to 1.0, step = walkSpeed/tickRate to 1e-9), then 0 for 200 ticks; gap inside the band never makes it walk (120 ticks), gap above engage + margin makes it walk on that tick or the next, stops at or below engageGapM; a player who walks in on a waiting CPU leaves it where it is | PASS |
| AC7 walk freeze | `BoutTests.TheCpuNeverWalksOnATickOfAPlayerPunch...`. Added `Qa_AC7_*` (8 theory cases: jab, cross, body jab, body cross, both hooks, both uppercuts): the punch starts on every tick from 40 to 160 (during the delay, walk-in and stop), CPU axis is 0 and the gap is constant on every punch tick | PASS |
| AC8 no punch/guard/slip | `BoutTests.TheCpuNeverPresses...`. Added `Qa_AC8_*`: 3 minutes of every player move; the CPU fighter is Idle and has no Contact and no press/guard flag on every tick | PASS |
| AC9 one range query + P1 | `BoutTests.TheRangeIsQueriedExactlyOncePerTick` (10800 calls), `TheBrainConstructorTakes...` (reflection). Added `Qa_AC9_*`: the brain really acts on the one probed number; `Cpu.HeadReach` is null | PASS |
| AC10 Core budget | `BoutTests.ThreeMinutes...`: 10800 ticks in 7.74 ms (budget 200 ms) | PASS (Core half) |
| AC10 smoke tick time + HeadReachLimit counter | Not built (developer cut it first, as the spec and the G2 decision allow when the diff passes ~400 lines). "No AI code calls `HeadReachLimit`" holds by construction (the CPU fighter has no `HeadReach`, asserted by `Qa_AC9_*`) | CUT, authorised (see "Interpretations") |
| AC11 adapter, smoke | `SMOKE: ai ok (the CPU walked 2.00 m, first foot FootL)`: switch off, root never moves in 100 frames; switch on, no input, 240 frames: root X only decreases, no movement during the delay, stops at gap at or below engageGapM (+0.01 float tolerance), lead foot first, both heads in frame on every frame; all older smoke checks pass with the AI off | PASS |
| AC12 new ring | Same smoke: after `ReloadMain` the brain is in Wait, the CPU Cpu.X is minus ring.opponentX, root X is ring.opponentX, ContactLabel not visible | PASS |

## Commands (run from the repo root, in the order of docs/process/commands.md)

| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed 0, Passed 1407, Skipped 1 (pre-existing `CameraQaTests...cap`), Total 1408. This is the developer's 1386 + 21 QA tests |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | ok |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | `SMOKE: PASS after 13676 physics frames (fight script included)`; 0 lines match `ERROR`, `SCRIPT ERROR`, `Unhandled exception`; total 228 s |

`git status` after the smoke is clean apart from my new test file (no Main.cs tab rewrite).

## Other checks

- **API-drift scan** (changed `.cs` in game/ and src/: `Spatial`, `KinematicBody`, `.Translation`, `yield`, string `Connect(..., this, ...)`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`, `[Master]`, `.Instance()`, `VisualServer`, `Reference`): 0 hits. New Core files have no `using Godot`.
- **No external assets:** the diff adds no image, model, font or audio (only .cs, .uid, .json, .md).
- **No absolute or user paths** in the added lines; **no protected path** touched (.claude/, .github/, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes).
- **KB valid:** every backticked path in docs/kb exists; every project.godot `[input]` action is in docs/kb/input-map.md. (The KB does not yet describe the new AI/bout files; that is kb-keeper's step.)
- **Existing behaviour with `AiSwitch.Enabled` false:** `FightController` calls `Fighter.Tick(input)` (the old one-argument overload), `OpponentController` passes `0.0` and `default` to the footwork and animator as before, and the root is never written. `git diff main...HEAD -- tests/` contains no deleted or changed lines (only additions: new files, one csproj `None Include`, `TestData` helpers). `Smoke.cs` sets `AiSwitch.Enabled = false` for all older scripts and `SmokeFight.cs` only adds the call to the new script.

## Interpretations reviewed

1. **Brain acts on the same bout tick (the CPU walks on the tick on which the gap first exceeds engage + margin).** Acceptable. It matches B3 (the brain sees the player's new state and gap in step 3). AC6 "on the next tick" reads as the next brain evaluation. My test allows the same tick or the next.
2. **1e-9 stop tolerance.** Acceptable. Gap 3.0 to 1.0 is exactly 60 steps and float error would otherwise add a 61st step. It uses the same epsilon as `PlayerFighter` reach. My test pins exactly 60 walking ticks.
3. **`engageGapM` 0.85 lower bound not enforced.** Acceptable for 1a. AC1 only lists "not above `movement.minSeparationM`" and "above the smallest first-punch reach". It is a file-comment range only (a value of 0.80 would parse). No defect; a possible tightening later.
4. **Brain constructor takes only `AiTuning`.** Acceptable. AC9 allows "tuning, move data values and the seed"; this is a subset (the seed comes from the tuning).
5. **AC10 smoke tick timing (and the `HeadReachLimit` call counter) cut.** Acceptable for this PR: the spec and the G2 decision name it as the first cut when the diff passes ~400 lines, and the client chose to ship as is. Residual risk: there is no automated measure of the real per-tick time with the AI on (the discarded attempt's stutter was found only by the client). Mitigation: Core cost is 7.7 ms for 3 minutes and the per-tick code adds one subtraction and a few comparisons; the playtest checklist below asks the client to confirm smoothness. The Producer should keep AC10's smoke half on the list for step 1b (AC22 builds on it).

## Defects

None.

## Notes for the Producer

- Smoke takes 228 s total of the 300 s CI limit (the `ai` section adds about 6 s). Step 1b will add more; the smoke file comment already warns about this.
- Diff is ~890 lines of code plus docs; the client already approved shipping it as one PR (G1 re-check).
- New file by QA: `tests/Core.Tests/QaStep1aAiAcceptanceTests.cs` (21 tests, about 400 lines). It is test code only and will count in the diff size.

## Playtest checklist for the client (step 1a)

1. Start a fight and touch no key. For about a second the opponent just bounces. Then it walks toward you with its feet stepping (the lead foot first), stops at about jab distance (a little under 1 m between the two boxers) and stays there. It never walks into you.
2. Back away with A. The opponent follows and stops again. A very small step back (a few centimetres) does not make it shuffle; it only follows once you are clearly farther away.
3. Walk in with D while it stands: it holds its ground (you stop at your minimum distance). Do this also during the first second: it never walks toward you if you are already close.
4. Throw jabs, crosses, hooks and uppercuts at it (also while it is walking in). It never walks during your punch, so your glove lands where it did before the AI; its punches do nothing yet (it never attacks, guards or slips).
5. Smoothness and New Game: the whole fight runs without stutter or hitching while the opponent walks, both boxers stay in the camera frame, and Escape then New Game puts the opponent back at its starting place, waiting for a second again.
