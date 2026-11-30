# Task 14: Boxer leg movement (footwork animation)
Issue: #14   Branch: task/14-boxer-leg-footwork   Type: mechanic (closest fit; ambiguous, G1 asked)   Route: table (new combat mechanic, trimmed)

## Request
Boxers' legs do not move at all, which looks unrealistic. Needs boxing leg movements.

## Roles run (in order)
- game-designer · sonnet · spec for footwork animation (idle bounce, movement steps, weight shift on punches/slips) + playtest checklist
- boxing-consultant · sonnet · realism of stance and footwork, cited
- developer · sonnet · procedural leg animation (pure logic in src/Core, thin adapter in game/), TDD
- qa · sonnet · verify
- kb-keeper · haiku · if src/ or game/ changed

## Roles skipped
- tech-artist · Milestone 1 (never routed)

## Gates
G1 (ambiguous class), G2, G3, G4

## Model overrides
none (designer opus not requested: this is an animation of an existing mechanic, not a new combat mechanic; client may ask for it)

## Constraints
Milestone 1 scope; no external assets (procedural primitives only); likely touches boxer rig/animation in game/ and src/Core.

## Re-classification note (2026-11-30)
Code diff is ~1450 added lines (about 520 are xUnit tests, 290 smoke), over the ~400-line trigger. Production code is about 500 lines in one system (footwork: Core logic + 3 adapters). The route already includes every mechanic-route role and all gates, so re-asking G1 would change nothing; disclosed to the client in the G3 briefing.
