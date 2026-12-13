# Task 35: AI opponent step 1b - the opponent attacks
Issue: #35   Branch: task/35-ai-opponent-attacks   Type: mechanic   Route: table, trimmed (spec already approved)

## Request
Issue #35 "Add basic AI opponent fighting", **step 1b** of 4 (step 1a shipped as PR #40, merged).
Step 1b = "The opponent attacks": think, tell, attack (jab, cross, One-Two, body jab, body jab then cross), recover and back off, cooldown. A landed CPU punch makes the player's boxer react and shows `Hit by CPU: <punch>`.
Spec: docs/specs/ai-opponent.md (APPROVED at G2, 2026-12-13, one approval for all steps). Step 1b acceptance criteria: AC13 to AC22 (plus AC3 "from 1b includes the plans chosen"). Playtest checklist items 2 and 3.
Client decisions already answered in the spec (C1 to C6): four PRs, no tell marker, fixed seed, guard blocks head only, X1 as step 4, no camera push on a CPU hit.

## Roles run (in order)
- developer · sonnet · implement step 1b test first (plan.md first). Core AI (Tell/Attack/Recover, plans, cooldown), opponent adapter (CPU punches, glove per stance), player adapter (hit reaction + HitTakenLabel). 3 systems, within the spec's limit.
- qa · sonnet · independent acceptance tests AC13-AC22, full build/test/headless smoke, Godot-3 drift scan, playtest checklist.
- kb-keeper · haiku · src/ and game/ change, so docs/kb is updated.

## Roles skipped
- game-designer · spec for step 1b is complete and approved at G2 (AC13-AC22, balance values, checklist). Re-run only on ESCALATE (spec ambiguity).
- boxing-consultant · label needs:boxing is satisfied: the whole spec was reviewed on 2026-12-13 (B1-B7, docs/boxing/defence-and-distance.md). Re-run only if the developer finds a new real-boxing claim.
- tech-artist · Milestone 1, no visual system (poses and labels already exist).

## Gates
G1: not asked. The route has no designer or tech-artist and the class is not ambiguous (approved spec, step 1b named in it). G1 comes back if the diff passes ~400 lines or touches more than 3 systems.
G2: already approved for the whole feature (2026-12-13), not repeated.
G3: client playtest and approve `client-approval`. G4: client merges.

## Model overrides
none

## Constraints
- Milestone 1. No external assets (code-only visuals). No new key or input action.
- Files likely touched: src/Core (AiBrain, AiTuning, Bout), data/balance/ai-opponent.json (read-only unless a spec bug), game/scripts/OpponentController.cs, FightController.cs / player boxer adapter, a HitTakenLabel in the HUD, game/scenes/smoke/*, tests/Core.Tests.
- Carry-overs from PR #40 (Risks): (1) nothing automated measures per-tick time with the AI on; AC22 says AC10's smoke tick-time and call-count checks must hold, so restore it if it fits (the spec allows cutting it first if the diff runs over ~400 lines). (2) The headless smoke took about 228 s of the 300 s CI limit; step 1b adds more, so report the smoke wall-clock and keep additions small. (3) `engageGapM` lower bound 0.85 is not enforced by the parser; harmless.
- Size: spec estimate 150 to 200 production / 150 to 220 test lines. If the diff is far above ~400 lines, report it: the Producer re-asks G1.
