# Plan: task 21 (landed punches look like real contact)

Spec: docs/specs/punch-contact.md (APPROVED). Scope: sections A (glove stop, squash) and B (hit reaction). X1/X3 are #22.
Frame conventions: Core works in "forward" coordinates (u = toward the opponent for the attacker, toward the attacker for the struck boxer).

## Steps (test first for each)
- [ ] 1. HitReactionTuning parser + validation (AC1). Test: HitReactionTuningTests (shipped values, every bad key names itself). Link hit-reaction.json in Core.Tests.csproj.
- [ ] 2. PlayerFighter.PunchWillLand (AC2). Test: gap sweep 0.75..2.0, both punches, equals Contact; false outside Jab/Cross.
- [ ] 3. HitReaction state: envelope, head share, stacking with cap, signs by glove lane (AC8, AC9, AC10, AC12 data side, AC17). Test: HitReactionTests.
- [ ] 4. GloveSquash envelope (Core). Test: 7 ticks, returns to 1.
- [ ] 5. BodySurface profile from roster (head ellipse, neck, torso taper), posed (bounce, rock, torso pitch, head pitch), struck-part choice (AC3). Test: BodySurfaceTests.
- [ ] 6. PunchContact: arm forward kinematics, reach tiers (drive, elbow, lean, stretch), plan per punch (AC4, AC5, AC6, AC7). Test: PunchContactTests (sweep every pair/punch/stance/gap). Set leanInMaxDeg to the smallest in 12..20 that passes; record in JSON.
- [ ] 7. Adapter: GameSession.HitReaction, HitReactionSwitch, FighterAnimator inputs (plan, reaction, squash), FightController plan + ImpactLanded, OpponentController reaction + struck pose, Main wiring.
- [ ] 8. Smoke (AC11 to AC16) in game/scenes/smoke/SmokeContact.cs; adjust the older smoke checks that assumed no contact look.
- [ ] 9. The four checks (build, test, build-solutions, smoke); report.

## Notes
(log of decisions and results is appended below)
