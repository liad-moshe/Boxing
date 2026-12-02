# Task 21: Landed punches look like real contact
Issue: #21   Branch: task/21-punch-contact-realism   Type: mechanic (visual feedback, M1)   Route: table (ambiguous, G1 asked)

## Request
Punches that land should look more real. The glove should look like it is actually touching the other boxer's body, not just a hand visually covering the body. Needs to look real.

## Roles run (in order)
- game-designer · sonnet · spec: what "real contact" looks like (glove stops at body surface, hit reaction of the struck boxer, no rule change), acceptance criteria, playtest checklist
- boxing-consultant · sonnet · realism of how a landed jab/cross looks (head snap, torso recoil, glove compression, timing)
- developer · sonnet · plan.md, TDD for pure logic in src/Core, thin adapters in game/
- qa · sonnet · acceptance + build/test/smoke
- kb-keeper · haiku · feature-map update (Contact feedback, Fighter pose)

## Roles skipped
- tech-artist · Milestone 1 (no shader/procedural art work; effects must come from primitives and transforms)

## Gates
G1 (ambiguous class) · G2 · G3 · G4

## Model overrides
none

## Constraints
- M1 scope, no external assets, everything from code. No change to fight rules, timing, reach, damage or input.
- Today the opponent "does not react" to contact (docs/kb/feature-map.md, Contact feedback); this task adds a visual reaction only.
- Likely files: src/Core (new pure hit-reaction/contact logic), game/scripts/FighterAnimator.cs, FightController.cs, OpponentController.cs, data/balance/, tests/Core.Tests, smoke.
- Re-classify and re-ask G1 if the diff passes ~400 lines or more than 3 systems.
