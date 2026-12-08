# Plan: task 27, STEP 1 (pace, slip-then-punch, chains, jab/cross combos, combo label)
Scope: step 1 only. No hooks, no uppercuts, no new key. Step 2/3 data stays inert; the loader still accepts it.
Each item: test first (red), then code (green). The Producer ticks the boxes.

## A. Data and loader (src/Core/MoveSet.cs, new src/Core/ComboTable.cs)
- [x] A1 (AC1) Test: shipped player-moves.json parses to bufferFrames 8, maxChainLength 4, flowSkipFrames 1, labelFrames 60, punchFromGuard true, slip punchCancelFromActiveFrame 7, 9 combos for step 1 + step 2/3 entries accepted; each bad copy (missing key, bufferFrames < 1, maxChainLength < 2, flowSkipFrames < 0 or >= smallest startup, labelFrames < 1, punchCancelFromActiveFrame outside 1..active, punchFromGuard not bool, invalid combo entry by C3) throws MoveDataException naming the key/entry. Code: MoveSet fields, MoveDef.PunchCancelFromActiveFrame, ComboTable parse/validation.
- [x] A2 (AC2) Test: pace pins (jab 5/2/7, cross 7/3/10, slips 3/12/9, walk 2.0, guard raise 3; jab < cross <= 1.5 jab; prints before/after). Data already edited by the designer; no code.
- [x] A3 (AC2, AC14) Update old tests that typed old numbers: FootworkTuningTests upperBodyFrames 4, MoveSetTests cancel lists (C1 step-1 subset), GoldenFollowTraceTests pinned to a 1.6 m/s test constant (RigKit.Step speed parameter).

## B. Core rules (src/Core/PlayerFighter.cs)
- [x] B1 (AC3) Buffer, jab/cross during a punch: press on tick t fires on the first Recovery tick when within bufferFrames; expiry; never before Recovery.
- [x] B2 (AC4) Slip counter window: punch pressed on any tick 2..last fires at max(t, C); IsEvading false from that tick; both slips, both stances (PoseBlend glove).
- [x] B3 (AC5) Latest press wins in the slot; slip-to-slip impossible.
- [x] B4 (AC6) One-tick priority: only the highest-priority fresh press is considered; the others are dropped (not buffered).
- [x] B5 (AC7) Target latched on the press tick for a buffered punch.
- [x] B6 (AC8) Punch out of guard (GuardRaising, Guarding, Idle with guard held same tick), IsBlocking false, guard raises again after the punch.
- [x] B7 (AC9) punchFromGuard false: old rule exactly; buffered press waits and fires on guard release if within the window.
- [x] B8 (AC10) Cancel matrix: jab -> jab, cross, slips; cross -> jab, slips; slip (from counter window) -> jab, cross; cross -> cross never.
- [x] B9 (AC11) Chain length, cap of 4, slip still allowed at the cap, the capped press buffers and starts as chain 1.
- [x] B10 (AC12) Flow skip: chained punch matching a prefix starts at PhaseFrame 1 + skip; head/body suffix cases; first punch never skips.
- [x] B11 (AC13) Combo name on the first Active tick, most specific wins, ties earlier entry, misses still count, chain broken by slip/Idle restarts matching.
- [x] B12 (AC16) BodyHeld invariance of X/State/Phase/PhaseFrame/IsBlocking/IsEvading/chain length under random scripts (except suffix entries).
- [x] B13 Rewrite the old-rule tests in PlayerFighterTests (no buffering, jab ignored in jab recovery, guard blocks punches, cross cancels nothing, illegal winner skipped) to the new rules.

## C. Cross-system checks
- [x] C1 (AC14) Footwork: upperBodyFrames <= smallest punch startup - flowSkipFrames; smoothed lean equals raw lean by the first Active tick for a slip cancelled into a punch on its first counter tick and for a flow punch, both stances.
- [x] C2 (AC15) Reaction stacking: replace the old gap-range tests (HitReactionTests, QaPlaytestFixTests) with gaps measured from a real PlayerFighter chain over the AC15 range; lone hit ends within 36 / 60 ticks.

## D. Adapter (game/)
- [x] D1 (AC17) ContactBanner gets ShowText; FightController adds ComboLabel (`Combo: <name>`, labelFrames, under the Contact text) and passes input to the fighter unchanged.
- [x] D2 (AC18, AC19) Smoke checks: J then K 4 ticks apart shows `Combo: One-Two`; slip then jab 3 ticks later fires on the first counter tick; S held + J fires a jab; input map unchanged. Fix existing smoke scripts that encode the old rules.

## E. Final checks
- [x] E1 dotnet build Boxing.sln -warnaserror, dotnet test tests/Core.Tests, godot --headless --build-solutions, godot smoke (all four of docs/process/commands.md).
