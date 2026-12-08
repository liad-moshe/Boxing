# Task 27: More famous punches and combinations; faster fight pace
Issue: #27   Branch: task/27-punch-variety-pace   Type: mechanic   Route: table (new combat mechanic)

## Request
Client: "need to add more types of famous boxing punches including well known combinations. And I feel like the pace should be faster. feels slow compared to real life boxing that I watch."
Two parts, one task: (1) new punch types + well-known combos; (2) faster pace (punch/recovery/footwork timings, in data/balance/). Pace tuning is folded in because combo timing and base pace depend on each other.

## Roles run (in order)
- game-designer · opus · new combat mechanic (rule (a)) · spec, controls for combos, balance data, playtest checklist
- boxing-consultant · sonnet · famous punches/combinations and "pace" are real-boxing claims (needs:boxing)
- developer · sonnet · plan.md, TDD, src/Core + thin game/ adapters
- qa · sonnet · independent verification
- kb-keeper · haiku · src/game change expected

## Roles skipped
- tech-artist · Milestone 1 (never routed)

## Gates
G1 (mechanic) · G2 · G3 · G4

## Model overrides
game-designer · opus · rule (a) · 2026-12-08

## Constraints
Milestone 1 scope; no external assets (all code-generated); builds on #24 head/body punches and #12 left/right punches. Files likely touched: data/balance/player-moves.json, footwork.json, src/Core (combo/punch logic + tests), game/ input and animation adapters, docs/specs/. Watch the ~400-line / >3-systems re-classify trigger.
