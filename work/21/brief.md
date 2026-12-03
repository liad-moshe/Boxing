# Task 21 (playtest fix): reaction timing for combos
Issue: #21   PR: #23   Branch: task/21-punch-contact-realism   Type: mechanic   Route: playtest fix

## Request (client comment on PR #23, 2026-12-03)
Item 1: "When throwing cross then jabs or the other way around - by the time the second punch hits, the body of the other boxer comes back to neutral so the second hit causes him to bounce again so second checklist is not reproducible."
Item 2 (head vs body punches) is NOT done here: new issue #24.

## Roles run (in order)
- game-designer · sonnet · retune hit-reaction timing so a one-two or cross-then-jab at natural pace stacks on the running reaction; reword spec playtest item 3; no opus (balance tweak, not a new mechanic)
- developer · sonnet · only if code/tests need changes (tests that pin the old numbers)
- qa · sonnet · re-verify
- kb-keeper · haiku · only if src/ or game/ changes

## Roles skipped
- boxing-consultant · recovery time has no source (already tuning), no realism claim changes
- tech-artist · Milestone 1

## Gates
G3 and G4 stay with the client (re-test and approve client-approval again after the push).

## Model overrides
none

## Constraints
- Balance/tuning only where possible: data/balance/hit-reaction.json (holdFrames, returnFrames, maybe stack numbers). No change to player-moves.json timings, rules, reach, camera.
- Keep the AC10 stack cap and the maxHeadDisplacementM ceiling test passing (Ghost 0.242 of 0.25 at cap, little room).
- Under ~400 changed lines, 3 systems max; otherwise propose a new issue.

## Playtest fix (PR #23 comment): kb-keeper skipped
No src/, game/ or project.godot change in this fix (tuning JSON, spec, tests only).
