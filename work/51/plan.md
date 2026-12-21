# Plan: task 51 (slice F2, health, wear, KO, points)

Order is TDD: each step is a failing test, then code, then `dotnet test tests/Core.Tests` green.

- [x] 1. Parser `HealthRules.Parse` (health, scoring, boutEnd blocks) with key-named errors. Test: tests/Core.Tests/HealthTuningTests.cs (AC1).
- [x] 2. Damage formula and `Health` (share, wear, floor, Set hook). Tests: HealthTests.cs (AC28.1 factors, AC28.3 wear, AC34 factors).
- [x] 3. `Bout` health wiring: damage on Landed contact tick for both boxers, condition mult, body share, no damage for Blocked/Slipped (AC28.1, AC28.2, AC28.4, AC34 mirror and Anvil/Ghost ratio).
- [x] 4. Punch points (AC41.1) and KO / double KO / KO beats time-up (AC-F2-1).
- [x] 5. Round clock in bout ticks, time-up decision, `BoutReadout` clock and end lines (AC41.2, AC-F2-3).
- [x] 6. Frozen bout after the end, no AI draws (AC-F2-2); health off equals old bout (AC-F2-4).
- [x] 7. Forgiving band AC-F2-5 (10 seeds, Anvil vs Anvil, shipped data).
- [x] 8. Adapters: `GameSession.Rules`, `FightController` wiring (frozen gate), `HealthHud` (bars, clock, end text), Contact/Combo/Hit labels moved down, `Main.Clock` takes `boutEnd.roundSeconds`.
- [x] 9. Smoke `SmokeHealth.cs` (AC-F2-6), older sections run with health off.
- [x] 10. Run the four checks in docs/process/commands.md.
