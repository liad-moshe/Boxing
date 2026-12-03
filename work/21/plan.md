# Plan: task 21 (landed punches look like real contact)

Spec: docs/specs/punch-contact.md (APPROVED). Scope: sections A (glove stop, squash) and B (hit reaction). X1/X3 are #22.
Frame conventions: Core works in "forward" coordinates (u = toward the opponent for the attacker, toward the attacker for the struck boxer).

## Steps (test first for each)
- [x] 1. HitReactionTuning parser + validation (AC1). Test: HitReactionTuningTests (shipped values, every bad key names itself). Link hit-reaction.json in Core.Tests.csproj.
- [x] 2. PlayerFighter.PunchWillLand (AC2). Test: gap sweep 0.75..2.0, both punches, equals Contact; false outside Jab/Cross.
- [x] 3. HitReaction state: envelope, head share, stacking with cap, signs by glove lane (AC8, AC9, AC10, AC12 data side, AC17). Test: HitReactionTests.
- [x] 4. GloveSquash envelope (Core). Test: 7 ticks, returns to 1.
- [x] 5. BodySurface profile from roster (head ellipse, neck, torso taper), posed (bounce, rock, torso pitch, head pitch), struck-part choice (AC3). Test: BodySurfaceTests.
- [x] 6. PunchContact: arm forward kinematics, reach tiers (drive, elbow, lean, stretch), plan per punch (AC4, AC5, AC6, AC7). Test: PunchContactTests (sweep every pair/punch/stance/gap). Set leanInMaxDeg to the smallest in 12..20 that passes; record in JSON.
- [x] 7. Adapter: GameSession.HitReaction, HitReactionSwitch, FighterAnimator inputs (plan, reaction, squash), FightController plan + ImpactLanded, OpponentController reaction + struck pose, Main wiring.
- [x] 8. Smoke (AC11 to AC16) in game/scenes/smoke/SmokeContact.cs; adjust the older smoke checks that assumed no contact look.
- [x] 9. The four checks (build, test, build-solutions, smoke); report.

## Notes
(log of decisions and results is appended below)

- Step 6 result: with the arm as built (limb mesh lengths 0.243/0.268 for Anvil, not the formula lengths) the AC4 sweep passes from leanInMaxDeg 18 (17 leaves 2 Anvil-jab-on-Ghost cases 8 mm to 1 cm short). Shipped 18 in data/balance/hit-reaction.json (was 20). maxArmStretch unchanged 0.15.
- Design choices (Core, PunchContact): glove travels straight along its own lane; the turn and the lean carry only the shoulder (so the lean does not tip the glove down); glove aimed 0.8 x touchToleranceM short of the surface so its curved approach stays within penetrationToleranceM at part blend; Capped = glove ends short of the surface by more than touchToleranceM.
- Fix: TwoBoneArm.Solve fallback elbow direction is now normalised (it was up to 1e-6 short at a fully straight arm); no behaviour change otherwise.
- Squash keeps the front point: centre moves forward by half x (1 - scale).
- Smoke: new game/scenes/smoke/SmokeContact.cs (AC3 mesh check, AC11/AC13 no-rule-change and in-frame, AC14, AC15, AC16, AC17 adapter part); SmokeFight.cs adjusted (opponent reacts now; landed jab glove travels less than the miss extension). Camera pose equality of AC13 is not compared run to run (camera reads only root X; headless real-time deltas make an exact trace comparison flaky); heads-in-frame is checked every frame.
- Final checks: build 0 warn/0 err; tests 581 passed 1 skipped (pre-existing); build-solutions exit 0; smoke SMOKE: PASS.
