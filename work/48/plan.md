# Plan: task 48, slice F1 (stamina core and condition)

Each step: failing xUnit test first, then code, then `dotnet test tests/Core.Tests` green.

- [x] 1. Data + parser (AC1): copy fight-feel.json into the test output; `StaminaTuning.Parse(json, statMax)` reads the whole `stamina` block, every key/range/cross-rule error names the key. Test: shipped values read; table of bad copies each throws naming the key.
- [x] 2. Core `Stamina` meter (R1, R3, R4; AC33.3, 33.4, 33.6, AC34 max): max from stat, Spend clamps at 0, regen delay, guard multiplier, condition hysteresis, Set hook. Tests per AC.
- [x] 3. Fighter costs + condition on start (R2, R5; AC33.1, 33.5, 33.7, 33.8): PlayerFighter takes an optional Stamina; cost on the start tick (press, buffered, cancel, counter, guard), extra Startup latched (Phase/PhaseFrame/TotalFrames/PoseBlend use effective Startup), damage mult carried. Tests.
- [x] 4. Bout hooks (R2 blockedHit, R3 ordering; AC33.2, AC-F1-1): Bout builds both meters from a StaminaSetup, defers the settle until after outcomes, charges the defender on Blocked. Tests.
- [x] 5. Safety (AC-F1-2, 3, 4, 5): enabled false = same trace; pose ranges with longer Startup; masher and patient bands; determinism + budget.
- [x] 6. Game wiring: GameSession loads the stamina tuning, Main/FightController pass the stat; `StaminaBarLayout` (Core, tested) + `StaminaHud` node (bars, marks, word), read-only. Smoke section for AC-F1-6.
- [x] 7. Stale comments: top-level `_comment` of fight-feel.json, "Stats are display-only" in CharacterSelect.cs (and fighters.json `_comment`).
- [x] 8. Run all four checks from docs/process/commands.md; write dev-notes.md.
