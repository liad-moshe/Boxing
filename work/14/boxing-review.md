# Boxing review: task 14, boxer footwork (docs/specs/boxer-footwork.md)

Reviewer: boxing-consultant. Sources are in docs/boxing/sources.md. Section and page numbers come from a text conversion of the publisher PDFs and are approximate. No new registry rows were needed: S1, S2, S3, S8 and S10 cover the claims. Re-read 2026-11-30.

Verdict key: OK = supported. CHANGE = the spec or tuning should be corrected. ABSTRACTION = the game deliberately differs, or the number has no source (these are logged as GAMEPLAY ABSTRACTION lines below).

## Findings

| # | Spec item (claim) | Verdict | Note | Sources |
|---|---|---|---|---|
| 1a | Stance: knees slightly bent, weight on the balls of the feet, feet about shoulder width, rear heel already raised, feet about 45 degrees to the opponent | OK | Consistent across three coach-education manuals. Note: the rear heel is raised in the normal stance, not only on the cross (see 4). Too wide a stance restricts movement; both heels flat is listed as a fault. | [S1][S2][S3] |
| 1b | Boxers keep a light rhythmic bounce | CHANGE (soften) | Bouncing on the balls of the feet is taught (described as rising and dropping, like skipping rope) in the USA-school chapter of the AIBA manual, and other schools describe rhythmic pendulum or shuttle steps. It is not universal: the Boxing Canada manuals teach sliding with bent knees and say not to hop. Spec wording should say "many boxers/schools bounce", not "boxers keep". Fine to keep bounce as a visual style. | [S3][S1][S2] |
| 2a | Forward: lead foot steps first, rear follows; back: rear foot steps first | OK | Matches both manuals. AIBA states the general rule: the foot nearest the direction of travel moves first. Boxing Canada: advance = push off rear foot, lead slides forward, rear comes up; retreat = push off front foot, rear slides back, front resets. | [S3 s2.5.2][S1 s5.2][S2 Table 2.4] |
| 2b | Feet never closed or crossed, stance width kept | OK | Crossing the feet or breaking stance is a listed fault; the manual says the feet must not cross or come together while stepping. Spacing returns to shoulder width after each step. | [S1 s5.2][S2 Table 2.4][S3 s2.5.2] |
| 2c | Swinging foot lifts 0.04 H (about 7 cm at 1.8 m) | ABSTRACTION | Real shuffle is a slide: short steps, one foot on the floor all the time, "do not hop" (Boxing Canada). A visible lift is for the side-on camera. (Russian-school "shuttle" hops exist, but are a separate technique.) | [S1][S2][S3] |
| 2d | `walkBobH` 0.012 H: hips bob twice per cycle while stepping | CHANGE (minor) | The manuals teach sliding with bent knees, not bouncing, while travelling, so a vertical bob while stepping runs against the teaching. Suggest lowering it (the developer can tune within the spec's 30 percent, or to zero if it reads fine). Optional, visual only. | [S1 s5.1] |
| 3a | A shuffle step is "one short step"; stance gap widens by d = 0.4 m at mid-cycle | CHANGE (flag) | Sources say steps are short and the feet must neither sit together nor spread too far; no step length in metres is given anywhere I could read. Widening the gap by 0.4 m is about a shoulder width, so at mid-cycle the stance is roughly twice its normal width, which is "too wide" by the manuals' standard. Reducing d narrows the gap but raises cadence (see 3b); this is a designer trade-off, not a boxing fact. See "Tuning review". | [S1][S2][S3] |
| 3b | Cadence about 4 cycles per second (8 foot steps per second) at 1.6 m/s | ABSTRACTION (unsourced) | No Tier 1-3 source gives boxing step cadence or shuffle speed; searches of the peer-reviewed literature found none. I cannot call 4 Hz real. It is very likely faster than a sustained real shuffle (my judgement, not a source), and it follows only from the existing walk speed (1.6 m/s) and d. Treat as a readability tuning value. | none (see QUESTIONS) |
| 4a | Cross: rear foot pivots on its ball | OK | The rear leg drives the rotation and the rear heel pivots close to the floor; the rear foot turning toward the target is described for the straight rear punch. | [S1 s5.3][S10] |
| 4b | Cross: rear heel lifts 30 degrees | CHANGE | In a real stance the rear heel is already raised, and the pivot happens close to the floor, so the cross adds little extra heel rise. 30 degrees on top of a flat built foot is an exaggeration. Suggest a smaller value (the developer's call; no source gives degrees), or note that the built idle stance should already show a slightly raised rear heel. | [S1 s5.1, s5.3][S2 Table 2.3][S3 s2.5.1] |
| 4c | Cross: hips rotate with the torso | OK | Power from rotating hips and shoulders around the spine, driven from the rear leg. Cross described as relying on hip and torso rotation from the rear leg. Yaw magnitudes (40 degrees foot, 0.6 x 25 degrees pelvis) have no source: tuning. | [S1 s5.3][S10] |
| 4d | Cross: weight moves onto the lead leg | OK (with caveat) | The AIBA manual says to shift weight onto the lead leg for the rear-hand straight punch. One study of 15 elite and 8 junior amateurs found the cross is the only punch with a front/rear ground-force imbalance, about 61 percent front for elites, but the spread is large (SD about 25 points) and an elite-boxer force-plate study found higher rear-leg force on the cross than the jab. So "weight onto the lead leg while the rear leg drives" is right; do not present it as a clean transfer. | [S3 s2.5.3 p43][S8][S7] |
| 5a | Jab: weight moves toward the lead leg, hips slightly forward | OK | AIBA: shift weight from rear leg to lead leg on the lead straight punch. The jab relies mainly on a front-leg push with only slight torso involvement. Hip shift magnitudes are tuning. | [S3 s2.5.3 p42][S10] |
| 5b | Jab: feet stay in place, no step | ABSTRACTION | Real jab is often thrown with the lead foot sliding forward just before landing (pendulum step or step-in); at the same time the manuals say both feet must be planted at the moment of impact. Coaches also describe stepping in with the jab. | [S1 s5.2, s5.4][S9] |
| 6 | Slip: knees bend, weight moves toward the slip side, feet stay planted | OK (partly) | Slip is a move toward one side with bent knees, head kept on the opponent; ducking, rotation and swaying are taught with the feet planted. In real boxing the slip also includes trunk rotation, and Boxing Canada describes the slip toward the lead-foot side as shifting weight forward; the game uses a pure sideways hip shift and slips to either side. Note the AIBA manual does not use the word "slip". | [S2 s3.13][S3 s2.5.4][S1] |
| 7a | Guard lowers the stance a little | ABSTRACTION | No source says that raising the guard lowers the stance. Coaches teach a stable, knee-bent stance and a lower centre of gravity for stability; "keep the body low" is advice against specific opponents. The 0.02 H crouch is a visual cue that guard is "on". | [S2 s3.2][S3 p77] |
| 7b | Guard reduces the bounce | ABSTRACTION | Unsourced. No manual links guard to bounce. Visual choice only. | none |
| 8 | Orthodox and southpaw do the same footwork mirrored, by lead/rear role | OK | Southpaw is the mirror of orthodox: right hand and foot lead, jab remains the lead hand and cross the rear hand. The AIBA manual gives mirrored side-step sequences per stance. One caution: the spec's choice that slip sideways offsets are not mirrored (they follow the boxer's own side) is right; the slip is a side chosen by the boxer. | [S10][S3 s2.5.2] |

Counts: OK 9 (1a, 2a, 2b, 4a, 4c, 4d, 5a, 6, 8), CHANGE 4 (1b wording, 2d, 3a, 4b), ABSTRACTION 6 (2c, 3b, 5b, 7a, 7b, plus the all-amplitude exaggeration below).

## Tuning review (data/balance/footwork.json)

| Value | Assessment |
|---|---|
| `step.cycleDistanceM` 0.4 and 4 cycles/s at 1.6 m/s | No source for either number. Both follow from one pair: walk speed (fixed, out of scope) and d. The tension is real: small d means a narrow gap widening but a very fast foot cadence; large d means a calm cadence but a stance that widens a lot. If the designer wants to calm the cadence (about 2.7 cycles/s needs d about 0.6 m; about 2 cycles/s needs 0.8 m) without widening the stance too much, the Core function could cap the mid-cycle gap increase below d (e.g. both feet move together in the second half). That is a design choice to hand back to the designer. |
| `idle.bounceH` 0.012 (about 2 cm), period 36 ticks (0.6 s, about 1.7 Hz) | No source gives bounce size or rate. Small and slow enough to read as relaxed. Keep, mark as abstraction. |
| `step.liftH` 0.04 | Exaggerated versus a sliding shuffle (see 2c). Acceptable if the foot never looks like a hop; developer may lower toward 0.03. |
| `step.walkBobH` 0.012 | See 2d: consider lowering. |
| `cross.rearHeelLiftDeg` 30 | See 4b: lower it, or build a slightly raised rear heel into the idle stance and keep the pivot near the floor. |
| `cross.rearFootPivotDeg` 40, `hipTurnShare` 0.6 | No source for the angles. Direction (rear foot and hips turn toward the target) is right. Tuning. |
| `jab`, `slip`, `guard` amplitudes | Directions are right (weight forward on jab, toward the slip side on a slip). Sizes unsourced. Tuning. |

## GAMEPLAY ABSTRACTION lines (to carry into the spec's list)

GAMEPLAY ABSTRACTION: the swinging foot lifts about 7 cm in a clear step instead of a low slide where one foot stays on the floor [S1][S2][S3] — readability from the side-on camera.
GAMEPLAY ABSTRACTION: the jab and cross are thrown without a step instead of the lead foot sliding or stepping in with the punch [S1][S9] — committed moves and simple controls (already in the spec).
GAMEPLAY ABSTRACTION: shuffle cadence (about 4 per second) and step length (0.4 m) are tuning values instead of measured footwork, because no source gives them — they follow the existing 1.6 m/s walk speed.
GAMEPLAY ABSTRACTION: guard crouches the stance slightly and calms the bounce instead of keeping one unchanged stance [S2][S3] — a visible cue that guard is on.
GAMEPLAY ABSTRACTION: the slip is a pure sideways hip shift with the knee bending instead of a slip that also rotates the trunk [S2][S3] — simple, readable animation.
GAMEPLAY ABSTRACTION: all amplitudes (bounce, lift, shifts, pivots, heel lift) are exaggerated and unmeasured instead of real values — readability (the spec already says this).

## Citations used

- [S1] Boxing Canada, Instruction-Beginners reference material, 2024: stance (s5.1), footwork (s5.2), straight punch mechanics (s5.3), jab (s5.4).
- [S2] Boxing Canada, Competition Introduction, v1.8: stance and footwork tables (Tables 2.3, 2.4, pp 27-29), balance (s3.2), slip and duck (s3.13, s3.15).
- [S3] AIBA Coaches Manual, 2019 web edition: stance (s2.5.1), steps (s2.5.2), punch weight shifts (s2.5.3), defence (s2.5.4), USA-school bouncing (s5.3).
- [S7] Mosler et al. 2024: rear cross has higher ground force than jab.
- [S8] Dinu and Louis 2020: cross front/rear force split (60.6 vs 39.4 percent, elites).
- [S9] Britton et al. 2025: coaches' view that punching is whole-body and the jab can step in.
- [S10] Kacprzak et al. 2026: orthodox/southpaw definition, hip and torso rotation in the cross.

## Limits of this review

- S1, S2 and S3 were read through a text conversion of the publisher PDFs (a third-party converter), only the first part of S2 and S3 chapters 5.1-5.4, so they may contain footwork material I did not see.
- The two Fédération québécoise de boxe olympique coach manuals (provincial federation) were found but could not be read here, so they are not registered.
- No step cadence, step length or bounce amplitude could be sourced.

QUESTIONS (none for the client that block the task):
1. Cadence and step length are unsourced. The designer may keep them as abstractions, or the client may prefer a calmer shuffle (larger d or a gap cap).
