# Plan 55: slice F4, overcommit and counters

Spec: docs/specs/overcommit-counters.md. One step = a failing test, then code, then `dotnet test tests/Core.Tests` green.

## Core
- [x] 1. Safety baseline BEFORE any code: golden trace of a seeded 3-minute bout on the pre-F4 build. Test: `OvercommitSafetyTests` (AC-F4-2, first half).
- [x] 2. `OvercommitTuning.Parse` for the `overcommit` and `counter` blocks. Test: `OvercommitTuningTests` (AC1).
- [x] 3. Whiff and longer Recovery, `whiffExtra`, WhiffRecovery, pose over the longer length. Test: `WhiffRecoveryTests` (AC21.1 to AC21.4).
- [x] 4. Counter rule and damage and points, strike flag, Slipped noted on the attacker, order in the bout tick. Test: `CounterTests` (AC22.1 to AC22.3).
- [x] 5. Counter hit-reaction multiplier before the stack cap. Test: `CounterReactionTests` (AC22.4).
- [x] 6. Minimal CPU punish in the brain. Test: `AiPunishTests` (AC-F4-1).
- [x] 7. Banner text in `ContactBanner`. Test: `CounterTests` (banner facts).
- [x] 8. Determinism, tick budget and F2 feel bands with the setup on. Test: `OvercommitSafetyTests` (AC-F4-2 second half, AC-F4-3).
- [x] 9. AC23 scripts and per-seed table, tuning only as the spec's table allows. Test: `OvercommitBalanceTests` (AC23); table in work/55/ac23.md.

## Adapter
- [x] 10. GameSession, FightController ("Counter!" / "CPU Counter!" label, reaction multiplier), OpponentController. Test: headless smoke.
- [x] 11. Smoke section `counter` (AC22.5). Test: `SmokeCounter.cs`, headless smoke.

## Finish
- [x] 12. All four checks of docs/process/commands.md. AC-F4-4 is the playtest checklist in the spec.
