# Dev notes: task 35, step 1a (the opponent moves)

## What was built
- **Core rules (B1):** `PlayerFighter.Tick(input, opponentX)` sets the opponent position for the tick and recomputes the walk bound; `OpponentX` is now `{ get; private set; }`. `Tick(input)` is unchanged, so a fixed opponent behaves exactly as before.
- **Core bout (B2, B3):** `Bout` owns the player, the CPU (a second `PlayerFighter` from the same `MoveSet`, mirrored: X = minus world X) and the `AiBrain`. One `Tick(playerInput)`: player (with the CPU's previous world X), one range query (`Gap`), brain, CPU (with minus the player's new X). The range query can be replaced by a probe (ctor parameter) so a test can count the calls. Step 5 (hit outcome) is only `_playerPunchLanded = Player.Contact != None` (every Contact is Landed).
- **Brain (A1, B4):** `AiBrain` with Wait, Approach, Stalk; no attack, guard or slip. MoveAxis is 0 on every tick the player is in a punch. It exposes `Random` (a seeded `AiRandom`, never drawn from in 1a) so 1b can use it. `AiView` carries every B3 field (1b and 3 will use them).
- **RNG (B5):** `AiRandom`, SplitMix64 written out in Core, numbers in [0, 1).
- **Data (AC1):** `AiTuning.Parse(json, moves)` parses and validates the whole file (all keys, not only the 1a ones); errors are `AiDataException` naming the key or plan.
- **Adapter:** `AiSwitch` (in OpponentController.cs, default on). `FightController` builds the `Bout` (`GameSession.Ai`) and calls `Bout.Tick` (AI on) or `Fighter.Tick` (AI off) once per physics tick. `OpponentController` (still priority -1) sets the CPU root X from `Bout.CpuX` and feeds the footwork the CPU's walk distance (mirrored X delta, positive toward the player) and the pose blend. With the switch off it passes `0.0` and `default`, identical to before.
- **Smoke:** `Smoke._Ready` sets `AiSwitch.Enabled = false` (every older check assumes a still opponent); new `SmokeAi.cs` (`AiScript`, run last) checks AC11 and AC12.

## Files
- src/Core: AiBrain.cs, AiRandom.cs, AiTuning.cs, Bout.cs (new); PlayerFighter.cs (changed).
- tests/Core.Tests: AiRandomTests.cs, AiTuningTests.cs, BoutTests.cs, MovingOpponentTests.cs (new); TestData.cs, Core.Tests.csproj (ai-opponent.json copied to the test output).
- game: scripts/FightController.cs, OpponentController.cs (AiSwitch inside), GameSession.cs (`Ai`); scenes/smoke/Smoke.cs, SmokeFight.cs (call), SmokeAi.cs and SmokeAi.cs.uid (new).

## How to run
- `dotnet build Boxing.sln -warnaserror`, `dotnet test tests/Core.Tests`, `godot --headless --path . --build-solutions --quit`, `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` (docs/process/commands.md). The AI part prints `SMOKE: ai ok (...)` and `SMOKE: timing ai ...`.

## AC to test map
- AC1: AiTuningTests (shipped values compared with the JSON file; 24 invalid copies each throw and name the key or plan).
- AC2: AiRandomTests (identical sequences, range, pinned first five, other seed, no `System.Random` field).
- AC3: BoutTests.TwoFreshBoutsWithTheSameSeedAndInputAreIdenticalTickForTick (10800 ticks).
- AC4: MovingOpponentTests plus the whole existing suite unchanged.
- AC5: BoutTests.ANewBoutStarts... (positions, mirror, gap, order of B3 over 10800 ticks).
- AC6: BoutTests.ACpuWalksInAtTheWalkSpeed... (delay, +1 until engage gap, exact step, hysteresis band, retreat and follow).
- AC7: BoutTests.TheCpuNeverWalksOnATickOfAPlayerPunch... (mutation checked: removing the freeze fails it).
- AC8: BoutTests.TheCpuNeverPressesAPunchGuardOrSlip...
- AC9: BoutTests.TheRangeIsQueriedExactlyOncePerTick and TheBrainConstructorTakesOnlyTuning... (reflection). The "no `HeadReachLimit` call from AI code" half of AC10 is true by construction (the CPU fighter has no `HeadReach`, the brain has no geometry).
- AC10: Core budget in BoutTests.ThreeMinutes... (about 6 ms for 10800 ticks against a 200 ms budget). **The smoke tick-time half (20 s fight, `Time.GetTicksUsec` around the physics bodies) is NOT built** (first item of the brief's cut order, because of the diff size).
- AC11, AC12: SmokeAi.cs.

## Interpretations and deviations
- The brain evaluates the gap on the same tick it is given (the player has already moved): the CPU walks on the tick on which the gap first exceeds `engageGapM + reengageMarginM`, and stops on the tick on which the gap is at or below `engageGapM`. AC6's "walks in again on the next tick" is read as the next tick of the CPU after the player's step. A 1e-9 tolerance on the stop test (as the reach tolerance in `PlayerFighter`) keeps a gap of 1.0000000000000007 from costing one extra step.
- AC1: `engageGapM` is rejected when it is not above `movement.minSeparationM` or above the smallest first-punch reach of the plans (the AC text); the 0.85 lower bound in the file comment is not enforced separately. The other ranges come from the file comments.
- The brain constructor takes only `AiTuning` (the seed is `tuning.RandomSeed`).
- No ADR needed.

## Diff size (ESCALATE)
About 880 lines of diff in total (production Core about 345 new + about 15 changed, adapter about 55, tests about 380, smoke about 65), more than twice the ~400 target. The spec estimate (150 to 200 production, 150 to 200 tests) did not leave room for AC1's whole-file validation (`AiTuning.cs` 197 lines and its 98 line test) or for the per-AC bout tests. The cut order (AC10 smoke timing, then AC14) cannot close that gap, and the code is complete for 1a, so it is left as built and the Producer decides whether to re-classify.

## Check results
build 0 warnings, 0 errors; tests 1386 passed, 1 skipped (pre-existing), 0 failed (baseline 1369 + 17 new); build-solutions exit 0; smoke `SMOKE: PASS after 13676 physics frames`, no ERROR lines (total 228 s, the new `ai` section adds 352 frames and about 6 s; the smoke file comment warns about 13 000 frames against the 300 s CI limit, so watch it when 1b adds more).
