# Task 35: AI opponent step 4 - the opponent's glove stops on you (extra X1)
Issue: #35   Branch: task/35-ai-opponent-glove-stop   Type: mechanic   Route: table, trimmed (designer for the addendum only)

## Request
Issue #35 "Add basic AI opponent fighting", **step 4 of 4** (steps 1a #40, 1b #41, 2 #43, 3 #44 all merged).
Step 4 = extra X1 from docs/specs/ai-opponent.md: the CPU's landing glove stops on the player's head or body instead of sinking into it when the player stands close, and the CPU's Head punches use a head-reach table built once per ring (at most one HeadReachLimit per CPU punch kind at setup, never in a tick).
Client decision C5 (2026-12-13): yes, build X1 as step 4 after step 3. The spec says step 4 needs "its own addendum" (acceptance criteria), which does not exist yet.

## Roles run (in order)
- game-designer · sonnet · write the step 4 addendum in docs/specs/ai-opponent.md: ACs (continue numbering after AC30), the re-plan-each-tick rule, a playtest checklist. Not a new mechanic, so no opus.
- developer · sonnet · plan.md first, then TDD (Core: CPU head-reach table, glove plan for the CPU arm; adapter: opponent arm solve).
- qa · sonnet · independent acceptance tests, full build/test/headless smoke, Godot-3 drift scan, playtest checklist.
- kb-keeper · haiku · src/ and game/ change, so docs/kb is updated.

## Roles skipped
- boxing-consultant · label needs:boxing already satisfied by the 2026-12-13 whole-spec review; X1 is the same head-reach rule the player already has (#21/#24, reviewed). Re-run on ESCALATE if the designer or developer makes a new real-boxing claim.
- tech-artist · Milestone 1, no new visual system (reuses the player's arm plan).

## Gates
G1: asked (designer in the route). G2: asked for the step 4 addendum only (rest of the spec stays approved). G3: client playtest and approve `client-approval`. G4: client merges.

## Model overrides
none

## Constraints
- Milestone 1. No external assets. No new key or input action. No change to existing move timings, reach, cancels or data files except what X1 needs.
- P1 relaxed only as X1 states: head-reach table built once per ring at setup, never in a tick (one range query per tick still holds).
- Existing smoke sections that assume a still or non-planned CPU glove must keep passing; keep smoke additions small (CI limit; smoke runs at fixed 60 fps).
- Files likely touched: docs/specs/ai-opponent.md, src/Core (CPU head reach / arm plan), game/scripts (opponent adapter), game/scenes/smoke/*, tests/Core.Tests, docs/kb.
- Size: spec estimate about 100 to 150 production lines. If the diff passes ~400 lines or touches more than 3 systems, re-ask G1.
