# Bout structure, knockdowns, scoring and fatigue (topic note)

Added for issue #46 (fight-feel architecture). Sources are in sources.md. Rule numbers and chapter names come from page-reader summaries of the publishers' pages, so treat them as approximate. The professional ABC pages are the ones read; the World Boxing amateur rulebook could not be read as text in this review.

## Summary
- Rounds: the ABC unified rules set 3-minute rounds with a 1-minute rest [S21]. The page does not give the round count. The elite amateur bouts analysed in research had three rounds [S17][S25].
- Scoring: three judges, 10-point must system [S21]. A round goes 10-9 when one boxer is ahead (close to clear), 10-8 when it is extremely one-sided or has one knockdown, 10-7 with two knockdowns, 10-6 at most; 10-10 is very rare [S22]. Judges usually give 2 points for the first knockdown of a round and 1 for each later one [S22]. Blocked punches do not score and judging looks at effect, not only counts [S15][S20]. Judges are told not to be swayed by cuts or swelling alone [S22].
- Knockdown: the other boxer goes to the farthest neutral corner and the referee takes the count; if he leaves the corner the count stops and resumes where it was [S22]. A mandatory eight count follows every knockdown [S21]. There is no standing eight count and no three-knockdown rule in the ABC unified rules [S21]. A knocked-down boxer is not saved by the bell [S21][S22]. A boxer who rises before ten is checked on his condition and gait before the bout goes on [S22]. The referee also stops a bout when a boxer cannot protect himself or it is one-sided [S22].
- Holding: named as one of the three most common fouls [S22]. The sources readable here give no break procedure, no rule about punching on the break and no wording about holding to stop punching. Elite amateurs spend more time in clinches and with the guard down in round 2 than in round 1 (read by the authors as possible pacing) [S25].
- Ropes: the referee is taught to move closer when boxers work near the ropes, and the ropes are kept tight at the top and middle to protect a boxer who falls [S22]. The AIBA manual lists a section on boxing on the ropes and in the corner, but its text was not read [S3].
- Fatigue: lab fatigue lowered punch force by about 4 percent overall, about 7 to 8 percent for the cross and lead hook [S24], and lowered force for every punch type in another study [S23]. Neither study measured punch (fist) speed and neither used a real bout [S23][S24]. One of them reports a longer time to reach given force levels after fatigue [S23]; that is force build-up time after a rowing task, not hand speed, so it is not a basis for "tired boxers punch slower". In real elite bouts the number of punches stayed about constant over three rounds while rated fatigue and guard-drop time rose [S25].
- Accuracy: winners landed a higher share of their punches and threw fewer air punches; punch volume did not separate winners from losers [S25].
- Reach: heavyweight champions had about 3.6 cm longer reach than unsuccessful challengers, an association only [S26].
- Eyes: eye injuries are common in boxing, and a physician's view on a cut carries great weight with the referee [S22]. No allowed source read describes how swelling narrows vision or how seconds treat it between rounds.
- Body punches: they bring the hands down so the head opens [S1][S2]. No allowed source read says body punches drain stamina or slow footwork.

## Game implications
- 10-point must per round, knockdown deductions of about 1 point each and a floor near 10-6 are faithful [S21][S22].
- A three-knockdown KO is not an ABC rule [S21]; present it as a game rule.
- Fatigue that reduces damage a little is faithful; fatigue that slows punches is a game choice [S23][S24]. Keeping punches always available matches real output staying constant [S25].
- Clinching to rest and ending up holding more as rounds pass matches observed behaviour [S25]; the referee-managed break is not sourced here.
- Eye swelling, body-shot fatigue, ropes pressure and corner treatment are design features without a readable allowed source; label them as such.

GAMEPLAY ABSTRACTION: a boxer reaches 0 health and is a knockdown or KO instead of a count, a referee or doctor stoppage and a judged finish [S21][S22] — one readable health bar, no referee figure.
GAMEPLAY ABSTRACTION: knockdowns use a rhythm get-up and a faster count instead of a referee's count and fitness check [S21][S22] — short sessions and an earned rise.
GAMEPLAY ABSTRACTION: three knockdowns in a round end the bout instead of the ABC rule that has no three-knockdown limit [S21] — a mercy rule that keeps rounds short.
GAMEPLAY ABSTRACTION: rounds of 90 s with about 10 s corner breaks instead of 3-minute rounds with 1-minute rests [S21] — short sessions.
GAMEPLAY ABSTRACTION: round scoring uses weighted landed punches from one scorer instead of three judges weighing clean punching, defence and tactics [S21][S15][S20][S22] — readable and testable.
GAMEPLAY ABSTRACTION: a clinch cannot be used to punch and ends by timer or key instead of a referee-managed break [S22] — a short, readable reset.
GAMEPLAY ABSTRACTION: fatigue lengthens punch startup and lowers damage by set amounts instead of the measured small force loss, with no measured speed effect [S23][S24] — the player must feel stamina.
GAMEPLAY ABSTRACTION (slice F1, stamina): the damage penalty is an exaggerated version of the measured force loss [S23][S24], but the extra Startup frames have no measured counterpart at all (hand speed was not measured) — a game-only penalty so the player feels stamina.
GAMEPLAY ABSTRACTION (slice F1, stamina): a stamina meter with fixed costs per action (heavier punches cost more, slips cost) and a per-second regen instead of the unmeasured energy a real boxer spends [S23][S24][S25] — a readable pacing resource.
GAMEPLAY ABSTRACTION (slice F1, stamina): holding the guard recovers stamina at a fraction of the normal rate and a blocked punch costs stamina instead of any measured energy cost of guarding (no allowed source found; [S25] only shows guard-drop time rising with rated fatigue) — makes guarding a trade-off, not free safety.
GAMEPLAY ABSTRACTION (slice F1, stamina): a masher can throw about a punch per second or more and tires in seconds, while real elite amateurs threw about 20 to 21 punches a minute [S17][S18] — stamina costs are scaled to the game's pace and 90-second rounds, not to real output.
