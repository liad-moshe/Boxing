# Boxing review, task 27 (issue #27): punch variety, combinations, faster pace

Reviewer: boxing-consultant. Spec reviewed: docs/specs/punch-variety-and-pace.md (DRAFT). Data read: data/balance/player-moves.json, hit-reaction.json.
Verdicts: CONFIRMED / CORRECT AS (true with a wording or data change) / ABSTRACTION (nothing citable; keep the GAMEPLAY ABSTRACTION line).
Source note: S1, S2, S3 were re-read this session through a plain-text conversion of the publisher PDFs (page numbers approximate). The Boxing Canada Competition Introduction manual [S2] carries the same chapter 3 as the 2016 Club Coach reference material (Boxing Canada, Version 1.7, which names the High Performance Director and one M.Sc. contributor), so [S2] is cited for the hook, uppercut and combination pages.

## Summary table
| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| B1a | Hook = bent-arm, side-to-target punch | CONFIRMED | Elbow about 90 degrees in both manuals; measured impact elbow about 115 degrees (hook), about 100 degrees (uppercut, rear hand). Spec `bentArmMinElbowDeg` 35 (max opening 145) is consistent. | [S2][S3][S8] |
| B1b | Torso-turn direction (lead hook opposite to the cross, rear hook same) | ABSTRACTION | No allowed source states a direction I can read unambiguously. [S3] wording is ambiguous (see B1). Keep as a visual rule. | [S3][S8] |
| B1c | Torso-turn sizes (rear hook 30 > cross 25 > lead hook 20 > uppercuts) | ABSTRACTION | Sources disagree on how large hook and uppercut rotation is; no angles. | [S3][S8][S10] |
| B1d | Uppercut: rises, aimed at chin or body; body uppercut taught? | CONFIRMED | Lead and rear uppercuts to head (chin) and to body are all described in [S3]; rear uppercut to chin or body in [S2]. | [S2][S3] |
| B1e | Reach order straights > hooks > uppercuts | CONFIRMED | Straights long range, hooks medium, uppercuts short (to medium). Data order (0.90/0.95/0.95/1.00 vs 1.10/1.25) agrees. | [S3] |
| B2a | One-Two | CONFIRMED | Named "The One Two" in [S1]; also [S3] 2-punch example. | [S1][S3] |
| B2b | Double Jab | CONFIRMED | | [S1] |
| B2c | Double Jab, Cross | CONFIRMED | | [S1][S3] |
| B2d | Body Jab, Cross Upstairs | CORRECT AS | Sequence is in [S3] (lead straight body, rear straight head). "Upstairs" is gym slang, not in any allowed source: rename. | [S3] |
| B2e | One-Two-Jab | CONFIRMED | [S3] 3-punch example (head targets). | [S3] |
| B2f | Jab, Hook | CORRECT AS | [S2] teaches jab, forward step, lead hook; step is not modelled (abstraction). | [S2] |
| B2g | One-Two-Hook | CONFIRMED | [S2] "first basic three-punch combination"; [S3] 3-punch example. | [S2][S3] |
| B2h | One-Two-Hook-Cross (4 punches) | CHANGE | No allowed source lists a 4-punch combination; sourced examples are 2 and 3 punches. | [S2][S3] |
| B2i | Hook, Cross | CONFIRMED | [S3] 2-punch example (lead hook head, rear straight head). | [S3] |
| B2j | Cross-Hook-Cross | CHANGE | Not in any allowed source (only gym blogs, rejected). Drop, or label game-invented. | none |
| B2k | Double Hook, Body and Head | CONFIRMED | [S2] names "double hook": lead hook to body then lead hook to head. | [S2] |
| B2l | Jab, Rear Uppercut, Hook, Cross (4 punches) | CHANGE | Not sourced; 4 punches. Replace (see B2). | [S2] |
| B2m | Rear Uppercut, Hook | CORRECT AS | [S2]: rear uppercut to the body, then lead hook to the head (after a slip). Add targets. | [S2] |
| B2n | Numbering 1 jab ... 6 rear uppercut | ABSTRACTION | Not in S1, S2 or S3; only in rejected blogs. Do not state as fact. Keep E2 unbuilt. | [S1][S2][S3] |
| B3 | Hands alternate; lead hand may double; rear never repeats; length | CORRECT AS | Every sourced example alternates except lead-hand doubles (double jab, double hook). The "rear never repeats" rule is not stated anywhere (design rule). Sourced length is 2 to 3 punches; cap 4 is a game rule. | [S1][S2][S3] |
| B4a | Real output vs game pace | ABSTRACTION | Real elite amateur average is about 20 to 21 punches per minute; the game's bursts are far denser. Bursts, not averages, are what read as TV pace. | [S17][S18] |
| B4b | Jab startup 5 ticks (0.083 s) "close to a real throw" | CORRECT AS | Measured throw-to-contact is 0.11 to 0.14 s. Jab 0.083 s is under the range; cross 0.117 s is inside it. Reword. | [S6] |
| B4c | Whole-punch totals 0.23 s (jab) and 0.33 s (cross) | ABSTRACTION | Real whole punch about 0.40 s (cross) to 0.52 s (jab). Already marked; keep. Plausible for a game; not "too slow" by any sourced measure. | [S5][S6] |
| B4d | Slip 24 ticks (0.40 s), evade 0.20 s | ABSTRACTION | No allowed source gives a slip duration. | [S4] |
| B4e | Walk 2.0 m/s | ABSTRACTION | No allowed source for step speed (existing footwork note). | footwork.md |
| B5a | Hook slower than straights | CONFIRMED | | [S4] |
| B5b | Uppercut timing | ABSTRACTION | No allowed source times the uppercut. | [S8] |
| B5c | Uppercut aimed at chin/jaw | CONFIRMED | Head uppercut travels upward to the chin; `aim.uppercutHeadHeightShare` 0.15 above the chin is consistent. | [S2][S3] |
| B6 | Hook turns the head, uppercut tips it back | ABSTRACTION | No allowed source gives head-motion direction. Keep the line. | [S12][S13] |

## B1: hook and uppercut definitions, torso turn
- Hook: both coaching manuals teach it with the elbow bent to about 90 degrees, swung to the target, knuckles facing the target, guard hand kept high [S2][S3]. Lead and rear hooks to head and body are both described in [S3]; [S2] describes only the lead hook (to head and, as a counter, to the body: solar plexus or liver). A peer-reviewed measurement puts the elbow at impact near 115 degrees for the hook and near 100 degrees for the uppercut (rear hand, elite and junior amateurs), and says hook and uppercut involve rotation of the whole body while the cross is mostly forward translation [S8].
- Uppercut: [S3] describes lead and rear uppercuts to the head (arm travels up to the chin) and to the body (forward and slightly up), so a body uppercut IS a taught punch. [S2] teaches the rear uppercut to chin or body as a medium-to-short-range counter, thrown on the retreat. [S2] also notes that the lead-hand hook to the body is sometimes called a lead-hand uppercut, so the names overlap at the body.
- Torso-turn direction: [S3] says each punch turns the body "to the lead side" or "to the rear side", but read with its own vocabulary the jab ("rear side") and cross ("lead side") are opposite, the lead hook ("lead side") and rear hook ("rear side") then come out the other way round from the spec, and the manual is inconsistent elsewhere (a rear-uppercut weight shift contradicts itself). I cannot settle the direction from it, and no other allowed source states it. [S2] only says the lead hook pivots hips and shoulders with the rear side as a hinge. Verdict: the sign rule is a visual convention, not a sourced fact.
- Turn size: [S3] calls hook and uppercut rotation slight and very slight; [S8] says hooks and uppercuts rotate the whole body. No allowed source gives angles. Spec values (rear hook 30 degrees larger than the cross 25) cannot be called realistic.
- Recommended spec change: in the Boxing notes add "hooks and uppercuts are bent-arm punches (about 90 to 115 degrees at impact for hooks, about 100 for uppercuts) [S3][S8]; body uppercuts are taught [S3]". Do not claim the torso-turn direction or size as real; add the two ABSTRACTION lines below.
GAMEPLAY ABSTRACTION: hook and uppercut torso turns use a signed direction and sizes of 10 to 30 degrees instead of the real rotation, which no allowed source gives as a direction or an angle [S3][S8] — readable punch differences from the side-on camera.
- Reach (extra check): straights are the long-range punches, hooks the medium-range, uppercuts the short-range punches [S3]; the data's reach order matches (jab 1.10, cross 1.25 above hooks 0.95 / 1.00 above uppercuts 0.90 / 0.95). Exact metres are tuning values.

## B2: combinations and numbering
Sourced combinations (own wording): [S1] §5.12-5.13 lists Double Jab, jab to head then jab to body, jab to body then jab to head, The One Two, and Double Jab plus straight rear hand. [S3] §2.5.5 lists 2-punch examples (lead straight, rear straight; lead straight body, rear straight head; lead hook head, rear straight head) and 3-punch examples (J,J,C; J,C,J; J head, C body, J head; J,C, lead hook). [S2] §3.9/3.13 lists jab, step, lead hook; double hook (body then head); jab, straight, lead hook (head); jab, straight, lead hook (body); rear uppercut to body then lead hook to head (after a slip); lead hook head, rear uppercut body, lead hook head.
- Keep as is: One-Two, Double Jab, Double Jab, Cross, One-Two-Jab, One-Two-Hook, Hook, Cross, Double Hook.
- Rename: "Body Jab, Cross Upstairs" to "Body Jab, Cross to the Head" (data `jab:body, cross:head` is right). "Double Hook, Body and Head" may become "Double Hook" (the name used in [S2]; the :body/:head suffixes already encode it).
- Jab, Hook: keep; add a note that [S2] teaches it with a forward step.
- Drop or relabel as game-invented: One-Two-Hook-Cross, Cross-Hook-Cross, Jab-Rear Uppercut-Hook-Cross (no allowed source; 4-punch lists do not appear, and the sourced longest is 3).
- Rear Uppercut, Hook: use `rearUppercut:body, leadHook:head` (that is the sourced version, a counter after a slip [S2]).
- Sourced entries that can replace the dropped ones (designer's choice): `leadHook, rearUppercut:body, leadHook` ("lead hook to head, rear uppercut to body, lead hook to head", [S2] p. 53); `jab, cross, leadHook:body` ([S2] p. 49); `jab:head, cross:body, jab:head` ([S3]); `jab:head, jab:body` and `jab:body, jab:head` ([S1]). Names for these are the designer's; the sources give descriptions, not names, except One Two, Double Jab and Double Hook.
- Numbering 1 to 6: not in S1, S2 or S3 (S2 says its combinations are given without numbers). Only rejected gym blogs state it. Do not put it in the spec as a fact; E2 stays unbuilt. "One-Two" is itself sourced by name [S1].
GAMEPLAY ABSTRACTION: combination names are shown for chains that match a table entry whether or not they land instead of real combinations, which are chosen against an opponent and thrown as set-ups [S2][S3] — a visible reward without a scoring system.

## B3: alternation and length
- Every sourced example alternates lead and rear hand, except lead-hand repeats: double jab and J,J,C [S1][S3], double hook [S2]. No example repeats the rear hand. That supports "hands alternate, the lead hand may double", but no source states it as a rule, so keep it as the game's rule, not as a fact. Do not say "the rear hand never follows itself in real boxing".
- Length: the manuals teach 2- and 3-punch combinations [S3][S2]; [S2] adds that only the last one or two punches of a sequence are meant to be thrown at full effort, the first ones set up the opening. [S3] chapter 5 also describes short hook/uppercut series at close range and long straight series at long range. No sourced 4-punch combination: `combo.maxChainLength` 4 is a game cap.
GAMEPLAY ABSTRACTION: a chain cap of 4 with strict alternation (lead hand may double) instead of any sequence a boxer can throw, where taught combinations run 2 to 3 punches [S2][S3] — readability and anti-mash. Reword the existing cancel-matrix abstraction to this.

## B4: pace
- Real output: elite amateur men threw about 20 punches per minute averaged over three rounds (29 Olympic final and semifinal bouts) with about 2.5 defensive movements per minute [S17]; after the 2013 rule changes about 21 punches and 3.6 defensive movements per minute (50 World Championship bouts), with more long-range straight punching [S18]. That is one punch every 3 seconds on average. The TV feel comes from bursts, not from the average.
- Real single-punch times: time to target about 0.11 to 0.14 s for jab and cross; whole punch (out, contact, back) about 0.40 s cross, 0.52 s jab [S6]; delivery time of the jab about 0.4 s [S5]; combination punches are delivered faster than single maximal ones, jab and cross faster than hooks, but the abstract gives no figures [S4].
- Compare to the spec: startups jab 0.083 s (below the 0.11 to 0.14 s range: slightly too fast, not "close"), cross 0.117 s (inside). Whole punches 0.23 s and 0.33 s are about half of real singles, and hooks/uppercuts 0.35 and 0.40 s are close to a real jab total. Judgement from sourced numbers only: nothing is too slow; the totals are faster than any measured whole punch, which the spec already marks. If the designer wants the jab startup inside the measured range, 7 ticks (0.117 s) is the first value that is; that is a design choice, not a boxing requirement.
- Slip: no allowed source gives a slip duration or counter timing (searched). [S4] only says defenders may have more evasion time than earlier thought. [S2][S3] support "counter right after a slip" in kind, not in time.
- Walk 2.0 m/s: no allowed source gives step speed.
- Recommended spec text: change "Startup 0.08 s stays close to a real throw (0.11 to 0.14 s [S6])" to "slightly under"; add one line that real elite amateurs average about 20 to 21 punches per minute [S17][S18], so the game's burst pace is an abstraction.
GAMEPLAY ABSTRACTION: whole-punch totals of 0.23 s and 0.33 s and bursts of four punches in 0.7 s instead of 0.4 to 0.5 s per punch and about 20 punches per minute on average [S6][S17][S18] — the client's request for TV-like pace.
GAMEPLAY ABSTRACTION: slip length (0.40 s, counter from tick 10) and walk speed (2.0 m/s) are tuning values — no allowed source gives them.

## B5: hook and uppercut timing, uppercut target
- Hooks are delivered slower than jab and cross [S4]; hooks 21/24 ticks vs straights 14/20 is consistent in direction.
- No allowed source times the uppercut, so uppercut = hook timing stays an abstraction (the spec already says so). [S8] gives no timing values.
- Chin target: the head uppercut travels upward to the chin [S3], and [S2] names the chin (or body) as the rear uppercut's target. `aim.uppercutHeadHeightShare` 0.15 (chin and jaw) is consistent. Distance: uppercuts are short-range punches [S3], so the shortest reach is right.

## B6: head reaction direction
No allowed source gives the direction of head motion for hooks or uppercuts. [S12] and [S13] give magnitudes (accelerations, speeds) only; [S13] reports peak head speed about 3.1 m/s for a hook and about 2.9 m/s for an uppercut on a dummy head, which supports "uppercut reaction no bigger than cross" in size only. Keep the existing abstraction line unchanged.

## Findings count
Of the 29 table rows: CONFIRMED 12 (B1a, B1d, B1e, B2a, B2b, B2c, B2e, B2g, B2i, B2k, B5a, B5c); CORRECT AS 5 (B2d, B2f, B2m, B3, B4b); CHANGE 3 (B2h, B2j, B2l); ABSTRACTION 9 (B1b, B1c, B2n, B4a, B4c, B4d, B4e, B5b, B6). New registry rows: S17, S18.

## For the designer (not decided here)
Which replacement combos to use; whether to move the jab startup to 7 ticks; whether the four-punch chain cap stays. No client question needed. No NEEDS-CLIENT: every claim the design depends on is either sourced or already an abstraction.
