# Design notes: task 48, slice F1 (stamina core and condition)

## What the slice spec decides beyond the architecture (please check)
1. **Cost timing:** spent on the tick the action STARTS (buffered press pays when it starts; dropped press pays nothing).
2. **Condition for a punch = condition BEFORE that punch's own cost**, latched for the punch. Reason: the punch that tires you
   is not punished by itself; testable.
3. **Extra Startup applies to punches only**, not slips or guard (a spent boxer can still defend; forgiving). The architecture
   T7 says "Startup + extra" without naming slips; this is my reading.
4. **Damage multiplier is only carried** (each punch records it); F2 applies it. No visible effect in F1 except via Core tests.
5. **blockedHit is in F1** (Blocked outcome exists today); whiffExtra is parsed but first spent in F4; no guard raise/hold cost
   (none in data). The guard's price is guardRegenMult plus blockedHit.
6. **Regen rule:** tick t regens when t - lastCostTick >= regenDelayFrames; guard multiplier uses the state at the end of the tick
   (GuardRaising or Guarding). restRegenMult parsed, unused until F3.
7. **Gap-fill in fight-feel.json (stamina block only):** added `"enabled": true` (needed for the regression AC and a rollback switch,
   same pattern as `surge.enabled`, `bodyDamage.enabled`), the missing ranges (AC1 needs them to throw "out of range"), the key
   mapping (hook = both hooks, etc.). No shipped value was changed. The file's top-level `_comment` still says "no code reads
   this file yet": the developer/kb-keeper should update it once the F1 parser lands (I was limited to the stamina block).
8. **CPU brain does not read stamina** (F21 does). The CPU only pays and suffers the same rules.
9. **HUD:** bar + word (FRESH/TIRED/EXHAUSTED) + two threshold marks, corners, outer thirds, room left for the F2 health bar.
   Word is the main cue, colour secondary. Colours are code constants of the adapter, not balance data.

## Worked check of the shipped numbers (not in the spec: the spec carries no literals)
Max = 100 x (1 + (6-5) x 0.04) = 104 for both roster boxers (both have stamina 6). Tired below 36.4, Exhausted below 12.5.
- Jab masher, shipped named-or-wait rules: Double Jab (2 jabs, the second a flow punch) then a 10-tick reset, about 31 ticks per
  8 spent = about 15.5 per second, no regen (the 30-tick delay restarts on every cost). Tired after about 4.4 s, Exhausted after
  about 5.9 s. Cross masher: 7 per 30 ticks = 14 per second, similar. So AC-F1-4 bands (8 s and 12 s) have slack for +-20 percent tuning.
- Paced jab every 1.5 s: cost 4, regen window 60 ticks x 10/60 = 10 >= 4: always full again. Jab+cross every 3 s: cost 11,
  regen window about 142 ticks = about 23 >= 11: full again.
- Recovery from Exhausted to Tired (needs share 0.17 = 17.7 stamina): about 1 s of regen after the 0.5 s delay, standing; 2 s guarding.
- F1-only feel: damage multipliers are invisible until F2, so the playtest relies on the bar, the word and the +1/+2 Startup ticks
  (jab 5 to 7 is +40 percent, readable). If the client finds Tired too subtle at G3 the lever is `tiredStartupExtraFrames`.

## Alternatives considered
- **Cost at press time** (rejected: a buffered or dropped press would pay without acting; harder to test).
- **Condition for a punch read AFTER its cost** (rejected: a single punch could punish itself; surprising near the threshold).
- **Extra Startup on slips too** (rejected: tired boxer then cannot defend; against "forgiving").
- **Refuse a punch at 0 stamina** (rejected by the architecture: punches always allowed [S25]).
- **A per-boxer stamina HUD number** (rejected: bar + word + marks is enough; numbers are M2 styling).
- **Applying damage mult in F1 via a placeholder** (rejected: no damage exists; would be dead code).
- **Pinning separate costs for lead/rear hook and uppercut** (rejected: data has one key each; do not invent).

## Observations for the Producer and others
- **docs/roadmap.md M1 line** says "Low stamina makes punches weaker and slower." That conflicts with the reviewed claim 9 (force
  only, speed not measured [S23][S24]). The Producer owns the roadmap: suggest "weaker, and slower to start (a game penalty)",
  or drop "slower". Not edited by me.
- **Roster:** Anvil and Ghost both have stamina 6, so the live stat shows no difference between them in play (totals are equal at
  36 each, so swapping a point changes other stats). Tests use synthetic stats. A later roster tweak is the client's call.
- **Stale text after F1:** game/scripts/CharacterSelect.cs doc comment says "Stats are display-only"; fighters.json `_comment`
  says "display-only for now". Developer/kb-keeper update when F1 lands (stamina becomes live; speed and defense stay display-only).
- **kb:** feature-map needs rows for stamina, the HUD bars and the `stamina` data block; input-map unchanged.
- **Pose risk (for the developer):** PoseBlend and footwork read Startup length from the move data; a longer Startup must stretch
  the wind-up, not overshoot. AC-F1-3 covers it.
- **Test-hook need:** AC33.5/33.6 need a way to set stamina directly in Core tests (a constructor or test-only setter).

## Boxing-consultant (light check, claim 9)
No new real-boxing claim. Please confirm only: (a) the extra Startup and exaggerated damage multipliers are acceptable as a
labelled game penalty given speed was not measured [S23][S24]; (b) guardRegenMult (guard recovers slower) and blockedHit are
unsourced game rules, labelled; (c) the word TIRED / EXHAUSTED on the HUD is fine (rated fatigue rises over rounds [S25]).
