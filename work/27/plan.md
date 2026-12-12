# Task 27, step 3 of 3: uppercuts (M lead, comma rear)  (developer plan)

Spec: docs/specs/punch-variety-and-pace.md (Design U, Design R, AC31 to AC39, Tuning order, step 2 clarification). Reuses everything step 2 built.
Each item: tests first (xUnit on the shipped data), then code, then `dotnet test tests/Core.Tests` green.

Decisions (recorded up front)
- Reach order (spec Boxing notes): lead hook is 0.85, so `moves.leadUppercut.reachM` 0.90 is lowered inside its 0.82 to 0.95 range to 0.82 only if the
  reach-order test (straights > hooks > uppercuts per hand) needs it; the data comment is updated if so. Rear: rear hook 0.96 > rear uppercut 0.95 already.
- The uppercut reuses `HookStyle` (bent-arm cap, elbow hint) with an optional `UppercutShape` (dip share, dip depth, legal floor, plan height); `PoseBlend.HookTurnDeg`
  also carries the uppercut torso turn (renaming it would touch every step-2 test for no gain).
- "Aim height" of Design U = the plan's glove height (`PunchPlan.GloveHeightM`, new, settled by the plan); the vertical path is solved so the glove centre
  follows it exactly (small fixed-point loop on the wrist height).

Items
- [ ] 1. Data and types: `FighterState.LeadUppercut/RearUppercut`, `ContactKind`, `MoveSet` (moves, visual keys uppercutDipH/uppercutDipShare/turns with ranges,
      full-scale yaw ranges), cancelInto lists (C1 matrix: jab += rearUppercut, cross += leadUppercut, slips += both), `HitReactionTuning` (`reaction.uppercut`,
      `aim.uppercutHeadHeightShare`). Tests: UppercutDataTests (AC31) + the C1 matrix test updated to all six punches.
- [ ] 2. Move rules: `FighterInput.LeadUppercutPressed/RearUppercutPressed`, priority after RearHook, ContactOf, PunchSide, Sim.Press. Tests (AC32, AC6 extended,
      named-or-wait pairs over six punches, AC36 combos, BodyHeld invariance): UppercutRulesTests + the HookRulesTests arrays extended.
- [ ] 3. Geometry: `UppercutShape` / `UppercutPath` (G(b), dip height with the legal floor), `PunchPlan.GloveHeightM`, head aim via `aim.uppercutHeadHeightShare`,
      uppercut elbow hint (`PunchPose.Hint`), path loop in `PunchContact.Pose`. Tests (AC33, AC34): UppercutGeometryTests (every pair, both uppercuts, stances,
      targets, gaps; prints solved-elbow height and the smallest legal-floor margin per pair).
- [ ] 4. Pose blend turn, footwork full-scale yaw, reaction mapping, camera push-in, Contact text. Tests (AC35, camera, banner): UppercutFootworkReactionTests.
- [ ] 5. Adapters: InputActions, project.godot (M, comma), FightController (input, hint text step 3, style per tick), FighterAnimator (uppercut miss path),
      Smoke (CheckInputMap, hint text, landed-punch sweep reuse, uppercut section AC38/AC39 with cheap frames). AC37 to AC39, AC6/AC16 extensions.
- [ ] 6. Full checks: build -warnaserror, tests, build-solutions, headless smoke (frames and seconds reported), line counts.
