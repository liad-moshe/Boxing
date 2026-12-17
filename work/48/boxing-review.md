# Boxing review, task 48 (slice F1 stamina core and condition)

Scope: light check of docs/specs/stamina-condition.md (DRAFT) wording against [S17][S18][S23][S24][S25]. No new source was added. Lasting note updated: docs/boxing/bout-structure.md (fatigue line made precise, four F1 abstraction lines added).

Overall: no blocker. The spec already avoids saying tired boxers punch slower. Four small wording fixes (rows 3, 5, 6, 8) are needed before G2 sign-off; none changes the design.

| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | R5 extra Startup when Tired/Exhausted (Q1) | ABSTRACTION | Acceptable as a labelled game penalty. Neither study measured fist speed, and the spec, the Playtest checklist, and the fight-feel.json `_comment` all describe the effect as game behaviour ("start a touch later"), never as boxing fact. No HUD or tip text claims it. The existing label is honest in its last sentence but its first sentence is slightly misleading, see row 3. | [S23][S24] |
| 2 | Goal and Playtest item 2 ("punches start a touch later") | OK | Describes what the game does, not what boxers do. Keep it free of "because tired boxers are slower". Rule for later slices (F8 tips, breathing, guard droop): no text may say tired boxers punch slower or weaker by a real amount. | [S23][S24] |
| 3 | GAMEPLAY ABSTRACTION line 1 (damage mult and extra Startup) | CHANGE | It says both are "exaggerated penalties instead of a few percent of force loss". That fits the damage mult (a bigger version of a measured force loss). It does not fit extra Startup, which exaggerates nothing measured: it has no measured counterpart. Split the two. Exact wording below. | [S23][S24] |
| 4 | `guardRegenMult` and `costs.blockedHit` label | ABSTRACTION | Label present and honest ("no allowed source gives either"). I found none either. [S25] only shows guard-drop time rising with rated fatigue, which is not a recovery rate or a block cost. Only the standard form "instead of <real thing>" is missing. Exact wording below. | [S25] |
| 5 | Same label: fixed costs (jab 4 < cross 7 < hook/uppercut 8, slip 5) | CHANGE | The meter line says costs are "fixed per action" but not that heavier punches cost more and that slips cost anything. Both are design choices with no source. Say so inside the meter label (wording below). | [S23][S24][S25] |
| 6 | Boxing notes, line 2 ("rated fatigue and guard-drop time rose [S25]") | CHANGE | [S25] is elite amateur bouts, three rounds. Rated fatigue rose every round, but guard-drop time rose only from round 1 to round 2, and the authors read that as possible pacing, not proven. "Supports" is fine for "volume stayed about the same". Tighten the sentence (wording below). | [S25] |
| 7 | HUD words FRESH / TIRED / EXHAUSTED | OK | Plain state names for a game meter, not a boxing claim. Rated fatigue rising round by round makes "tired" ordinary vocabulary [S25]. Two cautions: do not add text implying a medical or rules meaning (such as "stoppage" or "unfit to continue"), and note EXHAUSTED means share below `exhaustedShare`, not a measured state. | [S25] |
| 8 | Boxing notes, first line (source pointer and speed sentence) | CHANGE | Two fixes. (a) The pointer "work/46/boxing-review.md" no longer exists (work folders are deleted at ship); point to docs/boxing/bout-structure.md only. (b) "Punch speed was not measured in either" is true for fist speed, but [S23] reports a longer time to reach given force levels after fatigue. Say "fist speed" and name that finding so nobody reads it later as support or as a contradiction. It is force build-up after rowing, not hand speed, so it stays no basis for a "slower" claim. | [S23][S24] |
| 9 | Lab force numbers: "about 4 percent overall, 7 to 8 percent for the cross and lead hook [S24], every punch type [S23]" | OK | Matches the registry (overall about 4.3 percent; left hook about 8, cross about 7). Add "lab" and "not from a bout" if space allows: fatigue came from rowing [S23] or a leg circuit [S24]. | [S23][S24] |
| 10 | Stamina meter with regen per second, three conditions, rest refills | ABSTRACTION | Covered by the existing meter label. No source gives energy cost per punch or recovery rate within a round. Rest between rounds (1 minute) is sourced elsewhere and belongs to F10. | [S21][S23][S24][S25] |
| 11 | Stat gives `perStatPointShare` of max stamina; both boxers share costs | ABSTRACTION | Existing labels are present and honest. | none |
| 12 | Game pace: a masher tires in about 5 to 6 seconds (AC-F1-4, design notes) | ABSTRACTION | Not labelled in the spec. Real elite amateurs threw about 20 to 21 punches per minute [S17][S18]; a game masher throws many times that. Costs are tuned to the game's pace, not to real output. Add one line (below) or rely on the line now in bout-structure.md. | [S17][S18] |
| 13 | Pillar 1 "manages stamina beats spams punches", "patient play pays" | OK | A design aim, not a boxing claim. Do not back it with a boxing statement: [S25] found total punches did not separate winners from losers; accuracy and fewer air punches did. | [S25] |
| 14 | R5 "a punch can always be thrown, even at 0" | ABSTRACTION | Supported only as far as: elite output stayed about constant across rounds [S25]. A real boxer at true exhaustion is not tested by any source. Existing label in the architecture covers it; keep the wording "supports", never "real boxers can always punch". | [S25] |

## Answers to the Producer's four questions
1. Yes, acceptable as a labelled abstraction. No wording in the spec, Playtest checklist or data comment says tired boxers punch slower. Fix only the label text (row 3) and the "speed" sentence (row 8).
2. The label exists and is honest. Make it follow the standard "instead of" form (row 4).
3. TIRED and EXHAUSTED are fine (row 7).
4. Other unlabelled claims: cost ordering and slip cost (row 5), the [S25] guard-drop detail (row 6), the stale work/46 pointer (row 8), and the punch-rate gap (row 12).

## Required wording (exact replacements for the Boxing notes section of the spec)
Replace the sentence "Reviewed in the architecture's claim 9 (work/46/boxing-review.md; lasting note docs/boxing/bout-structure.md). This slice adds no new claim." with:
"Reviewed in the architecture's claim 9; lasting note: docs/boxing/bout-structure.md. This slice adds no new claim."

Replace the first bullet's second sentence ("Punch speed was not measured ...") with:
"Fist speed was not measured in either [S23][S24]; [S23] also reports a longer time to reach given force levels after fatigue, which is force build-up after a rowing task, not hand speed. So nothing in the game, the HUD text, the tips or the playtest wording says a tired boxer punches slower."

Replace the second bullet with:
"In real elite amateur bouts, punch volume stayed about the same over three rounds while rated fatigue rose every round, and guard-drop time rose from round 1 to round 2 (the authors say this may be pacing) [S25]. That supports 'a punch can always be thrown' and the later guard droop cue (F8)."

Replace the first GAMEPLAY ABSTRACTION line with two lines:
"GAMEPLAY ABSTRACTION: `tiredDamageMult` and `exhaustedDamageMult` (applied from F2) are exaggerated versions of the measured force loss of a few percent [S23][S24] — the player must feel stamina."
"GAMEPLAY ABSTRACTION: Tired and Exhausted add Startup frames, but no allowed source measured any fatigue effect on punch speed [S23][S24] — a game-only penalty so a spent boxer is visibly slower to start; it is not a boxing claim."

Replace the meter line with:
"GAMEPLAY ABSTRACTION: a stamina meter with fixed costs per action (heavier punches cost more, slips cost too, by design) and a regen per second instead of the unmeasured energy a real boxer spends [S23][S24][S25] — a readable pacing resource (pillar 1)."

Replace the guard line with:
"GAMEPLAY ABSTRACTION: the guard recovers stamina at `guardRegenMult` of the normal rate and a blocked punch costs `costs.blockedHit` instead of any measured energy cost of guarding (no allowed source found; [S25] only shows guard-drop time rising with rated fatigue) — makes holding the guard a trade-off instead of free safety."

Add one line (optional if the designer prefers; the same line is already in the lasting note):
"GAMEPLAY ABSTRACTION: a button-masher throws about a punch per second or more and tires in seconds, while real elite amateurs threw about 20 to 21 punches a minute [S17][S18] — costs are scaled to the game's pace, not to real output."

Optional, same reasoning (data comment, designer's block): in the fight-feel.json stamina `_comment`, after "the guard's price is guardRegenMult ... plus blockedHit", add "(both are unsourced game rules, GAMEPLAY ABSTRACTION)".

## Tally
14 rows: OK 4 (rows 2, 7, 9, 13), CHANGE 4 (rows 3, 5, 6, 8), ABSTRACTION 6 (rows 1, 4, 10, 11, 12, 14).

## Questions
None for the client. No claim the design depends on lacks an allowed source: every real-boxing statement in the slice is already covered by [S17][S18][S23][S24][S25], and everything else is labelled as a game rule.
