# Task 35: AI opponent step 3 - the opponent defends
Issue: #35   Branch: task/35-ai-opponent-defends   Type: mechanic   Route: table, trimmed (spec already approved)

## Request
Issue #35 "Add basic AI opponent fighting", **step 3** of 4 (step 1a PR #40, step 1b PR #41, step 2 PR #43, all merged).
Step 3 = "The opponent defends": the brain reads each player punch once and sometimes guards or slips (forgiving chances), and sometimes counters after a slip.
Spec: docs/specs/ai-opponent.md (APPROVED at G2, 2026-12-13, one approval for all steps). Part D (D1 to D4), acceptance criteria AC26 to AC30, playtest checklist.
Client decisions already answered in the spec (C1 to C6): four PRs, no tell marker, fixed seed, guard blocks head punches and no body punches, X1 as step 4, no camera push on a CPU hit.

## Roles run (in order)
- developer · sonnet · plan.md first, then TDD. Core: brain defence (read, guard, slip side, counter, cooldown) in AiBrain using the tuning already parsed in AiTuning (defence block exists in data/balance/ai-opponent.json). Adapter: only what is needed so the CPU's Blocked/Slipped outcomes show `Blocked: <punch>` / `Slipped: <punch>` and the existing guard and slip poses play. Systems: Core AI, bout wiring, opponent adapter (within 3).
- qa · sonnet · independent acceptance tests AC26-AC30, full build/test/headless smoke, Godot-3 drift scan, playtest checklist.
- kb-keeper · haiku · src/ and game/ change, so docs/kb is updated (skip only if git diff shows no src/, game/ or project.godot change).

## Roles skipped
- game-designer · step 3 is complete and approved at G2 (Part D, AC26-AC30). Re-run only on ESCALATE (spec ambiguity).
- boxing-consultant · label needs:boxing is satisfied: whole spec reviewed 2026-12-13 (B1-B7, abstractions marked incl. the fixed 2-tick read; docs/boxing/defence-and-distance.md). Re-run only if the developer finds a new real-boxing claim.
- tech-artist · Milestone 1, no visual system (existing guard and slip poses only).

## Gates
G1: not asked. No designer or tech-artist in the route and the class is not ambiguous (approved spec, step 3 named in it). G1 comes back if the diff passes ~400 lines or touches more than 3 systems.
G2: already approved for the whole feature (2026-12-13), not repeated.
G3: client playtest and approve `client-approval`. G4: client merges.

## Model overrides
none

## Constraints
- Milestone 1. No external assets. No new key or input action. No change to move timings, reach, cancels, buffer or any existing data file (tuning values in ai-opponent.json may be used as shipped; change them only if a spec AC cannot hold, and report it).
- AC3 stays: same seed + same player script gives identical CPU input, brain state and defences (determinism).
- AC26: exactly one draw on tick S + reactDelayFrames per eligible player punch (D1 eligibility); none otherwise. AC27 to AC29: tick margins, hold frames, counter via slip-counter rule, cooldown, forgiving shares. AC30 smoke or playtest: existing poses, correct glove for the counter.
- AC18 and step 1b rules unchanged (a landed player punch on the CPU in Approach/Stalk/Tell -> Recover; in Defend/Attack/Recover changes nothing).
- P1 still holds: no head-reach query or geometry in the brain/bout tick (one range query per tick).
- Existing smoke sections that assume a CPU that never defends must keep passing (use the AI-off or a scripted-defence-off hook where needed); keep smoke additions small (CI limit; smoke now runs at fixed 60 fps).
- Files likely touched: src/Core (AiBrain, Bout), game/scripts (opponent adapter, FightController), game/scenes/smoke/*, tests/Core.Tests, docs/kb (kb-keeper).
- Size: spec estimate 100 to 150 production / 150 to 200 test lines. If the diff is far above ~400 lines, report it: the Producer re-asks G1.

## Size note (2026-12-15)
Developer reported a raw diff of about 830 lines (production about 150 in AiBrain/AiTuning, tests about 590 in one new file, smoke about 85). Systems touched: Core AI + smoke (2, within 3). Not re-asked at G1, same as step 2 (PR #43); flagged under Risks in the PR briefing.
