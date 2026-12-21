# Task 51: Health, wear, KO and points decision (slice F2)
Issue: #51   Branch: task/51-health-ko-points   Type: mechanic   Route: table
## Request
Slice F2 of docs/specs/fight-feel-architecture.md (rows F2, Parts 3 and 4): health for both boxers driven by landed
punches (attacker power vs defender chin, F1 condition damage multipliers), wear, KO at health 0, and a points
decision at the end of the single round, with HUD and end-of-bout text. Owns AC1, AC28, AC34 (power and chin parts),
AC41 (single round). Depends on F1 (merged, #49).
## Roles run (in order)
- game-designer · opus · new combat mechanic spec (rule a); reads fight-feel-architecture.md and stamina-condition.md
- boxing-consultant · sonnet · spec Q10 marks F2 as needing a realism check (scoring, KO, wear)
- developer · sonnet · plan.md, then TDD (src/Core health + scoring, Bout end, HUD/end text)
- qa · sonnet · acceptance, build/test/smoke
- kb-keeper · haiku · src/ and game/ will change
## Roles skipped
- tech-artist · Milestone 1, never routed; visual feedback for damage is F8 (M2)
## Gates
G1 G2 G3 G4
## Model overrides
- game-designer · opus · rule (a) · 2026-12-21
## Constraints
- Milestone M1, no external assets, everything from code.
- Max ~400 lines of diff and 3 systems (Core health; Bout end + scoring; HUD/end text); otherwise re-classify and re-ask G1.
- Out of scope: multiple rounds (F10), knockdown/count (F16), body-work effects (F11), eye swelling (F19), heart (F20).
- Note: open issue #50 (tired guard raise/slip) is separate from F2.
- Files likely touched: src/Core (health, scoring), game/ Bout and HUD, data/balance, tests/.
- Diff-size re-ask (2026-12-21): developer diff ~1550 lines (non-test ~730), 3 systems; G1 re-asked per routing.md.
