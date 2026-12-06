# Boxing review: task 22 (X3 guard opens on a hit, X1 impact puff)

Spec reviewed: docs/specs/guard-open-impact-puff.md (DRAFT). Sources: docs/boxing/sources.md. One new row added: S17 (a negative finding, see Q-A).

How I checked: the registry rows and the existing note docs/boxing/body-punches.md (written from text conversions of [S1][S2][S3]) were reused. In this session the publisher PDFs of [S1] and [S3] could not be converted to text (the page reader returned raw PDF data), so I did NOT re-read them. Every [S1][S2][S3] claim below is one already recorded in the registry or in body-punches.md. Secondary pages that turned up in searches (coaching blogs and sites) were not used as sources.

## Bottom line
- No Tier 1-3 source describes a struck boxer's guard opening, dropping or being displaced by a punch, or opening just before a punch lands. The X3 opening is a readability abstraction. It has loose thematic links to sourced facts (below), but no source supports it as "what real guards do when hit".
- Nothing here blocks the design. The pose directions are plausible as a stand-in, but three spec lines over-claim and need rewording (rows 1, 2 and 6 to 8).

## Findings
| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | FOR REVIEW 1: head opening (both gloves drop and part, mirrored) as a stand-in for "the guard was open"; or move only the in-lane glove | ABSTRACTION (pose is acceptable; the realism claim is CHANGE) | No source says how a guard is beaten by a head straight, so neither the two-glove nor the one-glove version is "more faithful". Sourced link: a guard lowered by body work leaves the head open (a body jab is thrown to pull the hands down and open the head; body work makes the opponent lower the hands) [S1][S2]. That is a set-up over several punches, not a reaction to one punch. Mirrored two-glove is fine as the simpler abstraction. Keep both gloves. The draft's Behaviour A line "passes over and between the lowered gloves" is geometry (game), not boxing. | [S1][S2][S15] |
| 2 | FOR REVIEW 2: body opening (elbows lift and flare off the ribs; gloves rise) vs the elbow block | ABSTRACTION. Elbows: consistent. Gloves rising: not supported | The sourced guard keeps the elbows tucked to cover the ribs, and the elbow block is the taught defence against body punches [S1][S3]. Flaring the elbows away from the ribs is the opposite of that cover, so it reads as "the body cover is gone". That direction is consistent with [S1][S3]. A raised rear elbow is also named in [S2] as a deliberate trap to draw a body punch, which shows an elbow position can expose the body on purpose. Raising the gloves is NOT supported: the only sourced glove movement is the hands coming DOWN after body work [S1][S2], and no source says the gloves rise when the body is struck. Treat "gloves rise" as a game choice (it keeps them out of the attacking glove's path) and say so. | [S1][S2][S3] |
| 3 | FOR REVIEW 3: same opening for jab and cross, only timing differs | ABSTRACTION (fair) | The manuals treat the lead and rear straight to the body together and give no different guard response for the two [S1][S3]. The lead and rear gloves come along different lanes, but no source says the guard opens differently for them. The same pose is an honest simplification. The only sourced jab/cross difference is that the cross carries more force and fist acceleration [S7], which the game already uses for the reaction, not for the guard. | [S1][S3][S7] |
| 4 | FOR REVIEW 4: abstraction line 1 (guard opens because the punch will land, instead of the punch landing because a gap was open) | CHANGE (wording) | The idea is fair, but the citation does not fit: [S15] says clean knuckle-part punches score and blocked, deflected or arm-contact punches do not. It does not say punches land because the guard was open or that they "find a gap". Move [S15] to the scoring half only. | [S15] |
| 5 | Boxing notes bullet 1 (a punch meeting a raised glove is blocked and does not score) | OK | Matches [S15]. Carry the registry caveat: [S15] is ABC's professional judges' handbook with no stated edition, and no World Boxing clause is cited. "Opening is the more faithful look" is a design judgement built on it (as accepted in the #21 review), not a sourced fact. | [S15] |
| 6 | FOR REVIEW 4: abstraction line 2 (one fixed opening per target instead of the many ways a real guard is beaten [S1][S3]) | CHANGE (wording) | [S1][S3] do not list ways a guard is beaten, so the citation does not support "the many ways". Re-point the cite to what they do say (hands drawn down by body work, elbows covering the ribs). | [S1][S2][S3] |
| 7 | FOR REVIEW 4: abstraction line 3 (guard stays open for the whole punch instead of a defender recovering the guard as fast as possible) | CHANGE (wording) | "Recovering as fast as possible" is an unsourced claim about defenders. Drop it. State only what the game does and that it does not model a defender choosing when to close. | none (no source) |
| 8 | FOR REVIEW 4: abstraction line 4 (puff instead of nothing visible; contact about 0.02 to 0.05 s [S7][S14]) | CHANGE (wording) | The numbers are correctly cited: about 0.02 s jab and 0.03 s cross [S7]; about 35 to 50 ms with hand wraps in [S14] (wraps, not gloves, so the range is loose). But the abstraction is the wrong way round: real boxing shows no flash at all. The line should say the game adds a visible flash that real boxing does not have, and that the flash outlasts the real contact. | [S7][S14] |
| 9 | FOR REVIEW 4: does the puff need a citation? | OK | The flat primitive shape claims nothing, so it needs none. Keep the abstraction line (item 8) because the flash has no real counterpart, and keep [S7][S14] for the contact-time comparison. If the spec ever explains the bigger cross puff as "the cross hits harder", cite [S7] (rear cross: higher force and fist acceleration) and mark the size as an abstraction. Head and body puffs being the same needs no claim. | [S7][S14] |
| 10 | Known limitation: a short head miss can still enter the raised guard (no opening) | OK | In real boxing a punch that meets a raised glove is a block and does not score [S15], so showing the glove inside the guard on a short miss is unfaithful. The spec already lists it as a limitation and offers extra X5. Nothing to change. | [S15] |
| 11 | Spec statement "the guard opens just before the glove arrives" (anticipatory opening) | ABSTRACTION | No source describes a defender's guard opening in advance of the punch that hits. The opening starts because the rule has already decided the punch lands. Abstraction line 1 covers this once reworded (see replacement). | none (no source) |

## Does a struck boxer's guard "opening" have a real counterpart?
No, not in any allowed source. I looked for a Tier 1-3 description of a guard being displaced, knocked down or opened by a landing punch and found none.
- Sourced neighbours, all different in kind:
  - Body work draws the hands down, which opens the head for the next punch [S1][S2]. That is a sequence over several punches.
  - A raised rear elbow can be used as bait for a body punch [S2]. That is a deliberate choice by the defender.
  - A punch that lands has by definition got through, and a punch that meets a raised glove is a block and does not score [S15].
  - Guard drops are recorded in amateur bouts, but as voluntary behaviour that changes over rounds, not as an effect of a landed punch [S17].
  - The head-impact studies [S12][S13] used a crash-test dummy with no arms, so they say nothing about the defender's hands.
- So the X3 opening is purely a readability abstraction: it makes the game's already-decided hit look clean. It must not be described as realistic defence or as "how guards react".

## Are the pose directions plausible?
- Gloves down (and parted) for a head hit: PLAUSIBLE as a stand-in. Lowered hands are the sourced way a head becomes open [S1][S2]. The part that is not sourced is that it happens in response to a single head straight, and that the gloves also move outward.
- Elbows out and up for a body hit: PLAUSIBLE for the elbows (cover broken, [S1][S3]); the gloves rising with them is unsourced and runs against the sourced hands-down direction. Acceptable as abstraction if worded as a game choice.

## Exact replacement wording for the spec
Replace in "Boxing notes" the second bullet and the four GAMEPLAY ABSTRACTION lines, and add the last two. Replacements:

Boxing notes, bullet 2:
`- Elbows are tucked to cover the ribs, and the elbow block is the taught defence against body punches [S1][S3]. So the body opening, which moves the elbows away from the ribs, shows "the body cover is gone". No allowed source says guards open this way when a punch lands, or that the gloves rise when the body is hit; those two points are game choices (see the abstraction lines).`

Line 1:
`GAMEPLAY ABSTRACTION: the struck boxer's guard opens in advance because the game has already decided the punch lands, instead of the punch landing because the defender's guard was beaten or drawn out of place (no allowed source describes a guard opening in response to a landing punch; a punch that meets a raised glove is a block and does not score [S15]) — the M1 opponent has no defence and the Contact rule (root gap) decides the hit, so the look has to follow the rule.`

Line 2:
`GAMEPLAY ABSTRACTION: one fixed opening per target (both gloves down and apart for a head hit; elbows out and up and gloves up for a body hit), the same for jab and cross and for either hand, instead of the way real guards are lowered by body work or covered by tucked elbows [S1][S2][S3] — readable, small code. The glove-up direction for a body hit has no source and runs against the sourced hands-down tendency [S1][S2]; it keeps the gloves out of the attacking glove's path.`

Line 3:
`GAMEPLAY ABSTRACTION: the guard stays open until the punch is over and then closes on a fixed timing, instead of a defender choosing when to bring the guard back (not modelled) — the withdrawing glove must not pass through a closing guard.`

Line 4:
`GAMEPLAY ABSTRACTION: a short flat-coloured flash of primitives marks the contact point, instead of the plain contact that real boxing shows, with no visible flash and a contact lasting only about 0.02 to 0.05 s [S7][S14] — readability at 60 ticks per second. The flash itself makes no claim about real boxing.`

New, optional, one line:
`GAMEPLAY ABSTRACTION: both guard gloves and elbows move as mirror images and the jab and cross open the guard the same way, instead of any lane-specific response (no allowed source gives one; the manuals treat the lead and rear straights together [S1][S3]) — one pose per target keeps the code and the sweep small.`

For the "FOR BOXING REVIEW" section of the spec: replace the four items with "Reviewed by boxing-consultant (work/22/boxing-review.md): no real-boxing source for the opening; pose directions are accepted as abstractions."

## Counts
OK: 3 (rows 5, 9, 10). ABSTRACTION: 4 (rows 1, 2, 3, 11; rows 1 and 2 also carry a wording change). CHANGE: 4 wording fixes (rows 4, 6, 7, 8). No finding changes the design.

## QUESTIONS
For the client: none.
For the designer (not boxing): none that block. A source-faithful variant of the head opening would be "hands drawn down by an earlier body punch" over a combo; that is a design change and out of scope here.

## Unsourced and left as design values (not stated as fact)
Opening sizes, frame counts, puff sizes and colour, ray count: tuning values, no source.
