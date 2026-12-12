# Task 35: Add basic AI opponent fighting
Issue: #35   Branch: task/35-ai-opponent-fighting   Type: mechanic   Route: table (new combat mechanic)
## Request
Add a basic AI opponent that fights back. Today the opponent only bounces and reacts to hits; it takes no input and never attacks.
## Roles run (in order)
- game-designer · opus · new combat mechanic, writes the spec (AI states, forgiving tuning, data/balance)
- boxing-consultant · sonnet · opponent punch/defend behaviour and any real-boxing claims
- developer · sonnet · src/Core AI state machine (TDD) plus thin game/ adapter
- qa · sonnet · acceptance tests, build, smoke
- kb-keeper · haiku · src/ and game/ change
## Roles skipped
- tech-artist · no new visuals; the opponent uses the existing animator
## Gates
G1 (route), G2 (spec), G3, G4
## Model overrides
- game-designer · opus · rule (a) · 2026-12-12
## Constraints
No external assets. Pure logic in src/Core with xUnit tests; Godot nodes are thin adapters. Forgiving by default (docs/vision.md). Files likely touched: src/Core, game/scripts (OpponentController, FightController), data/balance, docs/specs, docs/kb. Re-classify if the diff exceeds ~400 lines or touches more than 3 systems.
## G1/G2 decisions (2026-12-12)
- G1 OK. G2 OK on docs/specs/ai-opponent.md; client answers: Q1 two PRs, Q2 try the 0.25 s tell at playtest first (no wind-up now), Q3 blocked glove passing through is OK, Q4 forgiving defaults OK.
- This task (#35) ships STEP 1 only (opponent attacks; player can block/slip/get hit; Recover guard-up gives Blocked). Step 2 (AI Defend, Slipped, Measure/Defend guards) goes to a follow-up issue.
- G1 re-check (2026-12-12): diff over ~400 lines, 3 systems; client approved one PR.
