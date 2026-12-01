# Task 16: Dynamic fight camera — playtest fix
Issue: #16   Branch: task/16-dynamic-fight-camera   Type: ui   Route: playtest fix (PR #17)

## Request
Client comment on PR #17: "Zoom in more. Much closer. It should feel real close with boxers."
Item 1 (tweak): retune the zoomed-in framing so the fight view is much closer. Client approved proposal: intro.endDistanceM from 4.4 to about 3.0 on this branch. Core behaviour (intro, follow, punch-in) unchanged.

## Roles run (in order)
- game-designer · sonnet · update numbers in data/balance/camera.json and docs/specs/dynamic-fight-camera.md (endDistanceM, dependent values, ACs/checklist wording), check punchIn.maxM <= 0.1 x endDistanceM, check AC11/AC12 consequences
- developer · sonnet · adjust tests/code whose expectations depend on the old numbers; repro/updated tests first
- qa · sonnet · re-verify

## Roles skipped
- boxing-consultant · presentation only
- tech-artist · Milestone 1
- kb-keeper · skipped: no src/, game/ or project.godot change since ae74055 (recorded 2026-12-01)

## Gates
G3 again after the push (client re-approves client-approval). G4 merge by client.

## Model overrides
none

## Constraints
- Under ~400 changed lines, no new systems. No external assets. No protected paths.
- Keep the spec's acceptance criteria true; if a number change makes one false, the designer rewrites it and the Producer shows the client.
