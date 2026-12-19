# Design notes, task 48

## Playtest fix (PR #49, item 1: Tired and Exhausted punches feel the same as fresh)

Values (data/balance/fight-feel.json, stamina block): `tiredStartupExtraFrames` 1 -> 3, `exhaustedStartupExtraFrames` 2 -> 6.
Parser ranges (StaminaTuning.cs and the `_comment`) already allow this (0 to 4, and tired to 6), so no code change. 6 is the
ceiling for exhausted: a bigger value later needs a parser change (developer).

1 tick = 16.7 ms. Startup in ticks (ms), Fresh / Tired / Exhausted:
| Punch | Old (1 / 2) | New (3 / 6) | Tired | Exhausted |
|---|---|---|---|---|
| Jab 5 | 5 / 6 / 7 (83 / 100 / 117) | 5 / 8 / 11 (83 / 133 / 183) | +50 ms, +60% (was +20%) | +100 ms, +120% (was +40%) |
| Cross, lead hook, lead uppercut 7 | 7 / 8 / 9 | 7 / 10 / 13 (117 / 167 / 217) | +43% (was +14%) | +86% (was +29%) |
| Rear hook, rear uppercut 8 (slowest) | 8 / 9 / 10 | 8 / 11 / 14 (133 / 183 / 233) | +38% (was +13%) | +75% (was +25%) |
Whole punch (Startup + Active + Recovery): jab 14 -> 17 / 20 ticks (233 ms -> 283 / 333); rear hook 24 -> 27 / 30 (400 -> 450 / 500 ms).

Reasoning
- The client could not feel +17 ms (Tired) or +33 ms (Exhausted). Rule of thumb used: a tier must add at least about 50 ms
  to be seen, and the two tiers must be clearly apart. 3 and 6 give +50 and +100 ms, a clean 1 : 2 step, so Tired reads as
  "a bit sluggish" and Exhausted as "the jab takes twice as long to land".
- Forgiving (docs/vision.md): only Startup grows. The press is never refused or delayed, Active, Recovery, slips and guard
  are untouched, so a spent boxer can still defend at full speed. The slowest punch at Exhausted starts hitting after 233 ms,
  still shorter than half a second, and the CPU pays the same penalty.
- Alternatives considered: 2 / 4 (+33 / +67 ms; Tired no better than the old Exhausted, which was already too subtle),
  3 / 5 (+50 / +83 ms, keeps one tick of headroom; the tier gap is only 33 ms), 4 / 6 (Tired +67 ms, the Tired tier would
  almost equal Exhausted in feel at the top end). 3 / 6 chosen. If the client still wants more, the next step is a parser
  range change for exhausted (developer), not a data-only change.
- No boxing claim is added. The spec's R5 now carries a GAMEPLAY ABSTRACTION line and still says no source measured a fatigue
  effect on punch speed [S23][S24]; no tip or HUD text may say tired boxers punch slower.

Check of AC-F1-4 (masher and paced scripts), by hand, QA must run them
- Masher (jab pressed every tick, named-or-wait): a Fresh cycle is two jabs per about 30 ticks (flow jab, then reset 10).
  Tired about 36 ticks, Exhausted about 42. Cost 4 per jab, so 8 per cycle. Gap between the last cost of a cycle and the next
  cost is under `regenDelayFrames` (30) in every condition (23, 26, 29), so there is still no regen while mashing. Tired is
  reached after about 4 s (about 8 cycles, Fresh timing unchanged by this fix) and Exhausted after about 6 s, inside the
  8 s and 12 s limits. The spent masher spends stamina a little slower per second (longer cycle), which is acceptable.
  Margin of the Exhausted gap: 29 against 30, close to the regen delay, but the band is not sensitive to it (a few regen
  ticks at 10 per second change nothing within the limits).
- Paced scripts (one jab every 90 ticks; jab and cross every 180 ticks): both stay Fresh, so the extra Startup never applies.
  Unaffected.
- "A press at 0 still starts" test (AC33.5 / the Exhausted masher count `starts > 10` in 600 ticks): Exhausted cycle about 42
  ticks for 2 jabs gives about 28 starts. Still above 10.

AC-F1-3 (smooth pose) with a longer Startup, from reading the code and the test
- PoseBlend.Amount in Startup is `PhaseFrame / StartupFrames` (linear, reaches 1 on the last Startup tick), so a longer
  Startup only makes each step smaller (1/8, 1/11 for the jab against 1/5): ranges stay 0..1 and no step exceeds the normal
  largest step. The hook arc 4b(1-b) steps are about 4/S, also smaller with a longer S; the test already allows the arc's
  exact peak of 1 at b = 1/2 (a 14-tick Startup samples it, like an 8-tick one). Active and Recovery amounts do not depend on the extra
  frames, so the Recovery step (1/(R+1)) is unchanged. A larger value (up to the parser maximum 6) cannot break the test
  assumptions. The test reads the values from data.
- Visual side effect to check in the playtest: at 11 and 14 ticks the glove travels the same distance over twice as many
  ticks, so the wind-up looks slow (that is the intended cue). The tech-artist role starts in M2.

Tests and docs that mention the old numbers
- No test hard-codes 1 or 2 for the extra frames: StaminaFighterTests, StaminaBoutTests, StaminaTests and StaminaTuningTests
  read `T.TiredStartupExtraFrames` / `T.ExhaustedStartupExtraFrames` from the parsed file. StaminaBoutTests
  AnExhaustedCpuPress... runs 40 ticks and needs 11 Startup ticks: fits. StaminaTuningTests only uses the out-of-range
  probes 5, 1.5, 7 (still out of range) and `TiredStartupExtraFrames - 1` for the cross-key rule (now 2, still below 3; fine).
- QA should re-run the whole Core suite, notably StaminaFighterTests, StaminaFeelTests (AC-F1-3 and AC-F1-4), StaminaBoutTests,
  StaminaTuningTests and the 10800-tick bout tests that run with stamina on (a longer Exhausted Startup changes their traces
  but the asserts compare player and CPU or two runs, not literal numbers), then the smoke scene.
- Prose elsewhere that does not quote the numbers and needs no change: docs/specs/fight-feel-architecture.md (names the keys
  only), docs/boxing/bout-structure.md, docs/kb/feature-map.md (it names the keys only, no numbers, so kb-keeper can stay skipped).

Out of scope here
- Item 2 (tired guard and slips): issue #50. The approved spec still says slips and guard get no extra Startup; not changed.
