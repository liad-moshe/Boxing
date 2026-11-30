# Task 14 (playtest fixes, round 2): Boxer leg movement
Issue: #14   Branch: task/14-boxer-leg-footwork   PR: #15   Type: mechanic   Route: playtest fix

## Request (client comment on PR #15, round 2)
Flicker is solved. Remaining: after pressing Q/E (slip) and then punching with a punch that leaves the boxer leaning to the side opposite the slip, it looks like the boxer resets to the other side. Not organic.

## Roles run (in order)
- game-designer · sonnet · spec smooth blending of the upper-body lean (slip yaw/roll in FighterAnimator, not smoothed in round 1) between slip and punch lean
- developer · sonnet · implement, repro test first
- qa · sonnet
- kb-keeper · haiku · if src/ or game/ changed

## Roles skipped
- boxing-consultant · no new real-boxing claim (visual smoothing)
- tech-artist · Milestone 1

## Gates
G3 (re-approve client-approval), G4. Client approved this plan in /playtest-feedback.

## Model overrides
none

## Constraints
Animation only: no change to hit timing, damage, walk speed. No external assets. Under ~400 changed lines.
