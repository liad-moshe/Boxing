# Boxing review: task 53, slice F3 (range bands and live reach)

Reviewer: boxing-consultant, 2026-12-21. Spec reviewed: docs/specs/range-bands-reach.md (DRAFT) and architecture Part 2 and
claim 8. Registry: docs/boxing/sources.md (one row added, S30). Lasting note: docs/boxing/defence-and-distance.md (new section).

Limits of this review: S26 was re-checked through its open repository abstract (publisher page needs a login; full text not
read). S2, S3, S19 and S18 were NOT re-read this session (the PDF reader returned only compressed binary); their support is
taken from the registry notes and the earlier task 46 review. The step-back and jab-range claims are therefore "as reviewed
before", not freshly re-verified.

## Findings
| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | Claim 1: Ghost out-reaches Anvil by about 3 percent, "same order" as champions' reach edge | CHANGE (wording only) | The study is a group-mean association (83 champions vs 154 challengers, media-archive figures, heavyweights only), not "champions vs their challengers" and not a per-boxer effect. The abstract gives no mean reach and does not say how reach was measured, so a percentage comparison or a span-to-punch-distance conversion cannot be claimed. "3 to 4 cm" is true only for jab (3.3) and cross (3.75); hooks and uppercuts are 2.5 to 2.9 cm. "Same order" is fine if it means centimetres; say the game's edge is set to that size, not calibrated to it. Nothing in the spec says reach wins, except the roster text (finding 4). | [S26][S30] |
| 2 | Claim 2: step back out of reach and return; the jab finds and keeps the range | OK (as limited) | Supports: step-back as a defence and the jab for range-finding. Does NOT support: any distance in metres, named bands, "distance as a resource", or recovery by moving away. The bands themselves stay game labels. Qualitative support that straight punches are long-range and hooks short-range work: S18 (abstract only). | [S2][S3][S19][S18] |
| 3 | Claim 2b: Pocket 0.96 m, Mid 1.33 m, Outside beyond, hysteresis | ABSTRACTION | The metre thresholds come from the game's own punch reaches, not from any source. | [S18] |
| 4 | Claim 3: Outside rest regen x1.8 | ABSTRACTION | No allowed source gives a recovery-at-distance rule; the fatigue sources cover force loss and guard-drop only. As marked in the spec it implies no real-boxing claim. Two sentences elsewhere do: Goal "backing out is how you breathe" and the old abstraction line "smart spacing is how you breathe". Reword as a game reason (designer). | [S23][S24][S25] |
| 5 | Reach stat scales punch reach (R2) | ABSTRACTION | The study's reach is a body measurement; the game's reachM is a punching distance. The look (armLengthScale 1.15 vs 0.9, about 28 percent apart) and the rule (3 percent) differ by design; keep the existing abstraction line and add that gap. | [S26][S30] |
| 6 | Claim 4: roster text "Out-boxer ... wins from a distance", "Slugger ... short arms" vs architecture rule | CHANGE (data text, not F3 code) | "Wins from a distance" is a win-claim and contradicts "the game never says reach wins fights". "Out-boxer" and "Slugger" are common boxing words but no allowed source read defines them; as names for two fictional characters they need no source, but they are not "unshown" as the architecture rule says, so the rule and the shipped text disagree. "Short arms": Anvil's reach stat is 5, the neutral value (rule reach unchanged); he is shorter only relative to Ghost. | none in registry |

## Answers to the designer's open questions (realism only)
- **Q2 (keep about 3 percent or double):** realism-neutral. S26 is a group mean and says nothing about how big an individual
  edge can be, so neither 3 nor 6 percent is refuted or supported. Keeping about 3 percent (2.5 to 3.75 cm) keeps the "same
  size in centimetres as the champions' average" wording true. If it is doubled (about 5 to 7.5 cm), the wording must change
  to "about twice the group-average edge in [S26], a tuning value", and the abstraction line must say so. Whether the edge is
  felt is a design call (not mine).
- **Q3 (reword style labels now or later):** from a realism view, reword the clause "wins from a distance" soon, ideally in
  the next task that touches data/balance/fighters.json and no later than F12 (slip-step), because it promises a win path the
  game says it will never claim. The archetype words themselves can stay if the architecture rule is relaxed to "labels are
  fictional character flavour, never offered as sourced boxing classifications". Not a blocker for F3. Suggested text (for
  the designer to approve): Ghost "Long, quick and slippery; likes to work at range."; Anvil "Heavy hands, stocky and
  durable; takes a punch to give one." (drops "short arms").

## Wording fixes for the spec (the path guard blocked me from editing docs/specs/; designer or Producer to apply)
Replace the two bullets and three abstraction lines under "## Boxing notes" in docs/specs/range-bands-reach.md with:

- Heavyweight world-title champions (1889 to 2019; 83 champions against 154 challengers, figures from media archives)
  averaged about 3.6 cm more reach than the challengers as a group [S26][S30]. This is a group-mean association in one
  weight class, not proof that reach wins and not a rule for any single boxer; the abstract gives no mean reach and does not
  say how reach was measured, so the game claims no percentage and no conversion from arm span to punch reach. Ghost's edge
  (about 2.5 to 3.75 cm, by punch) is set to be of the same size in centimetres, not calibrated to the study; no game text
  says reach wins fights.
- Stepping back just out of the opponent's reach, letting the punch fall short and coming back in is a taught defence
  [S2][S3][S19]; the jab is taught to find and keep the range [S3][S19][S2]; elite amateur bouts show long-range straight
  punching and short-range hooking as distinct ways of working [S18]. That is the whole sourced basis: distance matters for
  defence and for choosing punches. These sources give no distances in metres, no named bands and nothing about recovering
  stamina by moving away.

GAMEPLAY ABSTRACTION: the gap is sorted into three named bands (Pocket, Mid, Outside) with fixed metre thresholds (set from
the game's own punch reaches) and a hysteresis lag instead of the continuous distance real boxers manage [S2][S3][S19][S18]
— readable states for the camera and later rules; the names are internal labels, not shown in F3 and not claimed as boxing terms.
GAMEPLAY ABSTRACTION: a boxer out of range who is not punching recovers stamina `restRegenMult` times faster instead of a
sourced recovery rule (no allowed source gives one; [S23][S24][S25] cover fatigue effects only) — a readable game reason to
step out instead of standing in front of the opponent (T7); it is not offered as a fact about boxing.
GAMEPLAY ABSTRACTION: the reach stat scales every punch's reach by a small fixed share per point instead of a boxer's measured
arm span [S26][S30]; the edge is set to the same size in centimetres as the champions' group-average edge but is a tuning
value, and the study's reach is a body measurement, not a punching distance — makes the roster stat count (client Q4) without
deciding fights.
GAMEPLAY ABSTRACTION (extend the existing look-versus-rule line): the look gives Ghost arms about 28 percent longer than
Anvil's (1.15 vs 0.9) while the rule edge is about 3 percent instead of one body — the look stays as approved, the rule stays
small.

Also (designer): in "## Goal", change "backing out is how you breathe" to wording that is plainly a game reason, for example
"backing out is how you get your stamina back faster in this game". The Q2 recommendation text "matches ... the source's order
of size" is fine if read as centimetres; add "(in centimetres)".

## Count
OK 1 (claim 2, as limited), CHANGE 2 (claims 1 and 4), ABSTRACTION 3 (bands thresholds, Outside regen, reach stat), plus one
extended abstraction line (look vs rule).

## Registry and notes changed
- docs/boxing/sources.md: S30 added (metadata correction of S26: author Gallis, complete author list, data source; no new edition).
- docs/boxing/defence-and-distance.md: new section "Range bands and reach" with three GAMEPLAY ABSTRACTION lines.
