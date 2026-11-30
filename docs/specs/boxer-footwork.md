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
Free-running. The hips drop by `idle.bounceH` x H following a smooth cycle: drop 0 at tick 0, peak at half of `idle.bouncePeriodFrames`, back to 0 at the full period. Feet stay planted; the knees flex because the hips move. The whole upper body (head, torso, arms, gloves) rides with the hips. The opponent bounces too (nothing else about it changes); its cycle starts `idle.opponentPhaseOffsetFrames` ticks later than the player's.

### Walking (shuffle step)
- A stride phase u in [0,1) advances by distance walked divided by `step.cycleDistanceM`, so cadence follows the real walk speed (slower while guarding) and a stationary boxer does not step.
- **Forward:** first half of the cycle the lead foot swings, second half the rear foot swings. **Backward:** the rear foot swings first, then the lead foot. This keeps the feet apart (the stance spread never closes).
- Root-relative foot offsets (d = `step.cycleDistanceM`, direction sign s = +1 forward, -1 back). The **first-moving foot** (lead going forward, rear going back) swings during u 0 to 0.5: its offset goes linearly 0 to s x d/2; during u 0.5 to 1 it is planted and its offset goes linearly s x d/2 back to 0 (the root carries it). The **second foot** is planted during u 0 to 0.5, its offset going linearly 0 to -s x d/2, then swings during u 0.5 to 1 from -s x d/2 back to 0. Consequence, and the rule that stops foot sliding: **a planted foot stays fixed in world space while the root moves** (exactly, within rounding).
- A swinging foot lifts by `step.liftH` x H, smoothly, peaking at the middle of its swing (u = 0.25 for the first foot, 0.75 for the second) and zero at both ends; a planted foot has lift 0.
- Hip drop while stepping follows `step.walkBobH` x H twice per cycle (lowest as each foot lands). The idle bounce blends out as walking starts and back in as it ends.
- **Settle:** when walking stops mid-cycle, both feet ease back to the built stance over `step.settleFrames` ticks (linear blend of the offsets and lifts to zero), then u resets to 0. If walking resumes during the settle, the blend reverses at the same rate. This is the only place a foot may slide on the floor.
- Feet never go below the floor and never cross each other.

### Guard
Over the existing guard raise blend the hips sink by `guard.crouchH` x H; the idle bounce amplitude is multiplied by `guard.bounceShare` while guard blend is 1 (linear in between). Walking while guarding uses the same step logic (just slower).

### Jab
At jab blend b the hips shift toward the opponent by `jab.hipShiftForwardH` x H x b and drop by `jab.hipDropH` x H x b (the lead knee flexes, weight onto the lead leg). Both feet stay planted. Same size in both stances (the lead leg is the left in orthodox, the right in southpaw).

### Cross
At cross blend b: the **rear** foot yaws by `cross.rearFootPivotDeg` x b toward the opponent and its heel lifts by `cross.rearHeelLiftDeg` x b (the foot rotates about its ball, so the ankle rises a little); the pelvis yaws by `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` x b in the same direction as the torso turn (`PoseBlend.TorsoTurn`); the hips shift forward by `cross.hipShiftForwardH` x H x b and drop by `cross.hipDropH` x H x b. The lead foot stays flat and planted. The hip joints follow the pelvis yaw so the legs stay attached.

### Slips
At slip blend b toward the boxer's own side: hips shift sideways toward that side by `slip.hipShiftSideW` x W x b and drop by `slip.hipDropH` x H x b (the knee on that side bends more). The existing upper-body dip is reduced by `slip.hipDropH` x H x b so the total head drop at full slip still equals `visual.slipHeadDropH` (head height unchanged by this task, within 1 cm). Both feet stay planted.

### Combination order
Offsets add: bounce (scaled), then guard, then punch or slip, then walking bob. A blend of zero contributes zero. Walking is impossible during punches and slips (existing rule), so only the settle can overlap them; it simply adds.

## Interaction with existing checks (developer note)
Footwork moves the whole upper body by up to a few centimetres, so the existing smoke pose checks of docs/specs/player-controls.md (AC24 to AC27, AC31, AC32 "within 1 mm of the Idle pose") would fail on a moving bounce. The developer runs those checks with footwork disabled (a switch on the adapter, or all tuning at zero) or measures them relative to the `Waistband` part. Behaviour with footwork off must be identical to main. The new checks below cover footwork on.

## Acceptance criteria
Core ones (AC1 to AC13) are xUnit tests in `tests/Core.Tests` using the shipped `footwork.json` text. AC14 to AC20 are smoke-scene checks (headless, scripted input as in `SmokeFight`) or the playtest. "Both stances" means once as Orthodox and once as Southpaw. d, H and W are the values from `footwork.json` and `fighters.json`.

**Data**
- AC1. **Given** the shipped `data/balance/footwork.json`, **when** parsed, **then** it yields every key listed in the Balance values section with the shipped numbers; **and given** a copy with a missing key, a non-positive `bouncePeriodFrames`, `cycleDistanceM` or `settleFrames`, a negative offset or amplitude, or `bounceShare` or `hipTurnShare` outside 0..1, **when** parsed, **then** it throws and the message names the bad key.
- AC2. **Given** the change is complete, **when** `data/balance/player-moves.json` and all existing tests are checked, **then** the file is unchanged from main and every existing unit test still passes untouched (no gameplay or balance change).

**Idle bounce**
- AC3. **Given** a boxer idle with no walking, **when** the tick counter is 0, **then** the whole `FootworkPose` is zero; **when** it is `bouncePeriodFrames / 2`, **then** hip drop equals `idle.bounceH` (within 1e-9) and is the maximum; **when** it is `bouncePeriodFrames`, **then** the pose equals tick 0; **and** hip drop never leaves 0 to `idle.bounceH`, and both feet's offset, lift and yaw stay 0 throughout.
- AC4. **Given** the guard blend at 1, **when** the idle bounce is at its peak, **then** hip drop equals `guard.crouchH + idle.bounceH x guard.bounceShare` (within 1e-9); **given** blend 0.5, **then** the guard terms are half of those.

**Walking**
- AC5. **Given** a boxer at rest, **when** it walks forward exactly `step.cycleDistanceM` in any number of ticks (equal or unequal steps), **then** the feet offsets are zero again (the cycle completes); **and when** it has walked a quarter cycle (u = 0.25), **then** the lead foot offset is d/4 and its lift equals `step.liftH` (within 1e-9) while the rear foot offset is -d/4 with lift 0; **and at** u = 0.5 the lead offset is d/2 and the rear -d/2; **and at** u = 0.75 the rear foot lift equals `step.liftH` (all within 1e-9, in both stances with feet mapped by role).
- AC6. **Given** a boxer walking forward at any speed, **when** every tick is checked, **then** the foot that is not swinging has a constant world position (root X + facing x its root-relative offset) within 1e-6 m for the whole time it is planted; **and** the same holds walking backward; **and** a foot's lift is 0 whenever it is planted.
- AC7. **Given** forward walking, **then** the lead foot swings first and the rear second; **given** backward walking, **then** the rear foot swings first; **and** the feet never cross: the lead foot stays ahead of the rear foot in the facing direction for the whole cycle, in both directions and both stances. (The stance gap widens by d at u = 0.5 and returns to the built gap at u = 1; the developer checks the widest gap still looks right and the leg solve still reaches, AC16.)
- AC8. **Given** walking at guard speed (`guard.moveSpeedMultiplier` x walk speed) and at full speed over the same distance, **when** compared, **then** the poses at equal distance are identical (phase is by distance, not time).
- AC9. **Given** a boxer that stops at any stride phase with no other input, **when** `step.settleFrames` ticks pass, **then** feet offsets and lifts are 0 within 1e-6 and the phase is 0; **and** during the settle the offsets move monotonically toward 0.
- AC10. **Given** a boxer that is not moving (distance 0 every tick), **when** many ticks pass, **then** no foot offset ever becomes non-zero (it never steps in place).

**Weight shift and mirror**
- AC11. **Given** a jab at blend 1, **then** hip shift forward is `jab.hipShiftForwardH`, hip drop is `jab.hipDropH` (plus the bounce at that tick), and both feet's yaw, lift and offset are 0, in both stances; **given** a cross at blend 1 (torso turn +1 orthodox, -1 southpaw), **then** the rear foot (right in orthodox, left in southpaw) has yaw magnitude `cross.rearFootPivotDeg` toward the opponent and heel lift `cross.rearHeelLiftDeg`, the lead foot has yaw 0 and heel lift 0, and pelvis yaw magnitude is `cross.hipTurnShare` x `visual.crossTorsoTurnDeg` with the same sign as the torso turn.
- AC12. **Given** a slip at blend 1 toward Left (then Right), **then** hip shift sideways is `-slip.hipShiftSideW` (then `+`) in **both** stances (identical, not mirrored), hip drop is `slip.hipDropH`, and feet are unchanged; **and** for slip, jab and cross the adapter's upper-body dip is reduced so total head drop at full slip equals `visual.slipHeadDropH` x H within 1 cm.
- AC13. **Given** any identical input sequence (walking, punches, slips, guard) run once as Orthodox and once as Southpaw, **when** every tick is compared, **then** each southpaw foot value equals the orthodox value of its left/right partner with offsets (sideways) and yaws negated (within 1e-9), hip shift forward, hip drop and pelvis-yaw magnitudes match, and slip sideways shift is the same (not negated).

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
Pointer: `data/balance/footwork.json` -> `idle.bounceH`, `idle.bouncePeriodFrames`, `idle.opponentPhaseOffsetFrames`; `step.cycleDistanceM`, `step.liftH`, `step.walkBobH`, `step.settleFrames`; `guard.crouchH`, `guard.bounceShare`; `jab.hipShiftForwardH`, `jab.hipDropH`; `cross.hipShiftForwardH`, `cross.hipDropH`, `cross.rearFootPivotDeg`, `cross.rearHeelLiftDeg`, `cross.hipTurnShare`; `slip.hipShiftSideW`, `slip.hipDropH`.
Read-only references to existing data: `data/balance/player-moves.json` -> `visual.crossTorsoTurnDeg`, `visual.slipHeadDropH`, `guard.raiseFrames`, `guard.moveSpeedMultiplier`, `movement.walkSpeedMps`; `data/balance/fighters.json` -> `body.upperLegLengthH`, `body.lowerLegLengthH`, `body.stanceFootSpreadW`, `body.stanceLeadFootForwardW`, `body.footHeightH`. Parsing and validation in Core; the adapter only reads the file, which must be in the exported build.

## Boxing notes
Nothing in this spec is sourced yet. Every real-boxing claim is listed under "Boxing claims for consultant" and waits for review; the game-side choices are abstractions.

### Boxing claims for consultant
Please confirm, correct or give a source for each (uncited here on purpose):
1. Boxers keep a light rhythmic bounce, with knees slightly flexed, rather than standing still, and stay near the balls of the feet.
2. Footwork is a shuffle, not a walk: moving forward the lead foot steps first and the rear foot follows; moving back the rear foot steps first; the feet are not brought together or crossed, so the stance width is kept.
3. A shuffle step is roughly one short step (about 0.4 m per foot here, so the stance gap momentarily widens by that much) and cadence is quick (about 4 cycles per second at the full walk speed of 1.6 m/s: plausible, or too fast?).
4. On the cross the rear foot pivots on its ball with the heel lifting, the hips rotate with the torso and weight moves onto the lead leg.
5. On the jab weight moves slightly onto the lead leg and the hips go slightly forward, the feet staying in place (no step) in this game.
6. In a slip the knees bend and weight moves toward the slip side while the feet stay planted.
7. Guarding lowers the stance a little and reduces the bounce.
8. Boxers in orthodox and southpaw do the same footwork mirrored (lead foot role, not left/right foot).

### GAMEPLAY ABSTRACTION lines
GAMEPLAY ABSTRACTION: the boxer glides on one axis and the feet are choreographed to match the distance, instead of real step-and-drag footwork whose steps determine the movement — the movement rule stays as built (roadmap M1); the legs only follow it.
GAMEPLAY ABSTRACTION: the boxer cannot step while punching or slipping, so jab and cross use weight shift and a foot pivot with no step, instead of stepping into the punch — committed moves, simple controls (carried from player-controls.md).
GAMEPLAY ABSTRACTION: both boxers use identical footwork numbers instead of a style per boxer — stats are display-only until combat tuning.
GAMEPLAY ABSTRACTION: the idle opponent bounces on a fixed cycle instead of reacting to the player — it has no AI yet.
GAMEPLAY ABSTRACTION: all amplitudes (bounce, lift, shifts, pivots) are exaggerated a little for the side-on camera instead of measured values — readability.
GAMEPLAY ABSTRACTION: the stride phase advances by distance and the settle blend may slide a foot briefly on the floor instead of a full final step — simple deterministic logic.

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
2. Cadence: while walking the feet shuffle about 4 cycles per second at full walk speed (0.4 m of movement per cycle). Is a quicker or calmer shuffle preferred? It is one number (`step.cycleDistanceM`).
3. The whole body bobs a little with the bounce, so the gloves and head also rise and fall by about 2 cm. Acceptable, or should the head stay almost still and only the knees flex? (Proposed: acceptable, it is how a boxer looks.)
For the developer (no client answer needed): existing smoke pose checks must run with footwork off (see "Interaction with existing checks"); the opponent needs a tick source (it has no per-tick controller today).
For boxing-consultant: the eight items under "Boxing claims for consultant".

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a fight and do not touch anything for five seconds: both boxers bounce gently, with knees flexing and feet staying planted on the floor, and the two bounces are not perfectly in step with each other.
2. Hold D to walk toward the opponent and then A to back away: the feet shuffle (front foot first going forward, back foot first going back), a planted foot does not skate across the floor, and the feet settle into the normal stance shortly after you let go.
3. Throw J then K (try both stances in separate runs): on the jab the weight leans onto the front leg and nothing steps; on the cross the back foot turns on its toes with the heel lifting and the hips turn with the shoulders, and in southpaw it is the mirror (the left foot turns).
4. Hold S: the boxer sinks a little and the bounce calms down; walking while guarding still steps, just slower. Press Q and E: the body sinks and shifts toward that side with the knees bending, and the feet stay put.
5. Play a minute in either stance: no leg ever stretches, bends backwards, sinks through the floor or crosses the other leg, and the fight otherwise plays exactly as before (same timing, same walking speed, same contact text).
