# Task 48: Slice F1 - stamina core and condition
Issue: #48   Branch: task/48-stamina-core-condition   Type: mechanic   Route: table (full)

## Request
Build slice F1 of docs/specs/fight-feel-architecture.md (approved at G2 on 2026-12-17, merged in #47):
per-boxer stamina that actions spend and rest refills, Fresh/Tired/Exhausted condition (T7), a HUD stamina
bar, and the stamina stat going live (Q4). Owns AC1, AC33, AC34. Needs no previous slice.

## Roles run (in order)
- game-designer · sonnet · slice spec (docs/specs/stamina-condition.md) and the stamina block of data/balance/fight-feel.json; the architecture is already designed, so this carves it into a testable slice
- boxing-consultant · sonnet · light check of claim 9 (fatigue lowers force, not speed) against the slice spec only; the architecture review already applied the verdict
- developer · sonnet · plan.md, then TDD: Core stamina, Bout/fighter costs, HUD bar
- qa · sonnet · acceptance tests for AC1, AC33, AC34, full build/test/smoke, Godot-3 drift scan
- kb-keeper · haiku · docs/kb update (src/ and game/ change)

## Roles skipped
- tech-artist · M1 slice with no visual decision (the HUD bar uses plain primitives; sensory visuals are F8 in M2)

## Gates
G1 (route) · G2 (slice spec) · G3 (playtest) · G4 (client merges)

## Model overrides
none (game-designer stays on sonnet: the table allows opus for a new mechanic, but the architecture spec was already designed on opus)

## Constraints
- Milestone M1 scope; no external assets; all numbers come from data/balance/fight-feel.json (AC1).
- About 400 lines of diff, at most 3 systems (Core stamina; Bout/fighter costs; HUD bar). Over that: re-classify and re-ask G1.
- Pure logic in src/Core with xUnit tests; Godot nodes in game/ stay thin.
- Files likely touched: src/Core (new Stamina), Bout/fighter code, game/ HUD, data/balance/fight-feel.json, docs/specs/, docs/kb/.

## Diff-size note (2026-12-18)
Developer diff ~1,890 added lines (production ~560, tests+smoke ~1,300), 3 systems. Over the ~400-line trigger; the task was already routed as a full mechanic, so the client was re-asked and chose to continue to QA as is.
