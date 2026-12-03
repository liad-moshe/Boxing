
## Playtest fix (PR #23, combos stack; AC18)
- [x] Pinned shipped values in HitReactionTuningTests: Jab (12, 4.5, 4, 0.012, 4, 2, 26), Cross (20, 8, 8, 0.025, 6, 6, 44) (match the JSON).
- [x] AC18 tests in HitReactionTests (HitReaction only): gaps 11..20 after a jab and 24..42 after a cross derived from player-moves.json, every channel >= 20 % of peak, both glove sides; lone jab ends within 36 ticks, lone cross within 60.
- [x] Four checks: build 0 warn/0 err; tests 595 passed, 1 skipped (pre-existing), 0 failed; build-solutions exit 0; smoke SMOKE: PASS (8055 frames). AC7 test, the maxHeadDisplacementM ceiling test and the smoke all pass with the new numbers; no cap or spec change needed.
