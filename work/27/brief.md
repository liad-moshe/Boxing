# Task 27 (step 3 of 3): Uppercuts (keys M / comma)
Issue: #27   Branch: task/27-uppercuts   Type: mechanic   Route: table (new combat mechanic), spec already approved

## Request
Client: "step 3 issue #27". Issue #27 = more famous punches and combinations, faster pace, slip-then-punch fix.
Step 1 (pace, buffer, slip counter window, punch from guard, jab/cross combos, named-or-wait) shipped as PR #28 (merged).
Step 2 (lead and rear hooks U / I) shipped as PR #29 (merged).
This task is STEP 3 of the approved 3-step split in docs/specs/punch-variety-and-pace.md: lead uppercut (M) and rear uppercut (comma) - AC31 to AC39, Design U and Design R (uppercut parts), playtest checklist item 5.
This is the last step: the PR may say "Closes #27" (steps 1 and 2 are merged).

## Roles run (in order)
- developer · sonnet · plan.md, TDD, src/Core + thin game/ adapters, project.godot input actions (fight_lead_uppercut M, fight_rear_uppercut Comma), reuse of everything step 2 built
- qa · sonnet · independent verification (AC31 to AC39 + regression of steps 1 and 2)
- kb-keeper · haiku · src/, game/ and project.godot change expected

## Roles skipped
- game-designer · spec and balance data for all three steps were approved at G2 on 2026-12-08 (leadUppercut/rearUppercut moves, visual.* uppercut keys, reaction.uppercut, aim.uppercutHeadHeightShare, combo entries 14 and 15 are already in data/balance). Escalate back to the designer only if the spec is ambiguous or the tuning order fails (BLOCKED).
- boxing-consultant · uppercut claims already reviewed and cited in the spec (review of 2026-12-08, sources S2, S3, S8). Re-run only on a new real-boxing claim.
- tech-artist · Milestone 1 (never routed)

## Gates
G1: not re-asked (the 3-PR split was the resolution of the size trigger; step 3 is estimated 150 to 220 prod lines). If the developer's diff exceeds ~400 lines or touches more than 3 systems, re-classify and re-ask G1.
G2: skipped (spec approved for all three steps).  G3 playtest  G4 merge.

## Model overrides
none (developer on sonnet; rule (b) opus does not apply: not a refactor, no new architecture ADR planned)

## Constraints
- Milestone 1; no external assets (all code-generated).
- In scope: states LeadUppercut and RearUppercut, FighterInput.LeadUppercutPressed / RearUppercutPressed, generic "any punch" rules extended to the two new punches, uppercut plan and pose (bent-arm cap, elbow hint below the glove, vertical dip-and-rise path, chin aim via aim.uppercutHeadHeightShare, legal-floor clamp), footwork mapping (lead-hand uppercut uses the jab block, rear-hand the cross block, full-scale yaw rule), reaction.uppercut mapping and Contact text, camera push-in (crossM), controls hint step 3, cancelInto lists (data already lists the uppercuts; check against the C1 matrix), combo entries 14 and 15 go live, two new input actions M / Comma, AC6 priority test extended with LeadUppercut and RearUppercut after RearHook.
- Possible tuning (spec Boxing notes): lead uppercut reachM 0.90 may be lowered inside 0.82 to 0.95 so the reach order straights > hooks > uppercuts holds (lead hook is 0.85). Record the decision in the plan.
- Out of scope: overhand (E1), any step-1/2 behaviour change, any damage/stamina, new combos.
- Named-or-wait (C7) is generic and must work for uppercuts unchanged; AC36: comma (head) then U does not cancel.
- CI smoke must stay inside the 300 s timeout (step 2 needed a fix: 12844 physics frames, 215 s). Do not grow the smoke past about 240 s; if new smoke checks need frames, reuse existing sweeps or trim elsewhere without losing AC coverage. .github/** is protected.
- Files likely touched: data/balance/player-moves.json (cancelInto/reach only if needed), src/Core (move rules, PunchContact, PoseBlend, Footwork, HitReaction kind mapping), game/ (FightController, FighterAnimator, FightCameraRig mapping, HUD hint), project.godot [input], tests/Core.Tests, smoke scenes.
- Developer note: update tests that assume only jab/cross/hooks where an AC says "any punch" (and every Contact kind switch); the elbow rule is the HINT rule (step 2 clarification), solved elbow height printed not asserted.
