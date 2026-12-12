# Boxing review: task 35 (AI opponent), spec docs/specs/ai-opponent.md

Reviewer: boxing-consultant. Scope: "Boxing claims to verify" 1 to 6, plus two wording problems found in the spec's Boxing notes. Registry: new row S19 added (Boxing Canada Club Coach reference material, tier 3). S2 and S3 were re-read this session through a text conversion of the first part of each document (about the first third); section and page numbers are approximate. Chapters not read are listed as "not found", never as "does not exist".

## Findings
| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | Slip side vs jab / cross, orthodox and southpaw | CHANGE (wording) + ABSTRACTION | Only one rule is sourced: against an orthodox opponent's lead jab the taught slip is to the boxer's own right, because slipping left exposes the head to the opponent's rear hand. Slipping toward the front-foot side (inside) also appears, but as a set-up for a counter hook in combinations. No slip against a cross and no southpaw matchup is described in the pages read. So "[S2] says the side depends on the punch" is too strong. Either side working is a game simplification, acceptable. | [S2][S19] |
| 2 | Slip does not evade uppercuts | ABSTRACTION | No source teaches slipping an uppercut. The taught answers are the catch/block with the hand, and swaying back; body uppercuts get the elbow block. The spec may state "this game only lets a slip beat a jab or cross to the head", but not "real slips do not beat uppercuts". | [S3][S19] |
| 3 | A held guard blocks hooks and uppercuts | ABSTRACTION | A static high guard is not described as the answer. Hooks to the head are met by a forearm or rear-arm block, rotation, ducking or swaying; the lead hook is called hard to defend because it arrives from outside the line of sight. Uppercuts to the head are met by a hand catch/block that needs the lead hand to drop a little, and body hooks and uppercuts by the elbow block. The existing abstraction line is right; it should add the hook and uppercut specifics. | [S3][S19][S1] |
| 4 | The tell: stopping before a punch | OK as a cue, ABSTRACTION for the numbers | Coaching material treats a boxer who sets to punch as readable and advises moving around especially when the opponent sets; it also warns against telegraphing (rear uppercut never telegraphed; dropping the lead hand before a lead hook opens a gap; predictability is costly). So "stopping and dropping the guard before a punch is something a real opponent can read" is sourced. The fixed 0.25 s tell before every attack is not real; real boxers try to hide it. | [S3][S19] |
| 5 | Backing off after an attack | ABSTRACTION (and partly CHANGE) | "Punch and move out" is not taught as a pattern in the pages read. What is taught: after the last punch, return to the guard (do not leave the hands down), step back or sway as a defence, move away against heavy hitters. Backing off with the guard DOWN, as the AI does, runs against the taught return to guard. Keep it as an abstraction and say so. | [S3][S19] |
| 6 | 12 to 36 punches per minute | ABSTRACTION | Sources give averages only (about 20 and 21 per minute for elite men in competition; mean only was read, no spread). A 0.6x to 1.8x band is a test threshold of the game, not a sourced range. A sparring partner is not a competition bout; no claim is made. | [S17][S18] |
| 7 | Boxing notes, "a slip does not evade hooks [S3]" | CHANGE | S3 does not use the word slip. It teaches rotation, ducking, blocks and swaying for hooks. Cite what it says. | [S3] |
| 8 | Boxing notes, "Body punches make an opponent lower the hands" and the Guard bullet | OK | Unchanged from earlier reviews; the Guard bullet could add the hook/uppercut blocks (see 3). | [S1][S2][S3][S15] |

Counts: OK 2 (items 4 sourced part, 8), CHANGE 2 (1, 7), ABSTRACTION 5 (1 partly, 2, 3, 5, 6); item 4 counted once as OK.

## Proposed replacement wording (spec not edited)

Claim 1, replace the slip-side abstraction line with:
`GAMEPLAY ABSTRACTION: either slip side evades any jab or cross to the head instead of the side taught for the punch [S2][S19] — side-on camera and two slip keys. The sources read teach one rule: against an orthodox opponent's lead jab, slip to your own right, since slipping left exposes you to the rear hand; they give no side for a cross and nothing for a southpaw opponent. No claim is made about those cases.`
Amendment 1 (player-controls "which slip side clears which punch"): decided as "either side, abstraction"; this review agrees. The spec must not claim a source says the side "depends on the punch".

Claim 2 and Design 4 / Boxing notes bullet 1, replace "A slip ... does not evade hooks [S3]" with:
`A slip moves the head off the line of an incoming straight punch and is followed by a counter [S2][S19]. Against hooks the sources teach blocks, rotation, ducking or swaying back, and against uppercuts a hand block or swaying back, not a slip [S3][S19].`
and add:
`GAMEPLAY ABSTRACTION: only a jab or cross to the head can be Slipped; hooks, uppercuts and body punches never are, instead of hooks and uppercuts being met by blocks, rotation, ducking or swaying [S3][S19] — one simple rule that matches the single slip key pair.`

Claim 3, replace the "held guard blocks every punch" abstraction line with:
`GAMEPLAY ABSTRACTION: a held guard blocks every punch, hooks, uppercuts and body punches included, and a guard still rising blocks nothing, instead of the specific defences taught: forearm or rear-arm block, rotation, ducking and swaying for head hooks, a hand block for uppercuts, the elbow block for body hooks and uppercuts [S1][S3][S19] — one readable defence key.`

Claim 4, add to Boxing notes:
`- Setting up to punch is readable: coaching material advises moving around especially when the opponent sets for a punch, and warns against telegraphing [S3][S19]. This makes "stops in range before it punches" a real cue, but the fixed 0.25 s pause is a game value.`
Keep the existing tell abstraction line, ending "real boxers try to avoid telegraphing [S3][S19]".

Claim 5, replace the back-off abstraction line with:
`GAMEPLAY ABSTRACTION: after every attack and after being hit the AI walks back and stands with its guard down instead of returning to guard after the last punch and staying in range, stepping back as a defence, or countering [S3][S19] — a guaranteed counter window for a forgiving default. No source read teaches "punch and move out" as a pattern.`

Claim 6, replace the rate bullet and AC16 note with:
`Elite amateur men throw about 20 to 21 punches per minute on average in competition [S17][S18]. The AI's default rate is set near that. GAMEPLAY ABSTRACTION: the 12 to 36 punches-per-minute test band (0.6x to 1.8x the averages) is a game threshold; the sources give averages only, and a sparring partner is not a bout.`

## Notes for the designer
- Both punch names: S10 defines jab = lead hand and cross = rear hand in either stance, which the AI uses (no change).
- Not read: later chapters of S2, S3 and S19 (about two thirds of each converted text). If the design later needs sourced slip rules for crosses or southpaws, that needs a further read, or a new source (a newer Club Coach edition, or other national-federation material).
- Page and section numbers above are approximate.
