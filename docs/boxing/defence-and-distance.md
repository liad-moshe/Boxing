# Defence, distance and pace (topic note)

Added for issue #35 (AI opponent). Sources are in sources.md. Section and page numbers are approximate (read via text conversions of the publisher PDFs).

## Summary
- Guard: lead hand up near eye or shoulder height, rear hand near the chin or collarbone, chin tucked behind the lead shoulder, elbows tucked over the ribs [S1][S3]. Against head punches the manuals teach catches, blocks and parries with the glove or forearm [S1][S3]; against body punches the elbow block, with a body turn [S1][S3]. Covering up with gloves, forearms and elbows is the last resort against a flurry [S1].
- Scoring: a blow scores only if it connects cleanly on the target area (head and torso) with the knuckle part of the glove [S20]. The ABC judges' handbook treats blocked or deflected punches and contact on the arms as defended and not scoring [S15]. The World Boxing text does not name blocked punches; the exclusion follows from its target-area and knuckle-surface conditions [S20]. Judges also credit defence (blocking, slipping, weaving, parrying, footwork) as part of technical and tactical superiority [S20].
- Slip: taught against straight punches to the head, with the side chosen against the incoming punch (front-foot side against a jab, rear-foot side against a straight power punch); the wrong side exposes the boxer to the other hand [S2][S19]. Defence is followed by a counter, for example a lead hook after slipping a jab [S2][S19][S3]. Against hooks the manuals teach a block, a rotary duck or rotation; no allowed source says a slip never works against a hook [S2][S3].
- Step back: slide the rear foot back, move just out of reach, return into range once the punch has fallen short; listed as a defence against straight punches and uppercuts [S2][S3][S19]. After punching the boxer returns to the stance, and adjusts the range after a combination [S1][S19]. No allowed source states a rule "reset the distance after an exchange".
- Jab and range: the lead straight is taught to find and maintain the range, to measure distance and to disrupt the opponent's action, for example by landing before an incoming lead hook [S3][S19][S2]. Its success depends on distance, timing and deception [S1]. No allowed source says it "stops an opponent coming in".
- Body then head: the body jab is taught to bring the hands down and expose the head [S1]; keep hitting the body until the hands drop, then go to the head [S2].
- Combinations: one-two (jab, then rear straight to the head) [S1][S3]; body jab then rear straight to the head is a two-punch example in [S3]; the Boxing Canada beginner manual teaches body jab then jab to the head [S1].
- Pace: elite amateurs throw about 20 punches per minute (Olympic bouts) and about 21 (World Championships) [S17][S18]; the abstracts do not separate thrown from landed, and give 2.5 and 3.6 defensive movements per minute without a definition [S17][S18].

## Range bands and reach (added for issue #53, slice F3)
- Range: stepping just out of reach and returning is a taught defence, and the jab is taught to find and keep the range [S2][S3][S19]. Elite amateur bouts show long-range straight punching and short-range hooking as distinct ways of working [S18]. No allowed source gives distances in metres, named range bands, or any recovery of stamina by moving away.
- Reach: heavyweight world-title champions (1889 to 2019) averaged about 3.6 cm more reach than the challengers as a group, from media-archive figures; an observational group-mean association in one weight class, with no stated way reach was measured and no per-boxer effect [S26][S30]. It does not show that reach wins fights, and it gives no basis for a percentage or for converting arm span into punching distance.
- Style labels ("out-boxer", "slugger") are not defined in any allowed source read for this project; they are fictional character flavour in the game, not claims.

GAMEPLAY ABSTRACTION: three named range bands with fixed metre thresholds and a hysteresis lag instead of continuous distance [S2][S3][S19][S18] — readable states for the camera and later rules.
GAMEPLAY ABSTRACTION: a boxer out of range who is not punching regains stamina faster instead of a sourced recovery rule (none exists in the allowed sources; [S23][S24][S25] cover fatigue effects only) — a readable game reason to step out.
GAMEPLAY ABSTRACTION: the reach stat scales punch reach by a small fixed share per point instead of a measured arm span [S26][S30] — makes the stat count without deciding fights; the edge is set in centimetres of the same size as the champions' group average, a tuning value.

## Misses and counters (added for issue #55, slice F4)
- Counter after a block or parry: taught, not only after a slip or step back. Examples are a straight punch after a forearm or elbow block of a straight punch, and a jab after blocking a lead hook (Tables 7.10 and 7.11, printed pages 106 and 107), and a parry that leaves the jabber open to a counter (pages 34 and 35) [S2]. Checked in the publisher PDF on 2026-12-25.
- Jab: it can be countered too; the manual teaches several counters against it [S2].
- No source in the registry read for this slice gives a vulnerability window in time, a damage bonus for a counter or a measured cost of a missed punch.

GAMEPLAY ABSTRACTION: a missed power punch gets fixed extra Recovery and a stamina cost instead of a measured cost of a miss (coaches teach returning to a balanced stance after punching [S19]) — a readable price for wild punches.
GAMEPLAY ABSTRACTION: a hit in a fixed window gets a damage, reaction and points bonus instead of any measured counter effect (none in the registry) — makes timing pay visibly.
GAMEPLAY ABSTRACTION: the jab is exempt from both windows instead of being open to counters like other punches [S2] — it stays the safe probe.
GAMEPLAY ABSTRACTION: a blocked power punch opens no Counter window instead of allowing the counter after a block [S2] — one lesson: make him miss.
GAMEPLAY ABSTRACTION: the CPU punishes a miss by a fixed delay and a chance instead of recognising the chance to counter [S2] — forgiving and testable.

## Game implications
- A CPU that throws one plan (1 to 2 punches) every 2.5 to 3.5 s is at about 23 to 32 punches per minute with the shipped weights: slightly above the elite average, so its forgiveness must come from the tell, the cooldown and the back-off, not from a low punch count.
- The rule that a guard blocks head punches only is a simplification: a real guard also stops body punches with elbows and forearms [S1][S3]. The body-punch counter to a guarding CPU is a game choice (spec QUESTION C4), not a boxing fact.
- The rule that a slip evades every jab and cross to the head is a simplification of side-dependent slipping [S2][S19].

GAMEPLAY ABSTRACTION: a held guard blocks every head punch and no body punch instead of gloves and forearms for the head and elbows for the body [S1][S3] — one readable rule, a clear counter to a guarding CPU.
GAMEPLAY ABSTRACTION: a slip evades every jab and cross to the head on either side instead of a side chosen against the punch [S2][S19] — two slip keys and a side-on camera.
GAMEPLAY ABSTRACTION: the CPU holds still for a fixed tell before each attack instead of disguising it with feints and rhythm [S1][S3] — a readable warning for a forgiving default.
GAMEPLAY ABSTRACTION: the CPU backs off after every plan instead of choosing when to step back or reset the range [S3][S19] — readable rhythm for a new player.
GAMEPLAY ABSTRACTION: the CPU's punch rate and defence chances are forgiving tuning values instead of the measured activity of elite bouts [S17][S18] — tuned for a new player.
