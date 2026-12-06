# Plan: task 22 (guard opens on a hit X3, impact puff X1)

Spec: docs/specs/guard-open-impact-puff.md (APPROVED, build both). Systems: (1) Core logic and data, (2) opponent arm posing,
(3) fight controller and puff node. TDD order: every item starts with a failing xUnit test (Core) or a smoke check (game).

## A. Data (AC1)
- [x] A1 Test `GuardOpenTuningTests`: shipped file yields every guardOpen and puff key, every existing key unchanged; each listed fault throws and names the key. Code: records + parsing/validation in `HitReactionTuning` (`GuardOpen`, `Puff`).

## B. Core X3 (AC2, AC3, AC4, AC5, AC7)
- [x] B1 Test AC2 envelope (jab, cross, head, torso, P 0..30): rise by smoothstep, hold, return to exactly 0, per-tick change, 0..1 clamp. Code: `GuardOpen.Open/Step` in `src/Core/GuardOpen.cs`.
- [x] B2 Test AC3 rapid and mixed hits (second Open at every tick, same and other part; cross-fade sum; one-two driven by `PlayerFighter`). Code: restart from current values.
- [x] B3 Test AC4 timing against the moves (1 + attackFrames <= startup - 2; amounts per tick of a landing jab/cross with the one-tick lag; far miss and short head miss produce no Open). Code: data rule check only (no new code if B1/B2 are right).
- [x] B4 Test AC5 arm offset (roster, both arms, amounts, mirror, lengths, direction, no stance/kind dependence). Code: `GuardOpenArm.Offsets/Solve` in `src/Core/GuardOpen.cs`.
- [x] B5 Test AC7: Plan/HeadReachLimit/BodySurface take no guard-open input (compile-level plus the existing #21/#24 tests unchanged and green).

## C. Core X1 (AC10, AC11, AC12)
- [x] C1 Test AC10 curve (s(0)=0, smoothstep to 1 at grow, to 0 at grow+fade, lifetime, done, cross >= jab). Code: `ImpactPuff.Scale/Lifetime/IsDone`.
- [x] C2 Test AC11 ray directions (count, unit, Z=0, angles, none on the X axis). Code: `ImpactPuff.RayDirections`.
- [x] C3 Test AC12 lifetimes against `player-moves.json` (derived in the test).

## D. The sweep and tuning (AC6)
- [ ] D1 BLOCKED (worst cases in the developer report; test written, skipped) Test AC6 overlap sweep (every pair, jab/cross, both stances, both targets, every landing gap); tune `guardOpen` numbers inside the JSON ranges until it passes (BLOCKED report if impossible). Prints worst overlaps per window.

## E. Adapters in game/ (system 2 and 3)
- [ ] E1 `ImpactExtrasSwitch` + `FighterAnimator.Apply` guard-open input (PoseArm adds the Core offsets, early Restore check) + `OpponentController` owns `GuardOpen` (every footwork branch, restart).
- [ ] E2 `FightController`: `LandingPunchStarted` event, `InLandingPunch`, puff spawn after `Apply` on the contact tick; `ImpactPuffNode` (primitives, flat colour, unshaded, no depth test, frees itself).

## F. Smoke (AC8, AC9, AC13, AC14, AC15)
- [ ] F1 `SmokeGuard.cs`: AC8 glove clearance and arm lengths and return to rest; AC9 switch on/off comparison; AC13 to AC15 puff checks and no puff on miss/guard/slip/switch off.

## G. Final
- [ ] G1 `dotnet build Boxing.sln -warnaserror`, `dotnet test tests/Core.Tests`, `godot --headless --path . --build-solutions --quit`, smoke `SMOKE: PASS`.
- [ ] G2 Diff size check (production vs test lines); report ESCALATE if production is over ~400.
