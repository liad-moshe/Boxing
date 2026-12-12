# Task 35 (playtest fix): stutter on interaction with the AI boxer
Issue: #35   Branch: task/35-ai-opponent-fighting   Type: bug   Route: playtest fix (PR #37)
## Request
Client playtest comment on PR #37: "the game stutter badly when an interaction with the ai boxer occurs". Which interaction is unknown.
## Roles run (in order)
- developer · sonnet · find the cause by measuring (repro test or smoke timing first), then fix
- qa · sonnet · verify; foreground commands only, no background tasks
- kb-keeper · haiku · only if src/ or game/ behaviour map changes
## Roles skipped
- game-designer, boxing-consultant, tech-artist · no spec, boxing or visual change expected
## Gates
G3, G4 (client re-approves client-approval after the push)
## Model overrides
none
## Constraints
No external assets. Keep AiSwitch-off behaviour identical. Re-read docs/specs/ai-opponent.md before changing behaviour; a spec change goes back to the Producer. Related history: #33 camera stutter (docs/specs/dynamic-fight-camera.md).
- kb-keeper skipped for the stutter fix: internal optimisation only, no behaviour, input or UI change; kb-check paths verified locally
