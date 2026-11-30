# Task 14 (playtest fixes): Boxer leg movement
Issue: #14   Branch: task/14-boxer-leg-footwork   PR: #15   Type: mechanic   Route: playtest fix

## Request (client comment on PR #15)
1. Boxers' shorts are too square-ish and too big.
2. The top of the shorts flickers.
3. After a slip, a punch with the opposite-side hand makes the boxer move to the punch side too fast and not smoothly. Not realistic.

## Roles run (in order)
- game-designer · sonnet · item 3: spec a smooth blend between slip and punch footwork poses (docs/specs/boxer-footwork.md, data/balance/footwork.json)
- developer · sonnet · items 1-3, repro test first for defects (2, 3)
- qa · sonnet
- kb-keeper · haiku · if src/ or game/ changed

## Roles skipped
- boxing-consultant · no new real-boxing claim (smoothing and shorts look are visual)
- tech-artist · Milestone 1

## Gates
G3 (re-approve client-approval), G4. No G1/G2: client approved this plan in /playtest-feedback.

## Model overrides
none

## Constraints
Animation/visual only: no change to hit timing, damage, walk speed. No external assets. Stay under ~400 changed lines, else propose new issues.
