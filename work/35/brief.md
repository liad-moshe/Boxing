# Task 35: Add basic AI opponent fighting
Issue: #35   Branch: task/35-ai-opponent-restart   Type: mechanic   Route: table (full)

## Request
The opponent currently stands and bounces, takes no input and never attacks. Add a basic AI opponent that
fights back (approach, attack, defend, recover), tuned forgiving by default (docs/vision.md, roadmap M1).
Acceptance idea: the opponent moves, throws punches and defends with the same move rules as the player; a
landed opponent punch is visible; the AI is deterministic and testable in src/Core.

Client decision (2026-12-13): START OVER FROM MAIN. An earlier attempt (PR #37, branch
task/35-ai-opponent-fighting) was closed unmerged after a stutter report. That branch is left untouched
(not deleted) and its work is NOT reused unless the client says so. Known lesson from it: keep per-tick
AI queries cheap (the old head-reach query cost 60-75 ms per tick).

## Roles run (in order)
- game-designer · opus · new combat mechanic (rule a)
- boxing-consultant · sonnet · label needs:boxing, AI punches/defence make real-boxing claims
- developer · sonnet · plan.md, then TDD (src/Core AI brain, thin game/ adapter)
- qa · sonnet · independent verification
- kb-keeper · haiku · src/ and game/ will change

## Roles skipped
- tech-artist · Milestone 1, no visual system (a landed CPU punch uses the existing contact visuals)

## Gates
G1 (route) · G2 (spec) · G3 (playtest, client-approval deployment) · G4 (client merges)

## Model overrides
- game-designer · opus · rule (a) · 2026-12-13

## Constraints
- Milestone 1. No external assets. Pure logic in src/Core (no Godot reference, xUnit tests), deterministic
  (seeded). game/ stays a thin adapter. Same move rules as the player.
- Files likely touched: src/Core (new AI brain), game/ (opponent controller), data/balance/, docs/specs/,
  tests/Core.Tests, docs/kb.
- Re-classify and re-ask G1 if the diff exceeds ~400 lines or more than 3 systems. The old attempt was
  about 3000 lines, so expect the designer to scope this into steps.

## G2 decision (2026-12-13)
Spec OK, defaults. C1 four PRs (1a, 1b, 2, 3), 1a first; C2 no marker (0.3 s tell only); C3 fixed seed;
C4 guard blocks all head punches and no body punches; C5 build X1 later as step 4 (recommended); C6 no
camera push on a CPU hit.
**Scope of THIS task/PR: step 1a only** (the opponent moves: bout, mirrored coordinates, seeded RNG,
ai-opponent.json, one range query per tick, walk-in/stalk, opponent adapter). Steps 1b, 2, 3 (and X1) are
separate follow-up PRs on the same issue #35, each with its own branch, G3 and G4; the Producer will
propose them after this one ships. Re-classify and re-ask G1 if the diff passes ~400 lines; if so, cut
AC10's smoke timing first, then AC14's 10000-draw test.

## G1 re-check (2026-12-13)
Step 1a diff is ~890 lines (over ~400). Client decision: ship as is (one PR). No re-split.
