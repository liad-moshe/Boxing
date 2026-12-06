# Task 22: Landed punches: opponent guard opens on a hit (X3) and small impact puff (X1)
Issue: #22   Branch: task/22-guard-open-impact-puff   Type: mechanic   Route: table (full)

## Request
Follow-up to #21. Build extra X3 (the struck boxer's raised guard gloves open or drop on a hit, so the
attacking glove never passes through them) and extra X1 (a small impact puff or flash built from
primitives at the contact point). Spec reference: docs/specs/punch-contact.md (extras X1, X3). Own spec
addendum. No external assets, no change to fight rules, timing or input. Builds on merged tasks 21 and 24
(head and body punches).

## Roles run (in order)
- game-designer · opus · new combat mechanic, spec addendum with testable AC (rule a)
- boxing-consultant · sonnet · needs:boxing, X3 realism claim [S15]
- developer · sonnet · src/Core logic (TDD) plus thin game/ adapters
- qa · sonnet · independent verification
- kb-keeper · haiku · src/ and game/ change

## Roles skipped
- tech-artist · Milestone 1: never routed; the puff is built from code primitives by the developer

## Gates
G1 (mechanic: full route), G2, G3, G4

## Model overrides
- game-designer · opus · rule (a) · 2026-12-06

## Constraints
- Milestone 1 scope. No external assets: the puff is primitives/CSG or ArrayMesh only.
- No change to fight rules, timing or input. Guard opening must not alter hit/damage outcome.
- Watch size: the diff limit is ~400 lines or more than 3 systems (opponent arm posing, effect mesh,
  hit reaction timing). Re-classify if exceeded (task 21 split X1/X3 out for this reason).
- Files likely touched: src/Core (hit reaction/guard tuning), game/scripts/FighterAnimator.cs,
  game/scripts/FightController.cs, a new impact-effect adapter, data/balance/hit-reaction.json,
  docs/specs/ (addendum), tests/Core.Tests.
- Labels already on the issue: type:mechanic, needs:boxing, needs:design.
- game-designer · opus · rule (a) · 2026-12-07 · re-run to revise AC6/AC11 after developer BLOCKED (same new mechanic)
