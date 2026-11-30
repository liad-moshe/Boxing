# Spec: Boxer footwork (procedural leg animation)

Status: DRAFT   Issue: #14

## Goal
Both boxers' legs move: knees flex in an idle bounce, feet shuffle when the player walks, and the legs shift weight with jab, cross, guard and slips. This is animation only: the fight rules, timings, reach, walk speed and every number in `data/balance/player-moves.json` stay exactly as they are. The client's complaint was that the legs never move, which looks unrealistic.

## Player story
As a player, I want my boxer and the opponent to move their legs like a boxer (bounce, step, shift weight), so that the fight looks alive and the moves read as full-body actions.

## Controls
None added or changed. No new action, no re-bound key; docs/kb/input-map.md is unaffected. The existing keys (A / D, J, K, S, Q, E, Esc) behave as today.

## What exists today (so the developer knows the baseline)
- `game/scripts/FighterBuilder.cs` builds each leg as static primitives: `UpperLegL/R`, `LowerLegL/R`, `FootL/R` (box), hips at the `Shorts`, knee pushed slightly forward, lead foot forward by `body.stanceLeadFootForwardW`.
- `game/scripts/FighterAnimator.cs` poses only the upper body and arms from `PoseBlend`; legs, shorts and waistband never move. The opponent is never posed at all.
- Player X moves by `PlayerFighter` (glide); the opponent never moves.

## Design

### Pieces (3 systems, kept small)
1. **Pure logic, `src/Core`** (unit-tested, no Godot): a footwork function/state (name is the developer's call, e.g. `Footwork`) plus a parsed tuning type for `data/balance/footwork.json`.
2. **Data:** `data/balance/footwork.json` (new, already written with shipped values). Not folded into `player-moves.json` so that file stays byte-identical.
3. **Godot adapter, `game/`:** leg posing (two-bone solve from hip to ankle with the knee hint forward, reusing the arm solver, so thigh and shin keep their built length), a pelvis (`Shorts`, `Waistband`) and upper-body offset from the hip drop, a tick source for the opponent.

### Inputs and outputs of the Core function
Called once per physics tick per boxer (player and opponent), pure and deterministic.
- **Input:** distance walked this tick along the boxer's facing (positive = toward the opponent, so retreat is negative), the fighter state and `PoseBlend` (guard, jab/cross extension, torso turn, slip amount and side), the stance, a free-running tick counter.
- **Output (a `FootworkPose` value):** hip drop (fraction of H, positive down), hip shift forward (fraction of H), hip shift sideways (fraction of W, positive = boxer's own right), pelvis yaw (degrees), and for each foot **by anatomical side (left, right)**: forward offset relative to the root (metres), lift (fraction of H), yaw (degrees), heel lift (degrees).
- The function works in **lead / rear roles** and converts to left / right with `StanceRules.LeadSide`. A southpaw result is the orthodox result with left and right swapped and every boxer-sideways offset and every yaw negated (the same mirror rule as player-controls.md "Mirror rule"). Slip offsets follow the boxer's own chosen side and are not mirrored by stance.
- At rest (idle tick 0, no walking, no pose) the output is all zero: the built stance.

### Idle bounce
Bounce is a visual style, not a boxing rule: some schools teach rising and dropping on the balls of the feet, others teach sliding with bent knees and no hopping [S3][S1]. The game uses the bounce while standing and sliding steps while travelling (see Walking). Free-running. The hips drop by `idle.bounceH` x H following a smooth cycle: drop 0 at tick 0, peak at half of `idle.bouncePeriodFrames`, back to 0 at the full period. Feet stay planted; the knees flex because the hips move. The whole upper body (head, torso, arms, gloves) rides with the hips. The opponent bounces too (nothing else about it changes); its cycle starts `idle.opponentPhaseOffsetFrames` ticks later than the player's.

### Walking (shuffle step)
- A stride phase u in [0,1) advances by distance walked divided by `step.cycleDistanceM`, so cadence follows the real walk speed (slower while guarding) and a stationary boxer does not step.
- **Forward:** the lead foot starts swinging first and the rear foot finishes last. **Backward:** the rear foot swings first, then the lead foot. This keeps the feet apart (the stance spread never closes) [S3][S1][S2].
- **Design decision (cadence versus gap width).** Each foot travels d = `step.cycleDistanceM` in the world per cycle, so at the full walk speed the cycle rate is speed / d. A short step means a fast, busy shuffle (d 0.4 m would be 4 cycles per second); a long step calms it but, if the feet alternate, opens the stance by d, which the coach manuals call too wide [S1][S2][S3]. The review found no sourced step length or cadence, so both are tuning values. Choice: **calm the cadence with d = 0.6 m (about 2.7 cycles per second at 1.6 m/s) and cap the mid-step stance widening at `step.maxGapWideningM` = 0.25 m by letting the two swings overlap in time.** Reasoning: a busy 4 per second shuffle looks nervous on screen, and an uncapped 0.6 m gap would be more than the stance width; the cap keeps the stance close to its built spread at every moment while the cadence stays readable. The cost is a short moment where both feet are slightly off the floor, so the lift is kept small (`step.liftH`).
- **Swing windows.** Let g = `step.maxGapWideningM` and w = d / (d + g) (the share of the cycle each foot spends swinging; 0.5 < w <= 1). The **first-moving foot** (lead going forward, rear going back) swings during u in [0, w]; the **second foot** swings during u in [1 - w, 1]. The windows overlap in [1 - w, w]. Each foot's step progress is linear in its window: s1(u) = min(u / w, 1) and s2(u) = clamp((u - (1 - w)) / w, 0, 1). With direction sign s = +1 forward, -1 back, root-relative offsets are: first foot = s x d x (s1(u) - u), second foot = s x d x (s2(u) - u). Both are 0 at u = 0 and u = 1. Consequences: a planted foot (outside its window) stays **fixed in world space while the root moves** (exactly, within rounding), which is the rule that stops foot sliding; the first foot is always at least as far along as the second, so the feet never cross; and the stance gap widening, d x (s1 - s2), peaks at u = 1 - w at exactly g and returns to 0 at u = 1.
- A swinging foot lifts by `step.liftH` x H, smoothly (sine shape), peaking at the middle of its own swing window (u = w / 2 for the first foot, u = 1 - w / 2 for the second) and zero at both ends; a planted foot has lift 0. Feet slide low rather than hop [S1][S2].
- No hip bob while stepping: `step.walkBobH` is 0, because the manuals teach sliding with bent knees while travelling, not bouncing [S1]. The key stays so it can be tuned (hip drop would follow `step.walkBobH` x H twice per cycle, lowest as each foot lands). The idle bounce blends out as walking starts and back in as it ends.
- **Settle:** when walking stops mid-cycle, both feet ease back to the built stance over `step.settleFrames` ticks (linear blend of the offsets and lifts to zero), then u resets to 0. If walking resumes during the settle, the blend reverses at the same rate. This is the only place a foot may slide on the floor.
- Feet never go below the floor and never cross each other.

### Guard
Over the existing guard raise blend the hips sink by `guard.crouchH` x H; the idle bounce amplitude is multiplied by `guard.bounceShare` while guard blend is 1 (linear in between). Walking while guarding uses the same step logic (just slower).

### Jab
At jab blend b the hips shift toward the opponent by `jab.hipShiftForwardH` x H x b and drop by `jab.hipDropH` x H x b (the lead knee flexes, weight onto the lead leg). Both feet stay planted. Same size in both stances (the lead leg is the left in orthodox, the right in southpaw).

### Cross
At cross blend b: the **rear** foot yaws by `cross.rearFootPivotDeg` x b toward the opponent and its heel lifts by `cross.rearHeelLiftDeg` x b (the foot rotates about its ball, so the ankle rises a little; the value is small because the real rear heel pivots close to the floor [S1][S3]); the pelvis yaws by `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` x b in the same direction as the torso turn (`PoseBlend.TorsoTurn`); the hips shift forward by `cross.hipShiftForwardH` x H x b and drop by `cross.hipDropH` x H x b. The lead foot stays flat and planted. The hip joints follow the pelvis yaw so the legs stay attached.

### Slips
At slip blend b toward the boxer's own side: hips shift sideways toward that side by `slip.hipShiftSideW` x W x b and drop by `slip.hipDropH` x H x b (the knee on that side bends more). The existing upper-body dip is reduced by `slip.hipDropH` x H x b so the total head drop at full slip still equals `visual.slipHeadDropH` (head height unchanged by this task, within 1 cm). Both feet stay planted.

### Transition smoothing (playtest fix, PR #15)
Problem: a slip holds a sideways hip shift, and a punch with the opposite hand (cross or jab) then adds a forward shift, a pelvis yaw and a foot pivot while the slip releases. The pose pieces follow independent blends, so the pelvis jumps sideways and turns too fast. Fix, animation only:
- The `Footwork` function keeps a **smoothed** value for each of these channels: sideways hip shift, forward hip shift, pelvis yaw, rear-foot yaw, rear heel lift. Each tick the smoothed value moves toward the target computed from the rules above by **at most full-scale / `smoothing.transitionFrames`**, where full-scale is: `slip.hipShiftSideW` (sideways, in W), the larger of `jab.hipShiftForwardH` and `cross.hipShiftForwardH` (forward, in H), `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` (pelvis yaw), `cross.rearFootPivotDeg` (foot yaw), `cross.rearHeelLiftDeg` (heel). It never overshoots the target.
- Hip drop, the idle bounce, walking offsets and lift are **not** smoothed (already smooth, and the slip head-height rule depends on hip drop).
- The slip side flip (Left to Right) has no special case: the sideways channel simply travels the full distance at the same limited rate.
- Steady state is unchanged: after a held input the smoothed value equals the rules above exactly. Smoothing changes no state timing, reach, contact, damage, walk speed or move duration.
GAMEPLAY ABSTRACTION: pose changes ease in over `smoothing.transitionFrames` ticks instead of following the move blend instantly — readability, no snapping between slips and punches.

### Upper-body lean smoothing (playtest fix round 2, PR #15)
Problem (client): pressing Q or E and then punching with the hand that leaves the boxer leaning the other way "resets to the other side". Cause found in code: `FighterAnimator.Apply` builds the upper-body transform every tick directly from the raw `PoseBlend`: yaw = `visual.crossTorsoTurnDeg` x `TorsoTurn` + `visual.slipTurnDeg` x `Slip` x side, roll = `visual.slipLeanDeg` x `Slip` x side, dip = (`visual.slipHeadDropH` - hip share) x `Slip`. A slip can be cancelled into a jab or cross during its recovery (`player-moves.json` `slipLeft`/`slipRight` `cancelInto`), where `Slip` is still about 0.9 (recovery value 12/13 on the first recovery tick). On the cancel tick `PoseBlend` switches from a slip blend to a punch blend, so slip yaw, roll and dip drop to 0 in one tick while the cross yaw starts at the opposite sign (slip Left leans -20 deg, orthodox cross turns +25 deg; a swing of about 20 deg in one tick). Round 1 only eased the hips, so the hips glide while torso, shoulders and head jump. The same one-tick drop happens when a slip finishes into Idle (the last recovery value is not 0) and when a slip is followed by the opposite slip.

Fix, animation only. The same slew-limit style as the hip smoothing, in pure Core (the developer's call whether it extends `Footwork` or is a small sibling type with a `Reset`), fed by the adapter every tick:
- **Channels (3), computed from the raw `PoseBlend` and the `visual` tuning, then smoothed:** upper-body yaw (deg, cross torso turn plus slip turn), slip roll (deg, before the facing sign is applied), slip dip (fraction of H, the dip left after the hip drop share is taken off). The shoulders, head, neck and face all ride the one upper-body transform, so smoothing these three values covers torso, shoulders, head and any slip yaw or roll.
- **Rule:** each tick the smoothed value moves toward the raw target by at most full-scale / `smoothing.upperBodyFrames`, never overshooting. Full-scale per channel: yaw = `visual.crossTorsoTurnDeg` + `visual.slipTurnDeg`; roll = 2 x `visual.slipLeanDeg`; dip = `visual.slipHeadDropH` - `slip.hipDropH`. Each is the largest possible swing of that channel, so no transition takes longer than `smoothing.upperBodyFrames` ticks. Steady state is exact: a held input gives the old raw value.
- **Not smoothed:** glove extension (`LeftExtend`, `RightExtend`), guard blend, the arm solve and the Core `PoseBlend` itself. Gloves follow the raw punch blend, so the punch reaches its full extension on the same tick as today. The hips keep `smoothing.transitionFrames`.
- Both stances and both slip sides: yaw and roll signs follow the existing rules (slip side is the boxer's own side and is not mirrored; the cross turn is negated for southpaw). The channels use no stance-specific numbers, so southpaw is the same slew limit applied to the mirrored cross turn.
- With footwork off, the animator uses the raw blend exactly as on main (no smoothing), so the existing player-controls pose checks are unchanged.

Contact check (done against `data/balance/player-moves.json`): jab startup is 6 ticks and cross startup is 8; slip recovery is 12 ticks and can cancel into either punch from its first recovery tick. `smoothing.transitionFrames` (12) is longer than both startups, so it must not be used for the upper body: that is why a separate key `smoothing.upperBodyFrames` (5) is added and capped at the jab startup. Worst case (cross after slip Left, cancel on the first recovery tick, yaw starts at about -18.5 deg, target ramps +3.1 deg per tick, limit 9 deg per tick): yaw reaches the target on tick 4, before the cross contact (tick 8). Jab after a slip: roll and dip reach 0 within 5 ticks, before contact (tick 6). So no punch misses its contact pose; if a future tuning of `startupFrames` or `upperBodyFrames` breaks this, the resolution is to lower `upperBodyFrames` (AC31 enforces it). The hips (`transitionFrames` 12) may still lag at contact, as in round 1: contact is decided by Core reach, not by the pose, and the glove extension is unsmoothed.

Impact on existing checks: AC12 and AC19 (head drop equals `visual.slipHeadDropH` x H within 1 cm) now hold at steady state, after the held slip has run 2 x `smoothing.upperBodyFrames` ticks, not on the first tick of the slip; during a transition the head is allowed to be anywhere between its old and new heights, bounded by AC30. Hip drop (not smoothed) plus the smoothed dip still sums to `visual.slipHeadDropH` once settled. AC21 (steady state after 2 x `transitionFrames`) still covers this because 2 x 5 < 2 x 12.
GAMEPLAY ABSTRACTION: the upper-body lean eases over at most `smoothing.upperBodyFrames` ticks instead of following the move blend instantly — readability; no snap from the slip lean to the punch lean.

### Combination order
Offsets add: bounce (scaled), then guard, then punch or slip, then walking bob. A blend of zero contributes zero. Walking is impossible during punches and slips (existing rule), so only the settle can overlap them; it simply adds.

## Interaction with existing checks (developer note)
Footwork moves the whole upper body by up to a few centimetres, so the existing smoke pose checks of docs/specs/player-controls.md (AC24 to AC27, AC31, AC32 "within 1 mm of the Idle pose") would fail on a moving bounce. The developer runs those checks with footwork disabled (a switch on the adapter, or all tuning at zero) or measures them relative to the `Waistband` part. Behaviour with footwork off must be identical to main. The new checks below cover footwork on.

## Acceptance criteria
Core ones (AC1 to AC13) are xUnit tests in `tests/Core.Tests` using the shipped `footwork.json` text. AC14 to AC20 are smoke-scene checks (headless, scripted input as in `SmokeFight`) or the playtest. "Both stances" means once as Orthodox and once as Southpaw. d, H and W are the values from `footwork.json` and `fighters.json`.

**Data**
- AC1. **Given** the shipped `data/balance/footwork.json`, **when** parsed, **then** it yields every key listed in the Balance values section with the shipped numbers; **and given** a copy with a missing key, a non-positive `bouncePeriodFrames`, `smoothing.transitionFrames`, `smoothing.upperBodyFrames`, `cycleDistanceM`, `maxGapWideningM` or `settleFrames`, a `maxGapWideningM` larger than `cycleDistanceM`, a negative offset or amplitude (`walkBobH` of 0 is valid), or `bounceShare` or `hipTurnShare` outside 0..1, **when** parsed, **then** it throws and the message names the bad key.
- AC2. **Given** the change is complete, **when** `data/balance/player-moves.json` and all existing tests are checked, **then** the file is unchanged from main and every existing unit test still passes untouched (no gameplay or balance change).

**Idle bounce**
- AC3. **Given** a boxer idle with no walking, **when** the tick counter is 0, **then** the whole `FootworkPose` is zero; **when** it is `bouncePeriodFrames / 2`, **then** hip drop equals `idle.bounceH` (within 1e-9) and is the maximum; **when** it is `bouncePeriodFrames`, **then** the pose equals tick 0; **and** hip drop never leaves 0 to `idle.bounceH`, and both feet's offset, lift and yaw stay 0 throughout.
- AC4. **Given** the guard blend at 1, **when** the idle bounce is at its peak, **then** hip drop equals `guard.crouchH + idle.bounceH x guard.bounceShare` (within 1e-9); **given** blend 0.5, **then** the guard terms are half of those.

**Walking**
- AC5. **Given** a boxer at rest, with d, g, `liftH` from the file and w = d / (d + g), **when** it walks forward exactly `step.cycleDistanceM` in any number of ticks (equal or unequal steps), **then** the feet offsets are zero again (the cycle completes); **and at** every sampled u the lead foot offset equals d x (s1(u) - u) and the rear foot offset equals d x (s2(u) - u) (formulas in Walking, within 1e-9, both stances with feet mapped by role); **and at** u = w / 2 the lead foot lift equals `step.liftH` and at u = 1 - w / 2 the rear foot lift equals `step.liftH` (within 1e-9); **and** a foot's lift is 0 at u = 0 and u = 1.
- AC6. **Given** a boxer walking forward at any speed, **when** every tick is checked, **then** the foot that is not swinging (u outside its swing window) has a constant world position (root X + facing x its root-relative offset) within 1e-6 m for the whole time it is planted; **and** the same holds walking backward; **and** a foot's lift is 0 whenever it is planted.
- AC7. **Given** forward walking, **then** the lead foot starts swinging first and the rear finishes last; **given** backward walking, **then** the rear foot swings first; **and** the feet never cross: the lead foot stays ahead of the rear foot in the facing direction for the whole cycle, in both directions and both stances; **and** the stance gap widening (lead offset minus rear offset, forward walking) never exceeds `step.maxGapWideningM` + 1e-9, reaches it at u = 1 - w, and is 0 at u = 0 and u = 1 (the developer checks that the leg solve still reaches, AC16).
- AC8. **Given** walking at guard speed (`guard.moveSpeedMultiplier` x walk speed) and at full speed over the same distance, **when** compared, **then** the poses at equal distance are identical (phase is by distance, not time).
- AC9. **Given** a boxer that stops at any stride phase with no other input, **when** `step.settleFrames` ticks pass, **then** feet offsets and lifts are 0 within 1e-6 and the phase is 0; **and** during the settle the offsets move monotonically toward 0.
- AC10. **Given** a boxer that is not moving (distance 0 every tick), **when** many ticks pass, **then** no foot offset ever becomes non-zero (it never steps in place).

**Weight shift and mirror**
- AC11. **Given** a jab at blend 1, **then** hip shift forward is `jab.hipShiftForwardH`, hip drop is `jab.hipDropH` (plus the bounce at that tick), and both feet's yaw, lift and offset are 0, in both stances; **given** a cross at blend 1 (torso turn +1 orthodox, -1 southpaw), **then** the rear foot (right in orthodox, left in southpaw) has yaw magnitude `cross.rearFootPivotDeg` toward the opponent and heel lift `cross.rearHeelLiftDeg`, the lead foot has yaw 0 and heel lift 0, and pelvis yaw magnitude is `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` with the same sign as the torso turn.
- AC12. **Given** a slip at blend 1 toward Left (then Right), **then** hip shift sideways is `-slip.hipShiftSideW` (then `+`) in **both** stances (identical, not mirrored), hip drop is `slip.hipDropH`, and feet are unchanged; **and** for slip, jab and cross the adapter's upper-body dip is reduced so total head drop at full slip equals `visual.slipHeadDropH` x H within 1 cm.
- AC13. **Given** any identical input sequence (walking, punches, slips, guard) run once as Orthodox and once as Southpaw, **when** every tick is compared, **then** each southpaw foot value equals the orthodox value of its left/right partner with offsets (sideways) and yaws negated (within 1e-9), hip shift forward, hip drop and pelvis-yaw magnitudes match, and slip sideways shift is the same (not negated).

**Transition smoothing (added at playtest, PR #15)**
- AC21. **Given** a fresh `Footwork` and a held input (jab, cross or slip blend 1), **when** it runs 2 x `smoothing.transitionFrames` ticks, **then** the output equals the steady-state values of AC11 and AC12 (within 1e-9); AC11, AC12 and AC13 are evaluated after this settling time, not on the first tick.
- AC22. **Given** a slip toward Left held until settled, then a cross (blend ramping 0 to 1 over `guard.raiseFrames`-style ticks, or an instant 1) with the slip blend released at the same tick, **when** every tick is compared with the previous one, **then** in both stances the change per tick is at most: sideways hip shift `slip.hipShiftSideW` / `smoothing.transitionFrames` (W), forward hip shift max(`jab.hipShiftForwardH`, `cross.hipShiftForwardH`) / `smoothing.transitionFrames` (H), pelvis yaw `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` / `smoothing.transitionFrames` (deg), rear-foot yaw `cross.rearFootPivotDeg` / `smoothing.transitionFrames`, heel lift `cross.rearHeelLiftDeg` / `smoothing.transitionFrames` (each + 1e-9); **and** after 2 x `smoothing.transitionFrames` ticks every channel equals the cross target pose of AC11.
- AC23. **Given** the same sequence mirrored (slip Right, then a jab; and slip Left then slip Right), **when** checked per tick, **then** the same per-tick limits hold, no channel overshoots its target, and the Left-to-Right flip reaches `+slip.hipShiftSideW` in at most 2 x `smoothing.transitionFrames` ticks.
- AC24. **Given** any scripted input, **when** every tick is compared with the same run before this change, **then** root X, state timings, `Contact` results, walk speed and the hip drop channel are identical, and the stride, bounce and walking offsets are identical (smoothing touches only the five channels above).
- AC25. **Given** the player slips and then throws the opposite hand, **when** the pelvis world position is sampled every tick in a smoke run, **then** it never moves more than the AC22 sideways limit (converted to metres with W) plus the forward limit (with H) in one tick.

**Upper-body lean smoothing (added at playtest round 2, PR #15)**
Core unit tests, using the shipped `footwork.json` and `player-moves.json`. Yaw, roll and dip are the three channels above; L = limit per tick = full-scale / `smoothing.upperBodyFrames`.
- AC26. **Given** a held slip (Left, then Right) or a held cross or jab, **when** it runs 2 x `smoothing.upperBodyFrames` ticks from rest, **then** the smoothed yaw, roll and dip equal the raw values (within 1e-9) in both stances.
- AC27. **Given** a slip held until settled, then (a) a cross or (b) a jab, with the slip cancelled on the first recovery tick (raw blend taken from the real state machine, or from `PoseBlend` values: slip 12/13 then the startup ramp), **when** every tick is compared with the previous one, **then** in both stances and for both slip sides the change per tick of yaw, roll and dip is at most L of that channel (+ 1e-9), and no channel overshoots its target (it never passes the raw value while moving toward it).
- AC28. **Given** a slip Left followed by a slip Right (and the reverse), and a slip finishing into Idle, **when** compared per tick, **then** the same per-tick limits hold, the yaw and roll reach the other side's value in at most `smoothing.upperBodyFrames` ticks after the raw value stops changing, and in the Idle case the channels reach 0 with no single-tick drop above L.
- AC29. **Given** a slip cancelled into a jab or a cross on the first recovery tick (the worst case), in both stances and both slip sides, **when** the punch's startup ends (the first Active tick, the contact tick), **then** the smoothed yaw, roll and dip already equal the raw punch values (within 1e-9), i.e. the punch contact pose is complete by the contact tick; **and** the glove extension values passed to the arms are the raw `PoseBlend` values on every tick.
- AC30. **Given** the same sequences, **when** the head height is computed (hip drop plus smoothed dip), **then** it is never lower than `visual.slipHeadDropH` x H + `idle.bounceH` x H below the idle head height (no deeper dip than the slip pose plus bounce) and, once settled, equals the AC12 value within 1 cm.
- AC31. **Given** the shipped files, **when** read together, **then** `smoothing.upperBodyFrames` is at most the smaller of the jab and cross `startupFrames` in `player-moves.json`.
- AC32. **Given** any scripted input, **when** compared with the same run before this change, **then** root X, state timings, `Contact` results, walk speed, glove extension, guard blend and `data/balance/player-moves.json` are identical (only the upper-body yaw, roll and dip values change).
- AC33. **Given** the Godot smoke run with footwork on, **when** a slip is cancelled into a cross or jab (both stances, both sides) and the `Head` and `Torso` rotation about the vertical axis and the roll are sampled every tick, **then** the change per tick never exceeds L converted to degrees; **given** footwork off, **then** the poses equal main exactly.

**Godot adapter (smoke or playtest)**
- AC14. **Given** the ring just loaded (either stance, player and opponent), **when** the fight runs 2 seconds with no input, **then** the `Head` of both boxers moves up and down (range at least 0.8 x `idle.bounceH` x H) while `FootL` and `FootR` positions of both boxers change by less than 1 mm; **and** at a tick that is a whole multiple of `idle.bouncePeriodFrames`, each boxer's `Head` height equals its built height within 1 mm.
- AC15. **Given** the opponent and the player both idle, **when** both `Head` heights are sampled over one period, **then** their bounce is offset by about `idle.opponentPhaseOffsetFrames` ticks (not identical).
- AC16. **Given** any scripted fight (walk forward and back, jab, cross, guard, slips, both stances, both boxers), **when** every tick is checked, **then** `UpperLeg` and `LowerLeg` lengths of each leg stay within 15 percent of their built length, each foot's bottom is not below the floor (`footH` rule, within 1 mm) and the knee stays ahead of the hip-to-ankle line (toward the opponent).
- AC17. **Given** the player walks forward 1 m then stops, **when** the world X of the planted foot is sampled each tick, **then** it does not move while planted; **when** the player has been stopped for `step.settleFrames` ticks, **then** `FootL` and `FootR` are back at their built offsets from the root within 1 mm.
- AC18. **Given** orthodox, **when** the player throws a cross and it is Active, **then** `FootR` is rotated about the vertical axis and its heel is raised while `FootL` is not; **given** southpaw, **then** `FootL` does the same and `FootR` does not.
- AC19. **Given** a slip is Active, **when** compared with Idle, **then** the pelvis is shifted toward the slip side (E toward the camera, Q away), the legs are bent more, feet have not moved, and the head height equals the pre-footwork slip head height within 1 cm.
- AC20. **Given** the fight state, **then** root X, state timings, `Contact` results and walk speed are bit-identical to a run with footwork disabled for the same input script (footwork changes no gameplay).

## Balance values
All numbers live in `data/balance/footwork.json` (new; shipped values already written). Specs and code never hard-code them.
Pointer: `data/balance/footwork.json` -> `idle.bounceH`, `idle.bouncePeriodFrames`, `idle.opponentPhaseOffsetFrames`; `step.cycleDistanceM`, `step.maxGapWideningM`, `step.liftH`, `step.walkBobH`, `step.settleFrames`; `guard.crouchH`, `guard.bounceShare`; `jab.hipShiftForwardH`, `jab.hipDropH`; `cross.hipShiftForwardH`, `cross.hipDropH`, `cross.rearFootPivotDeg`, `cross.rearHeelLiftDeg`, `cross.hipTurnShare`; `slip.hipShiftSideW`, `slip.hipDropH`; `smoothing.transitionFrames`, `smoothing.upperBodyFrames`.
Read-only references to existing data: `data/balance/player-moves.json` -> `visual.crossTorsoTurnDeg`, `visual.slipHeadDropH`, `visual.slipLeanDeg`, `visual.slipTurnDeg`, `moves.jab.startupFrames`, `moves.cross.startupFrames`, `guard.raiseFrames`, `guard.moveSpeedMultiplier`, `movement.walkSpeedMps`; `data/balance/fighters.json` -> `body.upperLegLengthH`, `body.lowerLegLengthH`, `body.stanceFootSpreadW`, `body.stanceLeadFootForwardW`, `body.footHeightH`. Parsing and validation in Core; the adapter only reads the file, which must be in the exported build.

## Boxing notes
Reviewed by boxing-consultant (work/14/boxing-review.md; topic note docs/boxing/footwork.md). Supported claims:
- Stance: knees slightly bent, weight on the balls of the feet, feet about shoulder width; too wide a stance restricts movement [S1][S2][S3]. The rear heel is already slightly raised in a real stance [S1][S2][S3].
- Bounce is a style: taught in some schools, while others teach sliding with bent knees and no hopping [S3][S1].
- Moving: the foot nearest the direction of travel moves first (lead forward, rear back), the other follows, feet never cross or close together, and the spacing returns to shoulder width after each step [S3][S1][S2].
- Cross: the rear leg drives, the rear foot turns on its ball with the heel close to the floor, hips and shoulders rotate, weight goes toward the lead leg (measured split varies a lot between boxers) [S1][S3][S10][S8].
- Jab: weight goes from the rear leg to the lead leg [S3][S10].
- Slip: a move to one side with bent knees, head kept on the opponent, feet planted [S2][S3].
- Southpaw is the mirror of orthodox by lead and rear role; the jab stays the lead hand [S10][S3].
- Not sourced (no allowed source gives them): shuffle cadence, step length in metres, bounce size. They are tuning values (abstraction lines below).

### GAMEPLAY ABSTRACTION lines
GAMEPLAY ABSTRACTION: the swinging foot lifts a little (`step.liftH`) in a visible step instead of a low slide where one foot stays on the floor [S1][S2][S3] — readability from the side-on camera.
GAMEPLAY ABSTRACTION: shuffle cadence (about 2.7 cycles per second at full walk speed) and step length (0.6 m per foot per cycle, stance widening capped at 0.25 m with overlapping swings) are tuning values instead of measured footwork, because no source gives them — they follow the existing 1.6 m/s walk speed and the readability of the side-on camera.
GAMEPLAY ABSTRACTION: guard sinks the stance slightly and calms the bounce instead of keeping one unchanged stance [S2][S3] — a visible cue that guard is on.
GAMEPLAY ABSTRACTION: the slip is a pure sideways hip shift with the knee bending instead of a slip that also rotates the trunk [S2][S3] — simple, readable animation.
GAMEPLAY ABSTRACTION: all amplitudes (bounce, lift, shifts, pivots, heel lift) are exaggerated and unmeasured instead of real values — readability.
GAMEPLAY ABSTRACTION: the built stance has both feet flat instead of a slightly raised rear heel [S1][S2][S3] — the existing static legs are unchanged by this task; only the cross adds a small heel lift.
GAMEPLAY ABSTRACTION: the jab and cross are thrown without a step instead of the lead foot sliding or stepping in with the punch [S1][S9] — committed moves and simple controls.
GAMEPLAY ABSTRACTION: the boxer glides on one axis and the feet are choreographed to match the distance, instead of real step-and-drag footwork whose steps determine the movement — the movement rule stays as built (roadmap M1); the legs only follow it.
GAMEPLAY ABSTRACTION: both boxers use identical footwork numbers instead of a style per boxer — stats are display-only until combat tuning.
GAMEPLAY ABSTRACTION: the idle opponent bounces on a fixed cycle instead of reacting to the player — it has no AI yet.
GAMEPLAY ABSTRACTION: all amplitudes (bounce, lift, shifts, pivots) are exaggerated a little for the side-on camera instead of measured values — readability.
GAMEPLAY ABSTRACTION: the stride phase advances by distance and the settle blend may slide a foot briefly on the floor instead of a full final step — simple deterministic logic.
GAMEPLAY ABSTRACTION: the jab and cross cannot step because the boxer cannot move while punching or slipping (carried from player-controls.md).

## Out of scope
- Any gameplay or balance change: timings, reach, damage, walk speed, bounds, cancels, contact.
- Lateral or circling movement, depth movement, pivots of the whole body, stepping into punches, step-back slips, dodging steps.
- Opponent movement, AI, punches or reactions (the opponent only bounces in place).
- Per-boxer footwork styles or stats effects; stance effects on footwork beyond the mirror.
- In-fight stance switch; stance-specific footwork different from the mirror.
- Foot IK to uneven floors, ankle roll, toe bending, floor shadows, dust, footstep sounds, camera bob, particles.
- Hooks, uppercuts, body shots, feints, clinches, knockdowns.
- Any new input action, key, HUD text or controls hint change.
- External assets of any kind (all procedural from primitives).
- Rebuilding the legs as skinned meshes or an AnimationPlayer rig.

## QUESTIONS
For the client (Producer relays):
1. Should the idle opponent also bounce? Proposed: yes (otherwise only the player looks alive and the opponent looks like a statue). If not, the opponent stays static.
2. Cadence: while walking the feet shuffle about 2.7 cycles per second at full walk speed (0.6 m of movement per cycle, stance widening capped at 0.25 m). Is a quicker or calmer shuffle preferred? It is two numbers (`step.cycleDistanceM`, `step.maxGapWideningM`).
3. The whole body bobs a little with the bounce, so the gloves and head also rise and fall by about 2 cm. Acceptable, or should the head stay almost still and only the knees flex? (Proposed: acceptable, it is how a boxer looks.)
For the developer (no client answer needed): existing smoke pose checks must run with footwork off (see "Interaction with existing checks"); the opponent needs a tick source (it has no per-tick controller today).
For boxing-consultant: none open (review done; cadence and step length stay as abstractions).

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a fight and do not touch anything for five seconds: both boxers bounce gently, with knees flexing and feet staying planted on the floor, and the two bounces are not perfectly in step with each other.
2. Hold D to walk toward the opponent and then A to back away: the feet shuffle (front foot first going forward, back foot first going back), a planted foot does not skate across the floor, and the feet settle into the normal stance shortly after you let go.
3. Throw J then K (try both stances in separate runs): on the jab the weight leans onto the front leg and nothing steps; on the cross the back foot turns on its toes with the heel lifting and the hips turn with the shoulders, and in southpaw it is the mirror (the left foot turns).
4. Hold S: the boxer sinks a little and the bounce calms down; walking while guarding still steps, just slower. Press Q and E: the body sinks and shifts toward that side with the knees bending, and the feet stay put. Then slip with Q or E and immediately throw J or K (the hand on the opposite side too): the hips glide smoothly across to the punch pose with no sudden jump or fast sideways slide, and the shoulders, head and torso swing across smoothly too: no snap that looks like the boxer "reset to the other side" (check slip Q then K, slip E then K, and slip then J, in both stances).
5. Play a minute in either stance: no leg ever stretches, bends backwards, sinks through the floor or crosses the other leg, and the fight otherwise plays exactly as before (same timing, same walking speed, same contact text).
