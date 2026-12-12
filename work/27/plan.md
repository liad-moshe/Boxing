# Task 27, step 3 of 3: uppercuts (M lead, comma rear)  (developer plan)

Spec: docs/specs/punch-variety-and-pace.md (Design U, Design R, AC31 to AC39, Tuning order, step 2 clarification). Reuses everything step 2 built.
Each item: tests first (xUnit on the shipped data), then code, then `dotnet test tests/Core.Tests` green.

Decisions (recorded up front)
- Reach order (spec Boxing notes): lead hook is 0.85, so `moves.leadUppercut.reachM` was lowered 0.90 -> 0.84 (inside its 0.82 to 0.95 range; data comment updated), so the
  reach-order test (straights > hooks > uppercuts per hand) needs it; the data comment is updated if so. Rear: rear hook 0.96 > rear uppercut 0.95 already.
- The uppercut reuses `HookStyle` (bent-arm cap, elbow hint) with an optional `UppercutShape` (dip share, dip depth, legal floor, plan height); `PoseBlend.HookTurnDeg`
  also carries the uppercut torso turn (renaming it would touch every step-2 test for no gain).
- "Aim height" of Design U = the plan's glove height (`PunchPlan.GloveHeightM`, new, settled by the plan); the vertical path is solved so the glove centre
  follows it exactly (small fixed-point loop on the wrist height).

Items
- [x] 1. Data and types: `FighterState.LeadUppercut/RearUppercut`, `ContactKind`, `MoveSet` (moves, visual keys uppercutDipH/uppercutDipShare/turns with ranges,
      full-scale yaw ranges), cancelInto lists (C1 matrix: jab += rearUppercut, cross += leadUppercut, slips += both), `HitReactionTuning` (`reaction.uppercut`,
      `aim.uppercutHeadHeightShare`). Tests: UppercutDataTests (AC31) + the C1 matrix test updated to all six punches.
- [x] 2. Move rules: `FighterInput.LeadUppercutPressed/RearUppercutPressed`, priority after RearHook, ContactOf, PunchSide, Sim.Press. Tests (AC32, AC6 extended,
      named-or-wait pairs over six punches, AC36 combos, BodyHeld invariance): UppercutRulesTests + the HookRulesTests arrays extended.
- [x] 3. Geometry: `UppercutShape` / `UppercutPath` (G(b), dip height with the legal floor), `PunchPlan.GloveHeightM`, head aim via `aim.uppercutHeadHeightShare`,
      uppercut elbow hint (`PunchPose.Hint`), path loop in `PunchContact.Pose`. Tests (AC33, AC34): UppercutGeometryTests (every pair, both uppercuts, stances,
      targets, gaps; prints solved-elbow height and the smallest legal-floor margin per pair).
- [x] 4. Pose blend turn, footwork full-scale yaw, reaction mapping, camera push-in, Contact text. Tests (AC35, camera, banner): UppercutFootworkReactionTests.
- [x] 5. Adapters: InputActions, project.godot (M, comma), FightController (input, hint text step 3, style per tick), FighterAnimator (uppercut miss path),
      Smoke (CheckInputMap, hint text, landed-punch sweep reuse, uppercut section AC38/AC39 with cheap frames). AC37 to AC39, AC6/AC16 extensions.
- [x] 6. Full checks: build -warnaserror, tests, build-solutions, headless smoke (frames and seconds reported), line counts.

Notes from the work
- Head uppercut aim (chin) is blocked by the neck at some pairs: the plan slide for a head uppercut goes UP toward the straights' head aim (never down into the neck). Head reach limits then equal the reach for every pair except anvil->ghost (0.83 / 0.90). No tuning-order step needed.
- Smallest legal-floor margin (body uppercut, static struck): anvil->anvil 1.77 cm, anvil->ghost 5.41 cm, ghost->anvil 0.05 cm, ghost->ghost 2.05 cm. Highest solved elbow over the glove centre (printed, not asserted): head -13.8 cm (always below), body +22.0 cm.
- Smoke budget: hooks and uppercuts run ONE gap per landed pass (far for orthodox-head and southpaw-body, close for the others) so the sweep keeps 8 runs per pass; the held-key and out-of-range checks of the hooks section also cover M and comma.
- Final: build 0 warnings 0 errors; tests 1208 passed 1 skipped; build-solutions ok; smoke PASS 13325 physics frames, 222 s locally (baseline 12845 frames, 214 s).
