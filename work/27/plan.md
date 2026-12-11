# Plan, task 27 playtest fix 1: "named or wait" (rule C7, AC40 to AC47)

Scope: Core move rules only (PlayerFighter, MoveSet, ComboTable) + tests + smoke script. No data value changes.

- [x] 1. Red tests first: tests/Core.Tests/NamedOrWaitTests.cs (AC1 data keys, AC40 switched-off equivalence and named combos untouched, AC41 unnamed follow-ups wait to F, AC42 mashers, AC43 named timings, AC44 grace window, AC45 slip/guard/new fighter, AC46 slip counter after a punch, AC12 amended, AC10 amended, AC11 amended)
- [x] 2. MoveSet: read and validate combo.namedCancelsOnly (bool) and combo.unnamedResetFrames (whole 0 to 30) (AC1)
- [x] 3. ComboTable: IsPrefix with one extra punch (no allocation) (C7 rule 1, AC10, AC41)
- [x] 4. PlayerFighter: named-cancel test in CanStart with the target of the press tick (S4), reset window after an uncancelled punch end, named follow-up from the reset starts as a flow punch, slip clears the reset, chain kept through the reset (AC10 to AC12, AC40 to AC46)
- [x] 5. Update old tests to the new rules: InputBufferTests, ChainAndComboTests (AC10, AC11, AC12, AC16), PlayerFighterTests, StanceTests, UpperBodyLeanTests (AC14), HitReactionTests (AC15), QaStep1ReferenceModelTests (reference model), others the run shows
- [x] 6. Smoke script (game/scripts or game/scenes/smoke SmokeFight.cs): AC47 timings
- [x] 7. Run the four commands of docs/process/commands.md until green; report
