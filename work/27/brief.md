# Task 27 (playtest fix 1): stop mashing from looking like combos
Issue: #27 (step 1 of 3, PR #28)   Branch: task/27-punch-variety-pace   Type: playtest fix   Route: playtest fix (designer -> boxing-consultant -> G2 -> developer -> qa -> kb-keeper)

## Request (client comment on PR #28, 2026-12-11)
"Combos are working. But there are other punches coming too fast together but they are not considered as combo by the game, and I'm not sure how true to life it is - for example double cross happens way too fast. looks like a combo, or cross then jab - while the game does not call it a combo, it looks so fast like it's another type of combo. I don't want the game to allow it so easy. This way it encourages button mashing."
Items: (2) double cross too fast; (3) other unnamed quick sequences (cross then jab) look like combos; (4) design intent: do not reward mashing.
Producer finding: cross.cancelInto = jab, slips (no cross), so a mashed second cross is buffered (8 ticks) and starts the instant the first ends; cross -> jab cancels from the first recovery tick at full speed with no name.

## Roles run (in order)
- game-designer · sonnet (tweak, no opus override) · propose the anti-mash rule + data values, amend spec
- boxing-consultant · sonnet · realism of same-hand repeats / cross-then-jab speed
- developer · sonnet · repro tests first, then rules
- qa · sonnet · re-verify (new QA cycle 1 for this fix)
- kb-keeper · haiku · if src/game behaviour map changes

## Roles skipped
- tech-artist · Milestone 1

## Gates
G2 (spec change) · G3 re-approve client-approval · G4 merge

## Model overrides
none

## Constraints
Step 1 scope only; the fix must stay small (< ~400 lines, <= 3 systems) else propose a new issue. No external assets. Keep the faster-pace and slip-then-punch gains: named combos stay fast, only unnamed/same-hand repeats get slower. Files likely: data/balance/player-moves.json, src/Core/PlayerFighter.cs/MoveSet.cs/ComboTable.cs, tests, docs/specs/punch-variety-and-pace.md, docs/kb.
