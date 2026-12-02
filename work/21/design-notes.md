# Design notes: task 21 (landed punches look like real contact)

## Why the glove "covers" the body today (measured from the code and the data)
- A punch moves the glove a fixed `punchExtendH` x H (+ cross extra) and never asks where the opponent is. Gap at contact is anywhere from `minSeparationM` (0.75 m) to the punch's `reachM` (1.10 / 1.25 m), and the player cannot walk during a punch, so the gap is constant for the whole punch.
- Resting glove tip is about 0.22 H + 1.15 x glove radius ahead of the root (about 0.52 m for Anvil). The head front is 0.065 H x headScale ahead of its root (about 0.12 m for both fighters), the torso front 0.275 W (0.165 m Anvil, 0.124 m Ghost). So at gap 0.9 m the old glove ends 0.3 to 0.4 m inside the target. That is the client's complaint.
- At max reach the opposite problem: Anvil (arm 0.45 m built, shorter than Ghost's 0.66 m) cannot reach the head or chest with a straight arm. Estimated shortfall at jab reach 1.10 m: about 0.2 m (Anvil on Ghost), about 0.15 m (Anvil on Anvil). Today's code hides this by stretching the arm about 34 percent and still lands about 5 cm short. Ghost reaches everything without help.
- Hence the reach ladder: shoulder drive, elbow straightening, lean-in (20 degrees gives roughly 14 cm of shoulder travel), then at most 15 percent stretch. My hand estimate for the worst pair (Anvil jabs Ghost at 1.10 m): need shoulder plus arm tip at about 0.985 m; drive about 0.115, lean about 0.14, arm 0.683 x 1.15 = 0.785, total about 1.04 m, so about 5 cm of margin. The developer must confirm with the AC4 sweep; if a pair fails, tune `leanInMaxDeg` (cap 35 in the validator) before raising `maxArmStretch`.

## Alternatives considered
1. **Clamp only (stop the glove at the surface, no reach help).** Smallest diff, but Anvil would float 15 to 20 cm short at long range ("float in front of the surface", which the client asked to avoid). Rejected.
2. **Arm stretch only (cap about 50 percent).** No lean code, but the limbs visibly stretch, against the brief ("limb lengths stay as built"). Kept as the fallback if the Producer wants a smaller diff (cut the lean-in, set `maxArmStretch` about 0.45, relax AC5).
3. **Visual step-in of the whole attacker root.** Would fix reach but slides the feet; breaks the footwork spec ("jab: nothing steps", planted feet) and its smoke checks. Rejected.
4. **Opponent leaning toward the glove.** Wrong physically, rejected.
5. **Strike the opponent's guard gloves (frontmost surface in the lane).** Never overlaps, but it reads as a block (pillar 1: outcomes must be readable) and fails at close range because the resting guards already overlap below about 1.04 m. Rejected. The glove-in-glove look stays as a known limitation; option X3 (open the guard on a hit) is offered at G2.
6. **Push the opponent back (real displacement).** Changes separation and bounds, which the brief forbids. The rock back is an upper-body visual offset only (2 to 5 cm).
7. **Predict landing vs react at the contact tick.** The glove reaches full extension on the last startup tick, one tick before `Contact`. A contact-tick-only fix would snap the glove back. So a read-only `PunchWillLand` (same inequality as the rule) is added to `PlayerFighter`; AC2 proves it agrees with Contact for every gap.
8. **Easing:** linear slew (as `Footwork.Slew`) vs smoothstep. Chose smoothstep for the reaction (nicer on a 3 to 5 tick attack) and the camera spec's AC style (per-tick slope bound 1.5 x peak / frames). Existing glove/lean amounts keep their existing blend curve (no second easing on the glove).
9. **Squash:** the glove node is scaled along its own axis, front kept on the surface. Cheap, no new asset. Declined bigger effects (puff X1, hit-stop X2).

## Decisions I made without a client answer (flagged in the spec)
- Struck part = head / neck / torso at the glove's height, guard gloves excluded (QUESTION 1).
- Camera push-in unchanged.
- Reaction applies to the opponent only (the only boxer that can be hit in M1).
- Numbers shipped in `data/balance/hit-reaction.json` (after the boxing review): jab head 12 deg, cross 20 deg; yaw 4.5 / 8 deg; torso 4 / 8 deg; rock back 0.012 / 0.025 H; jab 4+1+16 ticks (0.35 s), cross 6+2+21 ticks (0.48 s, same total as before, slower attack); stack cap 1.3 x cross; `bodyHitHeadShare` 0.25. My estimate of the head-front displacement at the cross peak is about 17 cm and at the cap about 22 cm, under the 0.25 m test ceiling.

## Decision: chest hit and head snap (escalated by boxing-consultant, decided by the designer)
Question: should a torso hit keep the full head snap? The review finds no allowed source for the response to a body punch, and the head-snap-on-chest-hit is the weakest realism point of the draft.
Options:
1. Keep the full head snap on every hit. Simplest, but a punch to the chest that throws the head back like a face punch looks wrong to anyone who knows boxing.
2. No head motion on a torso hit (share 0). Honest about what is unsourced, but the head would look frozen while the torso leans and rocks, a stiff look at the one case the shorter boxer (Anvil on Ghost) always produces.
3. A smaller head motion on a torso hit (chosen). The head still rides a little with the upper body (a loose head on a leaning torso), the big snap is kept for a hit on the face.
Decision: option 3. New key `reaction.bodyHitHeadShare` (shipped 0.25, valid 0 to 1, so option 2 is one number away). Head and Neck hits use 1; Torso uses the share; the torso lean and rock back are not scaled (a hit on the chest moves the upper body at least as much as one on the face, and we cannot source a different amount). The share is the same for jab and cross and for both stances. Reaction input gains the struck part (already known from the contact plan, AC3). Stacking uses the scaled head peak and the cap stays relative to the cross's full peak. Tests: AC1 (validation), AC8/AC10/AC14 (scaled), new AC17 (head share, share 0, part passed from the plan). Marker added to the spec: the lean and rock back are the same on head and chest hits and the head differs by a fixed share, with no allowed source for a body-punch response [S12][S13]. This keeps the game honest and costs about 20 lines. If the client wants the head frozen on body hits, set the key to 0; no code change.

## Boxing review applied (work/21/boxing-review.md)
- Numbers: cross.attackFrames 5 to 6 (6 shipped, returnFrames 21 so the total stays 29 ticks); jab.attackFrames stays 4 (range 3 to 5); jab yaw 3 to 4.5 and cross yaw 9 to 8 (ratio 1.8, in line with the other amounts); leanInMaxDeg stays 20 as the starting ceiling and the developer shrinks it toward 12 only as far as the AC4 sweep passes. My estimate in the earlier note was only about 5 cm of margin at 20 degrees for the worst pair, so I do not expect 12 to pass; the sweep decides.
- Markers: added the missing ones (head/chest same reaction with head share, mirrored stances, stacking and cap, fixed punch height, guard ignored with [S15]) and reworded the reaction ([S12][S13]), lean and stretch ([S9][S1][S3][S10], stand-in for the step, limbs do not stretch) and squash ([S7][S14]) markers.
- Boxing notes: added the S12 to S15 facts (about 58 g, about 6300 rad/s2, about 3 m/s, scoring zone, contact times).

## Q1 (client): glove-in-glove, with the reviewer's view
Reviewer: in real boxing a landed punch cannot go through a raised glove; it would be a block (no hit) or the guard is open or shifted [S15]. So opening the opponent's guard on a hit (extra X3) is the more faithful look; the current limitation is purely visual. It is a game-design and cost call, so it stays the client's. My view: X3 adds posing of the opponent's arms through the arm solve and starts before the contact tick, which is more code and more risk; it is not needed for the "glove stops on the body" request. Default: not built; the spec keeps the limitation written down and the question open. Q2 (X1 impact puff) default off, unchanged.

## Size and scope warning (for the Producer)
Systems touched: (1) Core contact plan and reaction logic plus tuning, (2) `FighterAnimator` pose inputs, (3) `FightController` and `OpponentController` wiring. That is exactly three. Estimate: about 270 to 370 production lines (about 20 more for the struck-part input and head share) plus about 300 lines of tests, so the whole diff will probably pass 400. The Producer decides whether to split (reaction first, then the glove stop) or re-ask G1. Cut lines are in the spec QUESTIONS (drop squash; split into reaction-first and glove-stop PRs).

## Claims to check (boxing-consultant)
All unsourced so far, marked GAMEPLAY ABSTRACTION in the spec; please confirm, adjust or source:
1. A jab or cross that lands cleanly on the face makes the receiver's head move backward and tip back (head extension), with a larger response for the cross than the jab. (Only the attacker-side difference is sourced: [S7].)
2. The head also rotates away from the striking glove's side after a straight punch (yaw), noticeably more for the cross than for the jab.
3. The torso response is smaller than the head's: a slight lean back and a few centimetres of rock back, with the feet staying planted for a single jab or cross at this level (no step back).
4. Typical visible recovery of the receiver's head and posture to guard after one landed jab or cross is a few tenths of a second (jab about 0.35 s, cross about 0.5 s in the shipped numbers); is that plausible, and should the cross take longer than the jab?
5. A boxer throwing a jab to a target near the edge of reach leans or steps into it (the animation's 20 degree lean-in and arm stretch stand in for that) [S9] only mentions stepping in. Is a forward lean of the upper body a fair visual stand-in? Is 20 degrees too much?
6. Glove "compression" on impact (glove flattening about 15 percent for a few ticks) is a readable cue rather than a realistic claim; contact time itself is about 0.02 to 0.03 s [S7]. OK as an abstraction?
7. A landed punch onto an opponent standing in the game's idle guard (gloves in front of the face): is "landed means unblocked, the head or body takes the hit" an acceptable reading, or should a landed jab visibly push a raised glove into the face? (Drives extra X3.)
8. Does a straight punch to a taller opponent land on the chin or chest depending on height difference (the game picks the struck part from the glove's height)?

## Known risks for QA and the playtest
- Glove-in-glove at the contact tick (limitation, X3).
- A missed punch at a gap just above reach can still visually touch (Ghost, the glove tip is about 0.1 m deeper than the gap implies); extra X4 offers a clamp.
- The reaction timing relies on the opponent's node order; one tick of latency is accepted in AC.
- The opponent head moving back about 17 to 22 cm at the right of the frame: camera margin is 0.4 m, so it should stay in frame; AC13 checks it.
- `FighterAnimator.Apply` is shared by both boxers; the new inputs must default to absent so the no-hit output is unchanged byte-for-byte (AC15, AC2).
