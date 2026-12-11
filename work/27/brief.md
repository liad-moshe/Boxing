# Task 27 (step 2 of 3): Hooks (keys U / I)
Issue: #27   Branch: task/27-hooks   Type: mechanic   Route: table (new combat mechanic), spec already approved

## Request
Client: "step #2 of issue #27". Issue #27 = more famous punches and combinations, faster pace, slip-then-punch fix.
Step 1 (pace, buffer, slip counter window, punch from guard, jab/cross combos, named-or-wait fix) shipped as PR #28 (merged).
This task is STEP 2 of the approved 3-step split in docs/specs/punch-variety-and-pace.md: lead hook (U) and rear hook (I) - AC20 to AC30 and Design H and Design R (hook parts). Step 3 (uppercuts, M / comma) is a later task.
Do not close issue #27 on merge: PR says "Part of #27 (step 2 of 3)".

## Roles run (in order)
- developer · sonnet · plan.md, TDD, src/Core + thin game/ adapters, project.godot input actions (fight_lead_hook U, fight_rear_hook I)
- qa · sonnet · independent verification (AC20 to AC30 + regression of step 1)
- kb-keeper · haiku · src/, game/ and project.godot change expected

## Roles skipped
- game-designer · spec and balance data for all three steps were approved at G2 on 2026-12-08 (leadHook/rearHook, visual.* hook keys, reaction.hook, combo entries 9 to 13 are already in data/balance). Escalate back to the designer only if the spec is ambiguous or the tuning order in the spec fails (BLOCKED).
- boxing-consultant · hook claims already reviewed and cited in the spec (review of 2026-12-08, sources S2, S3, S4, S8, S10). Re-run only on a new real-boxing claim.
- tech-artist · Milestone 1 (never routed)

## Gates
G1: not re-asked. The size trigger (step 2 = 6 systems, est. 350-450 prod lines) was raised in the spec (P1) and answered when the client approved the 3-PR split at G2; the split is the resolution. If the developer's diff exceeds ~450 prod lines, re-classify and re-ask G1.
G2: skipped (spec approved for all three steps).  G3 playtest  G4 merge.

## Model overrides
none (developer on sonnet; rule (b) opus does not apply: not a refactor, no new architecture ADR planned)

## Constraints
- Milestone 1; no external assets (all code-generated).
- In scope: moves.leadHook / rearHook (states LeadHook, RearHook, FighterInput.LeadHookPressed / RearHookPressed), generic "any punch" rules, hook plan and pose (bent arm cap, elbow hint, outward arc, torso turn), footwork mapping (lead-hand punches use jab block, rear-hand use cross block, full-scale yaw becomes 50 deg), reaction.hook and Contact text, camera push-in (crossM), controls hint step 2, cancelInto lists of jab, cross and slips (append hooks per C1), combo entries 9 to 13 go live, two new input actions U / I.
- Out of scope: uppercuts (step 3), any step-1 behaviour change, any damage/stamina.
- Named-or-wait (C7) is generic and must work for hooks unchanged.
- Files likely touched: data/balance/player-moves.json (cancelInto only), src/Core (move rules, PunchContact, PoseBlend, Footwork, HitReaction kind mapping), game/ (FightController, FighterAnimator, FightCameraRig mapping, HUD hint), project.godot [input], tests/Core.Tests, smoke scenes.
- Developer note from spec: update tests that assume only jab/cross where an AC says "any punch"; AC6 priority test extended with LeadHook, RearHook after Cross.
