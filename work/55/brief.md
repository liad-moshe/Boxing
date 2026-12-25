# Task 55: Slice F4 — overcommit and counters
Issue: #55   Branch: task/55-overcommit-counters   Type: mechanic   Route: table (new combat mechanic)

## Request
The client asked for "slice f4": slice F4 of docs/specs/fight-feel-architecture.md (APPROVED at G2, 2026-12-17),
Part 3, T5 "Overcommitment and counters".
- A cross, hook or uppercut that whiffs has a longer Recovery. The jab never whiff-extends.
- A punch landing on a boxer in that whiff recovery, or in power-punch Startup, is a Counter (damage and reaction
  multipliers, "Counter!" banner).
- ACs owned: AC1 (blocks this slice parses), AC21, AC22, AC23.

## Roles run (in order)
- game-designer · opus · slice spec that carves F4 out of the architecture (no new design), balance values, checklist
- boxing-consultant · sonnet · light review of the slice spec (architecture claim 7 is already reviewed)
- developer · sonnet · plan, TDD, Core + thin adapter
- qa · sonnet · acceptance tests, full run, playtest checklist
- kb-keeper · haiku · knowledge base update

## Roles skipped
- tech-artist · Milestone 1; the "Counter!" banner is plain HUD text

## Gates
G1 (route) · G2 (spec) · G3 (playtest, approve client-approval) · G4 (client merges)

## Model overrides
- game-designer · opus · rule (a) new combat mechanic · 2026-12-25

## Constraints
- Milestone 1. No external assets.
- Out of scope: momentum `counterBonus` (F15), hit-stop, shake, audio cues (F5, F9), richer AI counter tactics (F21).
  The CPU gets only the minimal use an AC needs.
- In scope from slice F2's deferrals: `counter.damageMult` and `scoring.counterBonus`.
- Systems (max 3): Core whiff/counter; fighter Recovery; banner.
- Files likely touched: src/Core, game/ (HUD banner, fight adapter, smoke), tests/Core.Tests,
  data/balance/fight-feel.json.
- Related open items, not part of this task: #38 (smoke test tied to the wall clock), #50 (tired guard/slip speed).
