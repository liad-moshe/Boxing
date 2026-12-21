# Task 53: Range bands and live reach (slice F3)
Issue: #53   Branch: task/53-range-bands-reach   Type: mechanic   Route: table
## Request
Slice F3 of docs/specs/fight-feel-architecture.md (row F3, Part 2: table T2 and "Reach versus pressure"): a per-bout
range band (Pocket / Mid / Outside) computed from the gap with hysteresis, each punch's reach scaled by the reach stat
(Ghost 7 vs Anvil 5, about 3%), and an AI engage check that uses the band. Owns AC1, AC12, AC13. No dependencies
(F1 #49 and F2 #52 are merged).
## Roles run (in order)
- game-designer · opus · new combat mechanic spec (rule a); reads fight-feel-architecture.md Part 2 and fight-feel.json
- boxing-consultant · sonnet · spec row F3 marks claim 8 (reach, an association only [S26]) for a realism check
- developer · sonnet · plan.md, then TDD (Core band, reach from stats, AI engage check)
- qa · sonnet · acceptance, build/test/smoke
- kb-keeper · haiku · src/ and game/ will change
## Roles skipped
- tech-artist · Milestone 1, never routed; camera Mid/Pocket framing is F6 (M2)
## Gates
G1 G2 G3 G4
## Model overrides
- game-designer · opus · rule (a) · 2026-12-21
## Constraints
- Milestone M1, no external assets, everything from code.
- Max ~400 lines of diff and 3 systems (Core band; reach from stats; AI engage check); otherwise re-classify and re-ask G1.
- Out of scope: stopping jab and slip-step (F12), ropes/pin/pivot (F13), clinch (F14), camera framing (F6), the
  rest-regen multiplier use of Outside beyond what F1 already reserved (confirm in spec), tired guard raise (#50).
- Files likely touched: src/Core (range band), game/ fighter reach + AI, data/balance/fight-feel.json, tests/.
