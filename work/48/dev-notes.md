# Dev notes: task 48, slice F1 (stamina core and condition)

## What was built
- Core (src/Core): `StaminaTuning` (parse and validate the `stamina` block; errors name `stamina.<key>`), `Stamina` (meter: max from stat, Spend, Settle = regen then condition, hysteresis, `Set` test hook), `StaminaCondition` + `.Word()`, `StaminaBarLayout` (HUD geometry).
- Fighter/bout: `PlayerFighter.Stamina` (optional; null = stamina off). On a start tick (`Begin`) the cost is paid and, for punches, the extra Startup and the damage multiplier are latched from the condition BEFORE that cost. `PlayerFighter.StartupFrames` is the effective Startup; Phase, PhaseFrame, move end and `PoseBlend` use it. `PunchDamageMult` carries the multiplier (applied by F2). `Bout(..., StaminaSetup?)` builds both meters, charges `blockedHit` to the defender on the Blocked outcome, then settles both meters (regen, condition) so costs of a tick always come before its regen.
- Game: `GameSession.Stamina` (loads fight-feel.json) and `StaminaOverride` (smoke hook); `FightController` builds the bout with both stamina stats and a `StaminaHud` (plain rectangles + labels, refreshed at the end of every physics tick, read-only).
- Stale text: top-level `_comment` of fight-feel.json, CharacterSelect.cs class doc, and (extra, same wording problem) the `_comment` of fighters.json.

## Decisions and deviations (please read)
1. **Settle ordering**: a fighter standalone (AI off, tests) settles its own meter at the end of `Tick`; inside `Bout.Tick` both fighters have `DeferStaminaSettle` true and the bout settles them after the outcomes, so a blocked-hit cost of tick c is followed by that tick's regen rule (delay restarts on c).
2. **AC1 cross-rule "tiredShare + conditionHysteresis > 1"**: unreachable with the ranges in the block's `_comment` (tiredShare at most 0.6, hysteresis at most 0.15), so the parser does not carry a dead check and no test exists for it; the other cross rules are tested. The range of `exhaustedShare` is 0.02..1 plus the cross rule `exhaustedShare + conditionHysteresis <= tiredShare` (same effect as the comment's "0.02 to tiredShare - hysteresis").
3. **AC-F1-3 hook arc**: `PoseBlend.HookArc` = 4b(1-b) peaks at exactly 1 when b = 1/2; a Startup of 8 ticks samples that, one of 7 does not. The test treats the arc's range as 0..1 (its mathematical range) instead of the sampled range of the shorter punch. Every other channel is checked against the sampled range of the normal punch. Per-tick steps are never larger than the normal punch's largest.
4. **Smoke**: all older smoke sections run with stamina OFF (`GameSession.StaminaOverride` set in `Smoke._Ready`), i.e. the build before F1, so none of their exact-frame checks can shift. The new section `stamina` (SmokeStamina.cs, runs last) switches it on: bars at 1280x720 and 960x720 (outer thirds, no overlap, marks, fill, word on every sampled frame), a mashing fight, a new ring starts full and FRESH, `enabled` false hides both bars. If the headless window refuses to resize, the check still uses the real visible-rect width of the moment.
5. **AI off in the game** (`AiSwitch` false, smoke only): the CPU is not ticked, its meter stays full.
6. Costs are not spent while a press is dropped, buffered or expired: `Begin` is the only spend point (single place for press, buffered, cancel, counter, from-guard).
7. HUD colours and layout numbers (margin 2 percent of window width, bar at y 74, labels at y 40) are code constants of the adapter/Core layout, not balance data. Room above y 40 is left for the F2 health bar.

## Acceptance map
AC1: StaminaTuningTests. AC33.1: StaminaFighterTests (costs, buffered, dropped, cancel, guard, counter). AC33.2: StaminaBoutTests. AC33.3/33.4/33.6: StaminaTests. AC33.5, 33.7, 33.8: StaminaFighterTests. AC34: StaminaTests, StaminaFeelTests. AC-F1-1/2/5: StaminaBoutTests. AC-F1-3/4: StaminaFeelTests. AC-F1-6: SmokeStamina.cs (smoke). AC-F1-7: playtest.

## Running the checks (docs/process/commands.md)
`dotnet build Boxing.sln -warnaserror`; `dotnet test tests/Core.Tests` (about 1.5 min; `--filter "FullyQualifiedName~Stamina"` runs just this slice); `godot --headless --path . --build-solutions --quit`; the smoke `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` (several minutes, 60 ticks per second wall time).

## For QA and kb-keeper
- Tuning lever if the playtest finds Tired too subtle: `tiredStartupExtraFrames` in fight-feel.json (jab 5 to 6 ticks is +20 percent; 2 gives +40 percent).
- Roster: Anvil and Ghost both have stamina 6, so max is equal (accepted at G2).
- kb: feature-map needs rows for stamina (Core), the HUD bars, the `stamina` data block, and the "display-only" wording of the roster/character-select rows; input-map unchanged.
- The `Stamina.Set` hook is public on purpose (AC33.5/33.6 need it); nothing in game/ calls it.
