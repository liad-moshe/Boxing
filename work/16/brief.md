# Task 16: Dynamic fight camera (intro zoom-in, follow the human player)
Issue: #16   Branch: task/16-dynamic-fight-camera   Type: ui   Route: table (UI change; G1 asked because classification is borderline)

## Request
Make the fight camera more exciting and less static.
- At match start: camera begins zoomed out (whole ring visible), then quickly zooms in closer than the current framing to signal the start. The zoomed-in level does not fit the whole ring.
- During the fight: camera always follows the human player left/right while the rest of the ring stays visible.
- Designer may suggest extra ideas (optional, separated from the core request).

## Roles run (in order)
- game-designer · sonnet (light) · spec: camera states, zoom levels, follow rules, optional extras, acceptance criteria, playtest checklist
- developer · sonnet · plan.md, TDD (pure camera math in src/Core, thin Camera3D adapter in game/)
- qa · sonnet · acceptance + build/test/headless smoke
- kb-keeper · haiku · game/ will change

## Roles skipped
- boxing-consultant · no real-boxing claim (presentation only); re-add if the spec makes one
- tech-artist · Milestone 1 (never routed); no shader work required

## Gates
G1 (borderline class: ui vs visual M2+), G2, G3, G4

## Re-classification check (2026-12-01)
Developer diff ~2375 lines (~911 src+game, rest tests/spec), 3 systems. Over the ~400-line trigger, so G1 was re-asked; client chose to KEEP the ui route (lean: QA then kb-keeper).

## Model overrides
none

## Constraints
- Milestone 1 scope, no external assets, code-only visuals.
- Likely files: src/Core (camera rig math + tests), game/ (Camera3D adapter, fight scene), docs/kb.
- Pure logic in src/Core; warnings are errors.
