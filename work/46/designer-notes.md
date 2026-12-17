# Designer notes, task 46 (fight-feel architecture)

## Assumptions
- The game stays a 1-D fight line along X seen side-on. Ropes and corners are therefore one concept (the end of the line), and a pivot moves both boxers toward the centre instead of turning along the ropes. A 2-D ring is out of scope.
- Stamina, health, KO and the points decision are roadmap M1 items that do not exist in code yet. They are slices F1 and F2 because every later part depends on them. Until F16 (knockdowns), health 0 stays a KO, as the M1 roadmap says.
- No referee figure: breaks and counts are shown by text, pose and synthesised sound.
- "Forgiving by default" is kept by: punches always allowed at 0 stamina, readability floors on every shortened tell (12 ticks), the jab never whiff-penalised, AC45 (a guarding player is not knocked down in round 1).

## Decisions
- Momentum is ONE signed bout value (simpler to read and to test than two meters). Surge is deterministic (no random roll) so a player can learn exactly when they wake the beast.
- Hit-stop is the only presentation feature that touches ticking. It pauses the whole bout and the clock, so it is rule-neutral (AC31), but it is still listed as a rule change for the client (Q6).
- Get-up is a rhythm check on S, with misses costing progress, so mashing fails (AC39).
- Eye obstruction never darkens the central band where both boxers are framed; its mechanical effect is shorter CPU tells from the blind side, with a floor.
- Fighter stats become live only for reach, power, chin and stamina, with small per-point effects (Q4). Speed and defense stay display-only.
- Camera: Pocket stays side-on (distance only). Chase is the only live yaw (30 deg max, 2.5 s max, never swaps screen sides). Cutaways and low angles happen only while the bout is paused.

## Alternatives considered
- Pivot that swaps the boxers' sides: rejected (breaks the CPU's mirrored coordinates, the camera follow and screen-relative reading).
- A continuous gap-based zoom (declined X1): replaced by a discrete Pocket state with hysteresis and minimum dwell.
- Clinch with inside punching allowed: rejected for now (needs referee rules; the clinch is a reset tool).
- Per-boxer momentum meters: rejected (two numbers to read, harder to make "swings" visible).

## Revision after boxing review (2026-12-17)
All 9 ADJUST rows applied (holding/break, body drain, swollen eye, corner, ropes, three-knockdown rule, reach/style, fatigue, evenMargin); the 12 ABSTRACTION-OK rows now each have a GAMEPLAY ABSTRACTION line or [S#]. Key changes:
- Three-knockdown rule relabelled as a game rule (not ABC); `mercyRuleEnabled` switch. Fatigue penalties labelled exaggerated, "slower punches" dropped as a claim. Body drain, swelling vision, corner care, rope angles, clinch break shown as game effects. `evenMargin` 1 -> 0 (10-10 only on exactly equal totals), score floor 6 added.
- Forgiving by default: get-up extra cost now counts knockdowns in the current round only and is capped (`maxExtraHits`); AC45 covers every round, new AC46 (first knockdown of any round costs `hitsNeeded`), AC48 (wear and body damage fully optional). Wear 0.35 -> 0.15 with a 25 percent cap; body losses reduced and corner heals half the body damage (0.15 -> 0.5).
- Surge reworked. Old: a dominant boxer woke when the opponent landed a Counter or power punch on him (teaches that landing is bad). New: per-boxer fury grows from his own hurt and survived pressure, triggers a 36-tick telegraph (cue, no punching, can guard), any clean landing in the telegraph cancels the surge and scores normally, no damage boost, no penalty to the lander (AC47 tests it against a run with surge off). Momentum no longer feeds surge. Rejected: a pure random surge (unreadable); surge triggered by low composure alone (needs F20, which comes after F15).
- Residual trade-off kept as Q7 with a recommendation (symmetric, `enabled` switch, judge at the F15 playtest).
- Source gaps recorded in the spec: holding/break, ABC current edition, rope claims are unverified until text copies exist (needed before F13, F14, F17).

## Open
- Q1 to Q7 in the spec. 11 claims for boxing review.
- Roadmap: 12 slices need a proposed M3 "Full Bout". The M1 skip-list is stale (hooks, uppercuts and body targeting are shipped).
