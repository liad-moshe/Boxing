# Task 35: AI opponent step 2 - defence rules (both boxers)
Issue: #35   Branch: task/35-ai-opponent-defence   Type: mechanic   Route: table, trimmed (spec already approved)

## Request
Issue #35 "Add basic AI opponent fighting", **step 2** of 4 (step 1a shipped as PR #40, step 1b as PR #41, both merged).
Step 2 = "Defence rules (both boxers)": hit outcome decided in the bout tick (Part H). A held guard blocks head punches, a slip's Active window evades jab/cross to the head, everything else lands. Texts `You blocked: <punch>` / `You slipped: <punch>` (HitTakenLabel, player defending a CPU punch) and `Blocked: <punch>` / `Slipped: <punch>` (player's Contact label, CPU defending; reachable only from step 3 or a scripted test brain). Makes the player's existing guard (S) and slips (Q/E) work against the CPU.
Spec: docs/specs/ai-opponent.md (APPROVED at G2, 2026-12-13, one approval for all steps). Step 2 acceptance criteria: AC23, AC24, AC25. Playtest checklist item 4.
Client decisions already answered in the spec (C1 to C6): four PRs, no tell marker, fixed seed, guard blocks head punches and no body punches, X1 as step 4, no camera push on a CPU hit.

## Roles run (in order)
- developer · sonnet · plan.md first, then TDD. Core: hit outcome type + table in Bout (Part H, B3 step 5, defender state after both fighters ticked). Adapters: only text and reaction on a Landed hit (player adapter labels, no reaction/squash/push-in on Blocked/Slipped). Systems: Core rules, both adapters (within 3).
- qa · sonnet · independent acceptance tests AC23-AC25, full build/test/headless smoke, Godot-3 drift scan, playtest checklist item 4.
- kb-keeper · haiku · src/ and game/ change, so docs/kb is updated (unless the diff is Core-only: then re-check with git diff).

## Roles skipped
- game-designer · spec for step 2 is complete and approved at G2 (AC23-AC25, Part H, checklist item 4). Re-run only on ESCALATE (spec ambiguity).
- boxing-consultant · label needs:boxing is satisfied: whole spec reviewed 2026-12-13 (B1-B7 claims on guard, slip; docs/boxing/defence-and-distance.md; abstractions already marked). Re-run only if the developer finds a new real-boxing claim.
- tech-artist · Milestone 1, no visual system (existing poses and labels only).

## Gates
G1: not asked. No designer or tech-artist in the route and the class is not ambiguous (approved spec, step 2 named in it). G1 comes back if the diff passes ~400 lines or touches more than 3 systems.
G2: already approved for the whole feature (2026-12-13), not repeated.
G3: client playtest and approve `client-approval`. G4: client merges.

## Model overrides
none

## Constraints
- Milestone 1. No external assets (code-only visuals). No new key or input action. No change to move timings, reach, cancels, buffer or any existing data file.
- Part H effects: only Landed gives the struck boxer's hit reaction, glove squash, camera push-in (player punches only), `Contact:` / `Hit by CPU:` text and counts as "a player punch landed on the CPU" for A3/A5 (brain Recover). Blocked and Slipped give only their text.
- AC25: with a CPU that never guards or slips, every player Contact is Landed and behaviour is identical to step 1b (existing tests and smoke unchanged).
- P1 still holds: no head-reach query or geometry in the brain/bout tick (one range query per tick).
- Known limitation (spec): a blocked punch's glove still travels to the face.
- The CPU brain does not guard or slip until step 3; AC24's "CPU guards" case uses a scripted test brain/test hook in tests.
- Files likely touched: src/Core (Bout, a new hit-outcome type), game/scripts/FightController.cs + the player/opponent adapters (labels, reaction gating), game/scenes/smoke/*, tests/Core.Tests, docs/kb (kb-keeper).
- Size: spec estimate 80 to 120 production / 120 to 160 test lines. If the diff is far above ~400 lines, report it: the Producer re-asks G1.
- CI note: headless smoke took close to the 300 s CI limit before; keep smoke additions small and report wall-clock. (Branch chore/smoke-fixed-fps, commit 815a1ec, makes the smoke run at a fixed 60 fps; it is local and not on main. It touches protected paths, so the client decides about it. Do not rely on it.)
