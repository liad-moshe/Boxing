# Task 27: More famous punches and combinations; faster fight pace
Issue: #27   Branch: task/27-punch-variety-pace   Type: mechanic   Route: table (new combat mechanic)

## Request
Client: "need to add more types of famous boxing punches including well known combinations. And I feel like the pace should be faster. feels slow compared to real life boxing that I watch."
Three parts, one task (part 3 added by the client on 2026-12-08, before G1 was answered): (1) new punch types + well-known combos; (2) faster pace (punch/recovery/footwork timings, in data/balance/). Pace tuning is folded in because combo timing and base pace depend on each other.
(3) Client: "the time window when slipping and punching right after is frustrating. I often find myself trying to punch while slipping with nothing happening."
Producer read-only finding (src/Core/PlayerFighter.cs CanStart, data/balance/player-moves.json): a slip is 3 startup + 15 active + 12 recovery ticks, and a punch is accepted only in the last 12 recovery ticks (cancelInto). A punch pressed earlier is discarded: there is no input buffer. Guarding also rejects punches. The fix belongs with the combo work (input buffering / earlier slip-cancel window): same files and system as parts 1-2.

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

## Amendment 2026-12-08 (after G2)
Client approved the spec and the 3-PR split (G2 yes; punch-from-guard stays on as the spec recommends; keys U/I/M/comma as in the spec). This branch/PR (#27) delivers STEP 1 ONLY: pace, slip-then-punch, chains and jab/cross combos (spec "Size and order of work"). Steps 2 (hooks) and 3 (uppercuts) get their own issues, branches and G3 playtests after step 1 ships; the approved spec covers all three, so they skip a new G2. Steps 2/3 data entries already in data/balance stay inert until their step. Size re-classification (G1 re-ask) is resolved by this split: step 1 is estimated at 200-280 prod lines, 3 systems or fewer.
