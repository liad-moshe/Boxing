# Task 57: Points-decision end text is cut off on narrow windows
Issue: #57   Branch: task/57-end-text-fit   Type: bug   Route: table (bug fix)

## Request
The client asked to do this follow-up from task 55 in the same session. The end-of-fight points-decision line is about
980 to 1075 px wide at its 56 pt font, so it is cut off in a 960 px wide 4:3 window (and at 1024 px with three-digit
totals or a draw). The label is in game/scripts/HealthHud.cs.
Done: every outcome text fits and overlaps nothing at 800x600, 960x720, 1024x768, 1280x720 and 1920x1080, with a smoke
layout check that fails before the fix.

## Roles run (in order)
- developer · sonnet · repro (failing smoke layout check) first, then the fix
- qa · sonnet · independent verification and playtest checklist
- kb-keeper · haiku · only if the feature or UI map changes

## Roles skipped
- game-designer · bug fix, no rule or design change
- boxing-consultant · no boxing claim
- tech-artist · Milestone 1

## Gates
G3 (playtest, approve client-approval) · G4 (client merges)

## Model overrides
none

## Constraints
- Milestone 1. No external assets.
- Keep the outcome wording and rules unchanged; this is layout only.
- The text must also stay clear of the "Counter!" line (task 55) above it and the "Target:" label below.
- Files likely touched: game/scripts/HealthHud.cs, game/scenes/smoke/.
- Smoke test is tied to the wall clock (#38): use a timeout.
