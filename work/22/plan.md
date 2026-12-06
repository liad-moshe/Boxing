# Plan: task 22 (guard opens on a hit X3, impact puff X1)

Spec: docs/specs/guard-open-impact-puff.md (APPROVED, REVISED 2026-12-07 and re-approved: build both; fallback X1 alone if AC6 still fails).
Systems: (1) Core logic and data, (2) opponent arm posing, (3) fight controller and puff node. TDD order: every item starts with a failing
xUnit test (Core) or a smoke check (game).

## A. Data (AC1)
- [x] A1 Test `GuardOpenTuningTests`: shipped file yields every guardOpen and puff key, every existing key unchanged; each listed fault throws and names the key. Code: records + parsing/validation in `HitReactionTuning` (`GuardOpen`, `Puff`).
- [x] A2 (revision) Shipped-values test follows the JSON (jab/cross attackFrames 2, body pose, openingOverlapM); odd `rayCount` is a fault (even-only). Code: even check in `ParsePuff`.

## B. Core X3 (AC2, AC3, AC4, AC5, AC7)
- [x] B1 Test AC2 envelope. Code: `GuardOpen.Open/Step` in `src/Core/GuardOpen.cs`.
- [x] B2 Test AC3 rapid and mixed hits. Code: restart from current values.
- [x] B3 Test AC4 timing against the moves.
- [x] B4 Test AC5 arm offset. Code: `GuardOpenArm.Offsets/Solve`.
- [x] B5 Test AC7: Plan/HeadReachLimit/BodySurface take no guard-open input.
- [x] B6 (revision) AC2/AC3: ease-out rise 1-(1-u)^2 (per-tick bound 2/attackFrames in the rise, 1.5/returnFrames in the return). Code: `GuardOpen.Step` rise.
- [x] B7 (revision) AC4: no order lag (`Sim` steps the guard right after `Fighter.Tick`; Open and first Step on startup tick 1; zero hold+return ticks after the first false tick). Delete the Core one-two test (moves to the AC8 smoke).
- [x] B8 (revision) AC5 last bullet: the solved wrist (not the glove) is further from the centre line, not further toward the attacker, not higher (head) / not lower (body); body elbow further out.

## C. Core X1 (AC10, AC11, AC12)
- [x] C1 AC10 curve. C2 AC11 ray directions. C3 AC12 lifetimes.
- [x] C4 (revision) AC11 even counts only (0 to 16); the odd-count special case in the test goes.

## D. The sweep and tuning (AC6)
- [x] D1 AC6 passes (client widened body.outwardW to 0.50; shipped 0.48; worst excess 3.0 mm).5 mm vs 10 mm at gap 0.75, Ghost body cross; AC6 test is written to the revised definition but skipped; numbers in the report). Un-skip AC6 and rewrite to the revised definition (orthodox only; overlap above R(gap); open window R + clearToleranceM from startup tick `attackFrames`, opening window R + openingOverlapM before; Open and first Step on startup tick 1). Print worst cases. Tune `guardOpen` inside the JSON ranges; lower `openingOverlapM` to the measured worst rounded up to 5 mm. If it still fails: STOP, report BLOCKED with numbers (client fallback: X1 alone).

## E. Adapters in game/ (system 2 and 3)
- [x] E1 `ImpactExtrasSwitch` + `FighterAnimator.Apply` guard-open input (PoseArm adds the Core offsets, early Restore check) + `OpponentController` owns `GuardOpen` (stored inputs, stateless re-Apply, every footwork branch, restart).
- [x] E2 `FightController`: step the opponent's guard right after `Fighter.Tick` (no event, no priority change); puff spawn after `Apply` on the contact tick; `ImpactPuffNode` (primitives, flat colour, unshaded, no depth test, frees itself, named `ImpactPuff` under the fight scene root).

## F. Smoke (AC8, AC9, AC13, AC14, AC15)
- [x] F1 `SmokeGuard.cs` (called from `ContactScript`): AC8 arm nodes move on startup tick 1, glove clearance against R, one-two stays open, lengths, return to rest; AC9 switch on/off comparison; AC13 to AC15 puff checks and no puff on miss/guard/slip/switch off.

## G. Final
- [ ] G1 `dotnet build Boxing.sln -warnaserror`, `dotnet test tests/Core.Tests`, `godot --headless --path . --build-solutions --quit`, smoke `SMOKE: PASS`.
- [ ] G2 Diff size check (production vs test lines); report ESCALATE if production is over ~400.
