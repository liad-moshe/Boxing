# Plan: task 24, head and body punches (developer)

Spec: docs/specs/head-body-punches.md (G2 approved: hold L = body, default head; no E1, no E2 to E4).
Each item: test first (xUnit in tests/Core.Tests unless it says smoke), then code, then `dotnet test tests/Core.Tests` green.

- [x] 1. Data: `aim` block parsed into `AimTuning` (HitReactionTuning.Aim), strict validation naming the key. Test: HeadBodyAimDataTests (AC1)
- [x] 2. `PunchTarget` enum, `FighterInput.BodyHeld` (optional, default false), `PlayerFighter.Target` latched on punch start incl. cancels. Test: HeadBodyTargetTests (AC2, AC3)
- [x] 3. Target changes no rule: scripted random sequences with and without BodyHeld give identical state per tick. Test: HeadBodyTargetTests (AC4)
- [x] 4. `BodySurface.Span` (posed part height span) + `PunchContact.AimHeight`. Test: BodySurfaceTests / HeadBodyPunchTests (AC6 inputs)
- [ ] 5. (PARTLY: AC5, AC6, AC8 pass; AC7 BLOCKED, tests skipped, see dev-report) `PunchContact.Plan` takes the target: part = target part, vertical aim offset (`PunchPlan.AimDyM`, scaled by blend like travel), fallback slide inside the span, never downward for Body. Update the existing PunchContact tests (geometry-chosen part tests replaced). Tests: HeadBodyPunchTests (AC5, AC6 incl. legal-height margin printout per pair, AC7 incl. worst-shortfall printout per pair, AC8)
- [x] 6. Miss pose helper `PunchContact.MissLiftM` (vertical offset toward aim, clamped by `aim.missMaxOffsetH` x attacker H). Test: HeadBodyPunchTests (AC9)
- [x] 7. Reaction follows the target: impact part is Head/Torso from the plan, peaks as punch-contact AC8/AC17, stacking head+body. Test: HeadBodyReactionTests (AC10)
- [x] 8. Adapter: `fight_body` in project.godot (L, physical), `InputActions.FightBody`, FightController reads it, passes target to plan and miss lift, `AimLabel` HUD, hint text; FighterAnimator applies plan.AimDyM and miss lift. Smoke: `Smoke.CheckInputMap` (AC11)
- [ ] 9. (PARTLY: AC11, AC12, AC13 part/span/touch for both targets, AC15 head higher than body and look-off equality done; AC13 pitch ratio, AC14, AC16 not written) Smoke (AC12 label/hint/L alone; AC13 both targets at both gaps, glove touches target part, reaction share; AC14 L-never vs L-always tick compare; AC15 miss higher/lower and switch off equal; AC16 mixed one-two). SmokeContact/SmokeFight updated for the new part rule.
- [ ] 10. Full checks: build -warnaserror, tests, build-solutions, smoke; write work/24/dev-report.md (margin and shortfall printouts, diff size)
