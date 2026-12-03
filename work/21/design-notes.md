# Design notes, task 21

## Playtest fix (PR #23): combos must stack on the running reaction

Client: in a one-two or a cross then a jab, the struck boxer is already back to neutral when the second punch lands, so the second hit looks like a fresh bounce.

### Tick gaps between the two contacts (from data/balance/player-moves.json)
Conventions (checked in `PlayerFighter`): a press on tick P starts the move with move tick 1 on tick P; Contact is on the first Active tick = tick P + startupFrames; the jab can be cancelled into the cross from its first Recovery tick = P + startup + active (9 for the jab), and the cross cancels into nothing, so a jab after a cross can start on tick P + totalFrames (26) at the earliest. A press during Startup or Active is ignored (no buffer). 60 ticks = 1 s.

| Case | Second press after first press | Gap between contacts (ticks / s) | Old reaction left at the 2nd contact | New reaction left at the 2nd contact |
|---|---|---|---|---|
| (a) jab then cross, cancelled as early as possible | 9 ticks (0.15 s) | 3 + 8 = 11 (0.18 s) | jab 68 % | jab 90 % |
| (b) jab then cross, natural pace (press 0.15 to 0.3 s after the jab press) | 9 to 18 ticks | 11 to 20 (0.18 to 0.33 s) | jab 68 % down to 1 % (about 32 % at g=15, 1 % at g=20) | jab 90 % down to 44 % (72 % at g=15) |
| (c) cross then jab, jab pressed the first tick the cross is over | 26 ticks (0.43 s) | 26 + 6 - 8 = 24 (0.40 s) | cross 14 % (last 5 ticks) | cross 82 % |
| (d) cross then jab, natural pace (0.15 to 0.3 s after the cross is over) | 35 to 44 ticks | 33 to 42 (0.55 to 0.70 s) | cross 0 % (reaction ended after 29 ticks) | cross 53 % at g=33, 24 % at g=42 |

Old lengths: jab 4+1+16 = 21 ticks, cross 6+2+21 = 29 ticks. The old jab covers (a) and the early half of (b); the old cross misses (c) almost and (d) entirely. That matches the client report, especially for cross then jab.

Percent = amount as a share of the first punch's own peak, same for all four channels (one envelope). Formula: peak held until attack+hold, then 1 - smoothstep((t - attack - hold) / return).

### New numbers (peaks, attackFrames and every stack number unchanged)
| | attack | hold | return | total | lone settle to exactly 0 | below 10 % of peak after |
|---|---|---|---|---|---|---|
| jab old | 4 | 1 | 16 | 21 | 0.35 s | about 0.30 s |
| jab new | 4 | 2 | 26 | 32 | 0.53 s | about 0.45 s |
| cross old | 6 | 2 | 21 | 29 | 0.48 s | about 0.40 s |
| cross new | 6 | 6 | 44 | 56 | 0.93 s | about 0.79 s |

Rule used to choose them: at every g of (a) to (d) the first reaction must still be at least 20 percent of its peak (about 4 degrees of head pitch for a cross, 2.4 for a jab; about 1.6 degrees of torso lean for a cross). Below that a smoothstep tail is flat and reads as "already neutral". The weakest spots are g=42 for the cross (24 %) and g=20 for the jab (44 %). This became AC18 (test thresholds 20 %, and ceilings of 36 and 60 ticks for the lone settle, so nobody can lengthen it into a wobble later).

### Why the lone hit still looks natural (GAMEPLAY ABSTRACTION, no source)
No allowed source gives recovery time (boxing review: it is tuning). The shape is the same smoothstep (zero speed at both ends), so a longer return makes the end of the ease slower and calmer, not a wobble: there is no overshoot and no oscillation. The cross is the heavy punch: a visible settle of about 0.8 s and a full stop at 0.93 s. The jab, 0.53 s. The cross is now about 1.75 times the jab in duration (was 1.4); the validated rule "every cross frame count is at least the jab's" still holds.

### Stack cap and the head ceiling
Unchanged. Stacking now happens more often (a bigger residual `a`), but the new peak is still min(a + that punch's peak, stackCapShare x cross peak), so the cap bounds any number of hits and the cap pose is the same as before: Ghost stays at 0.242 of the 0.25 `maxHeadDisplacementM` ceiling. No ceiling change needed. A one-two now reaches the cap on most gaps (jab residual 0.9 x 12 + 20 = 30.8 degrees against the 26 cap), which was already the case at the old (a) gap (28 against 26). The cost: the cross after a jab often adds less than its full peak, because it is capped; that is the intended "adds to but is bounded by" look.

Side effect on yaw to be aware of (not a bug): in a real one-two the jab turns the face one way and the cross the other (different gloves). The two yaw channels are signed-summed, so with more jab residual left the net face turn at the cross is smaller than a lone cross's (for example +4 from the jab and -8 from the cross gives -4). Pitch, torso and rock back are the channels that stack, and those are what the client asked to see. If the client dislikes the smaller yaw swing, the fix is a code change (yaw channels reset on a glove change), not data.

### What could go wrong (for developer and QA)
- Tests pinning the old numbers: see the report (HitReactionTuningTests shipped-numbers test). Other tests read the numbers from the JSON and should pass; the Godot smoke (SmokeContact) waits attack+hold+return+8 frames after each punch, so it runs longer but should pass.
- AC7: a punch thrown at a struck surface that is still displaced by a bigger, longer-lasting reaction (jab then cross at the cross's longest reach 1.25 m): the glove may stop short of the surface at the caps (the spec allows a capped plan, never inside). The existing AC7 test samples the first 12 ticks of each reaction, which did not change; QA should check the jab-then-cross at the longest gap in the smoke or by a sweep with the new residuals.
- Double jab (jab then jab): not in the client's cases. The jab cannot cancel into a jab, so the second jab contact is 18 + d ticks after the first (d = delay after the jab is over). New jab still has 56 % at g=18 and 23 % at g=24, so it stacks for a quick double jab and loses it for a relaxed one (g above about 25). Not covered by AC18 on purpose (it would make the jab reaction longer than 0.6 s).

### Alternatives considered
1. Only lengthen the cross (leave the jab): fails (b) at the slow end (jab residual 1 % at g=20).
2. Long `holdFrames` instead of a long `returnFrames`: a frozen peak pose for 0.5 s or more reads as a stuck animation; rejected. Hold 6 ticks (0.1 s) for the cross only, enough to give the heavy hit a beat.
3. A shorter cross return (36 with hold 6, total 48 ticks, 0.8 s): lone cross is calmer, but g=42 falls to 7 % (case (d) late end fails) and g=33 to 38 %. Fallback if the client finds the lone cross lingers: return 36 and accept that a cross then a jab pressed more than about 0.2 s after the cross is over no longer stacks.
4. Change the stack rule (for example a "second hit refreshes the first reaction's timer" rule): needs code and changes AC10; not needed because the data fix is enough.
5. Raise `stackCapShare` or `maxHeadDisplacementM` to give a combo more room: rejected, the opponent is already near the frame margin at the cap (0.242 of 0.25).

### QUESTION for the client (optional, not blocking)
A lone cross now takes about 0.9 s to settle fully (about 0.8 s to look back at guard). If that feels sluggish in the retest, say so; the fallback is cross return 36 (alternative 3). A relaxed double jab stacking is not covered; say if you want it.
