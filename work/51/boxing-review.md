# Boxing review: slice F2 (health, wear, KO, points), issue #51

Reviewer: boxing-consultant. Spec: docs/specs/health-ko-points.md (DRAFT). Checked 2026-12-21.
Verdict key: OK = confirmed as written. CHANGE = replace the wording given. ABSTRACTION = the game differs on purpose; use the
GAMEPLAY ABSTRACTION line given.

Source caveats that apply to the whole review:
- The ABC Unified Rules text I could read (S21) is the page with the last amendment dated 2016. The newer PDF listed on the ABC
  site (uploaded 2026-11, file dated 2026-09-03, 2 pages as the reader reported) could not be decoded, so "current edition" of the
  Unified Rules is NOT confirmed. Nothing in this review depends on a rule that I know changed.
- The World Boxing rulebook PDFs (S20) cannot be read as text by my tools this session, so no new World Boxing clause is cited.
  The M1 round length rests on the ABC page (professional context). A search summary says World Boxing Elite rounds are also 3
  minutes, but a search summary is not a source and is not cited.

## Verdicts on the 7 claims

| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | Round = 3 minutes (R4, `roundSeconds` 180) | OK | Rule 1 of the ABC Unified Rules sets 3-minute rounds with a 1-minute rest, re-read directly on 2026-12-21. Professional context; the elite amateur analyses also describe 3-round bouts. Keep "ABC unified rules" in the text and add "professional rules" so no one reads it as the amateur rule. | [S21] |
| 2 | Ten-point must; 10-9 usual; 10-10 very rare (R8) | CHANGE (small) | Ten-point must is the standard method (Rule 4) [S21]. The handbook says 10-9 covers a close round up to a clearly decisive one, 10-8 only for an extremely one-sided round or a knockdown, and that 10-10 is very rare [S22]. "10-9 usual" is therefore a fair reading but not a quoted frequency. See wording below. Rule 4 as read does not mention 10-10; that comes from the handbook only. | [S21][S22] |
| 3 | Blocked/deflected punches do not score; slipped adds nothing (R2, R6) | OK for blocked; CHANGE for the slipped wording | The ABC handbook says blocked or deflected punches are not counted in the score [S15][S27]. A scoring blow must connect cleanly on the target area with the knuckle surface [S20][S15]. No allowed source uses the word "slipped" or "evaded" [S27]. A slipped punch misses the target, so it cannot meet the clean-contact condition; that is an inference, not a quoted rule. So "slipped does not score" does NOT need its own citation but should be worded as following from the clean-contact test. See wording below. | [S15][S20][S27] |
| 4 | Power punches weigh more than jabs (R6, weights 1 / 2 / 1) | ABSTRACTION | No allowed source gives per-punch-type values. The ABC handbook credits direct clean punches in the scoring zone and also weighs the effect of blows received against blows delivered; a round is graded only by margin (close to extremely decisive), with no points per punch type [S27][S15]. The World Boxing scoring blow must carry body or shoulder weight, which is a condition for counting at all, not a weighting [S20]. So "heavier punches count more" is a game value. Body punches counting like a jab is closer to real: the zone runs from the head down to the belt line and a clean body punch counts as a punch [S15][S20]. | [S27][S15][S20] |
| 5 | Fatigue lowers punch force "a few percent" (conditionMult) | CHANGE (small) | In S24 overall force fell about 4.3 percent, with about 7 percent for the cross and about 8 percent for the left hook; S23 found a fall for every punch type (its size was not read). Both used a leg-fatigue task, not a boxing round, and neither measured fist speed. "A few percent" is acceptable shorthand for S24 but give the number. See wording below. The game's x0.85 and x0.65 are far larger than the lab result; that abstraction line already exists and should name the numbers. | [S23][S24] |
| 6 | "Chin" wording | OK, with one guard | The spec uses "chin" only as a roster stat (Goal: "a better chin takes it better"; formula `chinFactor`; Ghost and Anvil values). It makes no measured-trait claim. No allowed source treats "chin" as a measured trait: the head-impact study only measures dummy head accelerations [S12] and the dummy has no muscle response. Keep it a game stat. Guard for HUD and roster text: do not add words like "jaw strength" or "proven" or show a real-boxing explanation; "Chin" as a label with a number is fine. See the abstraction line below. | [S12] |
| 7 | Double KO is a draw | CHANGE (the abstraction line must cite a source) | The ABC Unified Rules text (S21) and the ABC judges and referees handbook (S27) do not cover both boxers being down at once. Two US state boxing regulators do: the count keeps going while either boxer is down, a boxer who gets up first while the other stays down past ten wins by knockout, and if both stay down through ten the bout is stopped as a **technical draw** [S28][S29]. So "draw" is the same result as real rules in the rare simultaneous case, but real boxing reaches it through a count and calls it a technical draw, not a "double KO". These are state rules, not the national ABC rules, so label them as such. See wording below. | [S28][S29][S21][S27] |

## Replacement wording (for the Producer to apply)

Claim 2, in "Boxing notes":
> Bouts are scored with the ten-point must system [S21]; a 10-9 card covers a round that goes from close to clearly one-sided,
> 10-8 is for an extremely one-sided round or a knockdown, and a 10-10 round is very rare [S22].

Claim 3, in "Boxing notes" (replace the third bullet):
> Blocked or deflected punches are not counted when scoring [S15][S27]; a scoring blow must connect cleanly on the target area
> with the knuckle part of the glove [S20]. No allowed source names a slipped punch, but it never reaches the target, so it
> cannot meet that clean-contact test; the game gives it no points and no damage.

Claim 5, in "Boxing notes" (replace the fatigue bullet):
> Laboratory leg fatigue lowered punch force by about 4 percent overall and by about 7 to 8 percent for the cross and lead hook
> [S24], and lowered force for every punch type in another study [S23]. Neither study used a real bout or measured hand speed.

Claim 5, abstraction line (replace the Tired/Exhausted one):
> GAMEPLAY ABSTRACTION: Tired and Exhausted damage x`tiredDamageMult` and x`exhaustedDamageMult` (x0.85 and x0.65 shipped)
> instead of a measured force loss of about 4 to 8 percent [S23][S24] — the player must feel stamina.

Claim 6, abstraction line (new, add):
> GAMEPLAY ABSTRACTION: "chin" is a roster stat that scales the damage a boxer takes from each landed punch instead of any
> measured trait of a boxer's ability to absorb a punch (no allowed source gives one; [S12] measures dummy head accelerations
> only) — readable, testable roster differences.

Claim 7, abstraction line (replace the double-KO one):
> GAMEPLAY ABSTRACTION: both boxers at 0 health on the same tick is an instant draw ("double KO") instead of a count that runs
> while either boxer is down and ends in a technical draw only if both stay down to ten, with a boxer who rises first winning
> [S28][S29]; the ABC Unified Rules text does not cover the case [S21] — no count or referee in F2 (F16 adds the knockdown count).

Claim 4, abstraction line (replace the "one scorer" one so the contrast is exact):
> GAMEPLAY ABSTRACTION: one scorer adds fixed points per landed punch (a cross, hook or uppercut counts double a jab or a body
> punch) instead of three judges who credit direct clean punches without a per-type value and also weigh the effect of the blows
> [S21][S15][S27][S20] — readable and testable; the weights are game values, not a rule.

## Extra findings (not in the 7 claims)

| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 8 | R7 "a KO on the last tick beats the decision" | OK | A knocked-down boxer cannot be saved by the bell, so a knockdown that ends in a stoppage at the bell is still a stoppage. | [S21][S22] |
| 9 | R2 Blocked = zero health damage | ABSTRACTION | The scoring sources only say a blocked punch is not counted for points [S15][S27]; none measures force that gets through a guard. Add: `GAMEPLAY ABSTRACTION: a Blocked punch deals no health damage instead of any force transmitted through a guard (no allowed source measures it) — readable defence; the blocked-hit stamina cost (F1) is the price of blocking.` | [S15][S27] |
| 10 | R2 "no stun, no reaction beyond animation" | ABSTRACTION | Real struck heads accelerate sharply [S12][S13]; the game shows no stagger in F2. Add: `GAMEPLAY ABSTRACTION: a landed punch changes no fighter state in F2 instead of the measured head acceleration of a struck boxer [S12][S13] — keeps the F2 slice small; stagger and wobble come with F5 and F8.` | [S12][S13] |
| 11 | R8 equal punch points give 10-10 and a draw | OK | The one-round draw matches a 10-10 card, which real judges treat as very rare [S22]. In the game equal integer totals are less rare than in real judging, which is a consequence of the one-scorer abstraction already listed, not a new rule. | [S22] |
| 12 | Boxing notes: winners landed a higher share of punches, volume did not separate winners from losers | OK | Winners landed about 33 percent of their punches against about 23 for losers; total punches did not differ (19 elite amateur bouts, small sample). | [S25] |
| 13 | HUD card "10-9" shown for a one-round points win | OK | A 10-9 card is a normal real card for a won round [S22]; the game's one-round bout has no multi-round total, already an abstraction line [S21]. | [S22][S21] |

## Counts
Seven claims: OK 2 (1, 6), CHANGE 4 (2, 3 wording, 5, 7), ABSTRACTION 1 (4). Extra findings: OK 4 (8, 11, 12, 13),
ABSTRACTION 2 (9, 10). Total: OK 6, CHANGE 4, ABSTRACTION 3. Claim 6 also needs one new abstraction line. No claim lacks an
allowed source, so nothing needs the client.

## Registry entries added
S27 (ABC handbook, judges' chapters re-read), S28 (Pennsylvania Code 58 section 25.3(g)), S29 (California 4 CCR section 349).
S28 and S29 are US state regulations, flagged as such in the registry.
