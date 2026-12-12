# Spec: Basic AI opponent that fights back

Status: DRAFT   Issue: #35

Builds on docs/specs/player-controls.md (#10/#12), docs/specs/punch-contact.md (#21), docs/specs/head-body-punches.md (#24), docs/specs/boxer-footwork.md (#14) and docs/specs/punch-variety-and-pace.md (#27). Amendments to those specs are listed at the end and are applied after G2.

## Size and order of work (read first)
Counted against the routing trigger (more than 3 systems or about 400 lines of diff):
- **Systems (3):** (1) Core AI (new: the brain, its tuning parser, a seeded random source); (2) Core fight rules (`PlayerFighter` gets a movable opponent position; a new `Bout` that ticks both fighters in a fixed order and resolves each punch's outcome); (3) Godot adapter (`OpponentController` drives and poses the opponent; `FightController` gives the player a hit reaction and the CPU text; `Main` wiring). No camera, footwork, reaction or contact-geometry code is changed: those are reused with the roles swapped.
- **Estimate, whole spec:** about 450 to 560 production lines and 450 to 600 test lines. **This is over the ~400-line trigger.** ESCALATE: producer — re-classify (see QUESTIONS Q1).
- **Proposal: two ordered steps, one spec approved once at G2, each step its own PR and G3 playtest:**

| Step | Content | Estimate (prod / tests) |
|---|---|---|
| **1. Offence** | The brain's Start, Approach, Measure (no guard), Attack, Recover states; the opponent walks and throws jab, cross and One-Two with the player's own rules; the player's guard and slip work against them; the player reacts when hit; `CPU <punch>: <outcome>` text; `AiSwitch`. The player's punches land on the AI exactly as today (it never guards or slips in step 1). | 330 to 400 / 300 to 380 |
| **2. Defence** | The AI guards while measuring (`measure.guardChance`) and the Defend state (guard or slip on a perceived player punch); the player's punches can now be Blocked or Slipped (no reaction, no camera push-in, `Blocked: <punch>` / `Slipped: <punch>` text). | 120 to 170 / 150 to 220 |

ACs are tagged **(step 1)** or **(step 2)**. "Step" never means a boxing citation; citations are `[S#]`.

## Goal
The opponent stops being a punching bag: it walks in, waits, throws jabs, crosses and One-Twos at the player, backs off, and (step 2) sometimes guards or slips. It plays by exactly the same move rules as the player, so everything the player learns (reach, timing, guard, slip, named combinations) also explains what the opponent does. Tuned forgiving: it reacts late, telegraphs its attacks and leaves a clear counter window after each one (vision pillar 1 and the client's "forgiving by default" decision).

## Player story
As a player, I want the opponent to come at me and throw punches I can see coming, block with my guard or slip, and then counter while it backs off, so that the fight is a real exchange where reading the opponent wins.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none new) | — | The player's keys are unchanged (A / D, J, K, U, I, M, comma, L, S, Q / E, Esc). The opponent takes no keyboard input; its brain produces a `FighterInput` per tick in Core. |

**No clash with docs/kb/input-map.md:** no action is added, removed or re-bound; project.godot `[input]` and the controls hint are unchanged. The player's guard (S) and slips (Q / E) gain a purpose (they now stop CPU punches) but keep their exact rules.

## What exists today (baseline, checked in code and docs/kb/feature-map.md)
- **No health, damage, stamina, scoring or KO exists.** `RoundClock` runs invisibly. A landed punch only shows `Contact: <punch>`, a camera push-in and the struck boxer's visual hit reaction.
- The opponent is a fixed X (`ring.opponentX`); `PlayerFighter` takes it in its constructor (`OpponentX` is read-only) and clamps the player to `OpponentX - movement.minSeparationM`. `OpponentController` only bounces the opponent (footwork with walk distance 0) and plays `HitReaction` when the player's punch lands. Its arms are never posed.
- `PlayerFighter` already exposes everything a defender check needs: `IsBlocking` (Guarding), `IsEvading` and `EvadeSide` (slip Active), `PunchWillLand`, `PunchInReach`, `Target`, `Contact`, `ChainLength`.
- `HitReaction` takes the struck boxer's facing and the striking glove's side ("so a future opponent attack can reuse it", punch-contact.md B); `FighterAnimator` takes a facing and a stance and accepts a `PoseBlend`, a footwork offset and a reaction; `FighterFootwork.Tick` takes a walk distance; `PunchContact.Plan` / `Pose` and the head-reach helper are generic over attacker and struck boxer.

**Stated assumption on damage:** this spec adds **no health, damage, stamina, knockdown, KO or score** for either boxer. "Landed" means: the existing Contact rule says the punch reaches, and the defender was neither blocking nor (for a straight to the head) evading on the contact tick. The only consequences are visual and textual (reaction, text, camera push-in for the player's punches as today) plus the AI's own behaviour (a landed hit on the AI sends it to Recover). Damage and the round decision are a later M1 task (roadmap: stamina, KO or points).

## Design

### 1. Same rules: the opponent is a second `PlayerFighter`
- The opponent's moves run on its own `PlayerFighter` instance, built from the same `MoveSet` (player-moves.json), and fed one `FighterInput` per tick by the brain. The brain **never** writes a fighter state, timer, X or contact; it only fills the same fields a keyboard fills (`MoveAxis`, `GuardHeld`, `BodyHeld`, and the fresh-press flags). So timings, reach, the buffer, named-or-wait (C7), the flow skip, punch from guard, the slip counter window and the chain cap are identical for both boxers (AC3).
- **Own-forward coordinates.** Each `PlayerFighter` works along its own facing. The player's X is world X (faces +X). The opponent's Core X is the **negated** world X (it faces -X), so its start is `-ring.opponentX` and its bounds are `movement.minX` <= X <= its OpponentX - `minSeparationM`, the same numbers mirrored. The ring is symmetric in fighters.json (playerX -1.5, opponentX +1.5), so both fighters have the same room. World X of the opponent = -(its Core X).
- **Movable opponent position (the one rule change in `PlayerFighter`).** `OpponentX` becomes settable (or passed per tick, the developer's call). The upper bound is recomputed from it every tick. Constructor validation is unchanged. With the opponent never moving (AI off) every value is identical to today.

### 2. `Bout`: one tick of both fighters (Core)
A new pure Core type (name is the developer's call) owns the player fighter, the opponent fighter, the brain (optional: null = AI off) and the perception history. One call per physics tick, input = the player's `FighterInput`. Fixed order inside one tick T:
1. **Player:** set its `OpponentX` to the opponent's world X at the end of tick T-1; `Tick(playerInput)`.
2. **Perception:** append the player's snapshot of this tick (world X, `State`, `Phase`, `PhaseFrame`, `Target`, `IsBlocking`) to the history.
3. **Brain:** read the snapshot of tick T - `perception.delayFrames` (before the bout's first tick: the start snapshot, player at `ring.playerX`, Idle) and the opponent fighter's own current state (no delay), and return the opponent's `FighterInput` for this tick. With no brain: an empty input.
4. **Opponent:** set its `OpponentX` to -(player's world X after step 1); `Tick(brainInput)`.
5. **Outcomes:** for each fighter whose punch is on its **first Active tick** this tick, resolve the outcome (section 4) against the other fighter's state **after** steps 1 and 4. Expose both outcomes for this tick (null when none).
6. **Hit notice:** if the player's outcome is Landed, the brain is told on the next tick (it is the AI's own body, so no perception delay).

Because each fighter clamps against the other's latest position, the root gap is never below `movement.minSeparationM` and neither fighter leaves its bounds (AC15). The order is a rule, so the same seed and the same player input always give the same bout (AC4).

### 3. The brain (Core, state machine)
Pure, deterministic, no Godot. Constructor: the AI tuning, the `MoveSet`, a random source (an interface with one "next number in [0, 1)" call; the game seeds it per fight, tests may inject a scripted source), and an optional head-reach query (punch, perceived gap -> limit; default: the punch's `reachM`). Each roll below draws exactly one number. **Perceived gap** = the gap computed from the delayed player snapshot and the opponent's current X. **Free** = the opponent fighter is Idle, GuardRaising or Guarding.

**Plan.** On every entry to Approach the brain picks a plan: `jab`, `cross` or `oneTwo` by `attack.*Weight` (one roll), and a target, Body with `attack.bodyChance` else Head (one roll). The plan's **attack gap** = R - `approach.insideReachM`, where R is the first punch's `reachM` (jab for `jab` and `oneTwo`, cross for `cross`), or for a Head plan the smaller of that and the head-reach limit the query gives.

| State | What the brain outputs each tick | Leaves when | To |
|---|---|---|---|
| **Start** | nothing (idle bounce as today) | `start.idleFrames` ticks have passed | Approach |
| **Approach** | `MoveAxis` +1 (toward the player), guard not held | perceived gap <= attack gap | Measure |
| **Measure** | `MoveAxis` 0. Wait W ticks, W drawn uniformly from `measure.minFrames` to `maxFrames` (one roll, whole ticks). **(step 2)** guard held with `measure.guardChance` (one roll on entry), **except** in the last `measure.tellFrames` ticks of W: never guard, never walk (the tell). | (a) perceived gap > attack gap + `approach.rangeSlackM`; (b) W ticks done | (a) Approach (same plan); (b) Attack |
| **Attack** | Tick 1: a fresh press of the plan's first punch, `BodyHeld` = (target is Body). For `oneTwo`: a fresh press of Cross with the same `BodyHeld` on the first tick the opponent fighter is in Jab Recovery. Nothing else (no walking, no guard). | the opponent fighter is free again after the plan's last punch started | Recover |
| **Recover** | Back off: `MoveAxis` -1 for B ticks, B from `recover.backOffMinFrames` to `backOffMaxFrames`; then stand (`MoveAxis` 0) for P ticks, P from `pauseMinFrames` to `pauseMaxFrames` (one roll each, on entry). Guard never held, no presses. | B + P ticks done | Approach (new plan) |
| **Defend (step 2)** | Guard: `GuardHeld` for `defend.guardHoldFrames` ticks. Slip: one fresh press of SlipLeft or SlipRight (one roll, half each), then nothing. | guard: hold time done; slip: the fighter is free again | Measure if perceived gap <= current plan's attack gap + `rangeSlackM`, else Approach (a new Measure wait is drawn; the plan is kept) |

**Defence roll (step 2).** On each tick where the delayed snapshot shows a **new player punch** (its state is a punch in Startup and the snapshot before was not Startup of the same punch, so a cancelled double jab or a flow punch counts as new) the brain rolls once if all hold: it is in Approach, Measure or Recover; the opponent fighter is free; the perceived gap <= that punch's `reachM` + `defend.maxGapOverReachM`. Roll: guard with `defend.guardChance`, slip with `defend.slipChance`, else nothing. Guard or slip -> Defend. Measure's guard and Defend's guard are the same key; holding it in Measure then entering Defend changes nothing visible.

**Being hit.** When the player's punch Landed on the opponent (step 6 of the bout), the brain goes to Recover (new B and P) if it was in Approach, Measure or Attack; any press of the plan not yet made is dropped (a punch already started plays to its end by the move rules). In Recover or Defend a hit changes nothing (prevents an endless back-off loop).

**Escape / New Game:** a new ring builds a new bout and brain (Start, empty history, new seed). Nothing carries over.

**Why this is forgiving (each is a data value):** the AI reacts 0.30 s late (longer than every player startup, so a lone jab is never defended), it stops and drops its guard for 0.25 s before every attack (the tell), it attacks at most one plan at a time (one punch or a One-Two, never a longer chain), after every attack it backs off and stands with its guard down for about 0.7 to 1.4 s (the counter window), a clean hit on it makes it back off, and it defends only half the punches it sees in time (step 2). It uses the same reach as the player, so stepping back out of range always works.

### 4. Outcome of a punch (Core, shared by both fighters)
Resolved on the attacker's first Active tick (the tick `Contact` is reported today, or would be), against the defender's state after both fighters ticked:

| Order | Condition | Outcome |
|---|---|---|
| 1 | `PunchWillLand` false (out of reach, or a short head miss) | **Missed** |
| 2 | defender `IsEvading` and the punch is a Jab or Cross and its `Target` is Head | **Slipped** |
| 3 | defender `IsBlocking` | **Blocked** |
| 4 | otherwise | **Landed** |

- Hooks and uppercuts are never Slipped, and body punches are never Slipped (the slip moves the head). A slipping defender is not blocking, so rows 2 and 3 never compete.
- A defender in the middle of its own punch (including a punch thrown out of guard, `IsBlocking` false) is Landed on.
- **Step 1:** the AI never guards or slips, so the player's punches are Missed or Landed exactly as today's Contact rule. **Step 2:** the same table applies to them.
- Landed triggers what a landed punch triggers today: the struck boxer's `HitReaction` (struck part from the target), the glove squash, and for the player's punches only, the Contact text and camera push-in. Blocked, Slipped and Missed trigger no reaction, no squash and no push-in.

### 5. What the player sees (Godot adapter)
- **The opponent moves and punches.** `OpponentController` reads the bout's opponent fighter each tick: root world X = -(Core X); legs from `FighterFootwork.Tick` with the walk distance of this tick along its facing (so the shuffle step of #14 plays when it walks, and the bounce when it stands); upper body and arms from `PoseBlend.From(state, phase, phaseFrame, its stance)` through its `FighterAnimator`, exactly as the player is posed (guard pose, punch extension, torso turns, slips, the smoothed lean). Southpaw is mirrored as for the player.
- **Its landing punches meet the player's body.** A CPU punch with `PunchWillLand` true uses the same landed-punch look as the player's (punch-contact.md A, head-body-punches.md Design 3 and 3b): the plan aims at the **player's** current posed surface (bounce and running reaction included), the glove stops on it, the arm solve keeps the limbs. A CPU short head miss and a far miss are posed like the player's. The head-reach check for CPU punches is the existing helper with attacker and struck boxer swapped.
- **The player reacts when hit.** `FightController` owns a `HitReaction` for the player (same `hit-reaction.json`, same rules) and passes it to the player's animator; it is registered one tick after a Landed CPU punch, struck part from the CPU's target, glove side from the CPU's stance, attacker facing -1. Feet, legs and root never move from a reaction (as for the opponent).
- **CPU text.** A new label `CpuLabel` (default font, white with black outline like the Contact text, same size as the Combo label) directly under the Combo label shows `CPU <Punch>: <Outcome>` for `feedback.cpuTextFrames` ticks on the CPU punch's first Active tick: `<Punch>` is `Jab` or `Cross`, `<Outcome>` is `Landed`, `Blocked`, `Slipped` or `Missed`. A newer one replaces it and restarts the count (reuse `ContactBanner`). One `GD.Print` line per CPU outcome.
- **(step 2) Player punches that are stopped.** In the existing Contact label: `Blocked: <punch>` or `Slipped: <punch>` (punch name as in the Contact text, e.g. `Blocked: Lead Hook`), for `feedback.contactTextFrames`. A Landed player punch shows `Contact: <punch>` as today; a Missed one shows nothing, as today. `ContactLanded` and `ImpactLanded` fire only for Landed (so the camera push-in and the opponent's reaction follow only real hits).
- **Not changed:** the camera (it already follows both X and keeps both in frame), the round clock, the HUD target label, the combo label (it names the player's combos only; the CPU's One-Two shows no combo name), the controls hint, all data files other than the new one.
- **`AiSwitch.Enabled`** (global, default true, like `FootworkSwitch`): false builds the bout with no brain, so the opponent stands and bounces exactly as on main and every existing smoke check runs unchanged. The smoke may also set a fixed seed (`AiSwitch.Seed`, null = a new seed per fight).

### Known limitation (see QUESTION Q3)
The struck boxer's raised guard gloves are still not part of the hit surface (punch-contact.md known limitation, #22 X3 not built). So in step 2 a player punch that is **Blocked** still visibly travels to the face and passes through the raised gloves, with no reaction and the text `Blocked: Jab`. Likewise a CPU punch the player blocks. A **Slipped** punch travels to where the head was before the slip (the struck pose does not include the slip's sideways head move); the head is visibly off to one side. The outcome is correct; only the glove path is approximate.

## Acceptance criteria
AC1 to AC19 are xUnit tests in `tests/Core.Tests` using the shipped `ai-opponent.json`, `player-moves.json` and `fighters.json` (all numbers derived from the files, not typed into tests). "Passive player" = a player input with nothing pressed, standing at a given X. "Scripted source" = a test random source returning a given list of numbers. "Seeded" = the game's random source with a fixed seed. AC20 to AC28 are smoke-scene checks (headless, `AiSwitch.Seed` fixed, scripted player input) or the playtest.

**Data (step 1; step 2 reads `measure.guardChance` and `defend.*`)**
- AC1. **Given** the shipped `data/balance/ai-opponent.json`, **when** parsed, **then** it yields every key of Balance values with the shipped numbers; **and given** a copy with a key missing, a frame count not a whole number or outside its range, a min above its max, `measure.tellFrames` above `measure.minFrames`, a chance outside 0 to 1, `defend.guardChance` + `defend.slipChance` above 1, a negative weight or all three weights 0, or a distance outside its range, **when** parsed, **then** it throws `AiDataException` (name is the developer's call) and the message names the bad key.

**Same rules, AI off, determinism (step 1)**
- AC2. **Given** a bout with no brain (AI off) and any scripted player input (walk, every punch, chains, slips, guard, L), **when** run, **then** the player's `X`, `State`, `Phase`, `PhaseFrame`, `Contact`, `ComboName` and `ChainLength` equal a lone `PlayerFighter` built as today on every tick, and the opponent's world X stays `ring.opponentX` (player-controls AC16 still holds with AI off).
- AC3. **Given** a seeded bout run for 3 minutes (10800 ticks) against a scripted player, **when** the opponent's `FighterInput` of every tick is recorded and replayed into a fresh `PlayerFighter` built the same way (same start, same per-tick `OpponentX`), **then** its `State`, `Phase`, `PhaseFrame`, `X`, `Contact` and `ChainLength` equal the bout's opponent on every tick (the AI has no rule of its own); **and** the brain's API returns only a `FighterInput` (it has no access to set a fighter's state).
- AC4. **Given** two bouts with the same seed and the same scripted player input, **when** run 10800 ticks, **then** every tick's opponent input, both fighters' states and X and both outcomes are identical; **and given** two different seeds, **then** at least one tick differs.

**States and transitions (step 1)**
- AC5. **Given** a new bout and a passive player, **when** ticked, **then** the opponent input is empty for exactly `start.idleFrames` ticks and the brain state is Start; on the next tick it is Approach with `MoveAxis` +1.
- AC6. **Given** a passive player at `ring.playerX` and a scripted source choosing each plan and target in turn, **when** the AI approaches, **then** it walks forward exactly until the first tick the perceived gap <= that plan's attack gap (derived per plan and target, the Head plan using the head-reach query when it is smaller), then enters Measure and does not walk; **and** with a head-reach query returning less than `reachM`, the Head plan's attack gap uses it.
- AC7. **Given** Measure, **when** W is drawn, **then** W is a whole number in `measure.minFrames` to `maxFrames`; the Attack's first press comes exactly W ticks after Measure began; in the last `measure.tellFrames` ticks before it `GuardHeld` is false and `MoveAxis` is 0; **and given** the passive player is moved (scripted) so the perceived gap exceeds the attack gap + `approach.rangeSlackM` during Measure, **then** the brain goes back to Approach and keeps its plan.
- AC8. **Given** each plan forced by a scripted source, **when** the Attack runs at a gap inside reach, **then** `jab` presses Jab once, `cross` presses Cross once, `oneTwo` presses Jab and then Cross on the opponent fighter's first Jab Recovery tick, the cross cancels the jab (opponent `ChainLength` 2, the flow skip applies, the opponent's `ComboName` is One-Two on the cross's first Active tick); `BodyHeld` is true on every press tick exactly for a Body plan; and no other press, walk or guard happens during Attack.
- AC9. **Given** 2000 plans drawn by a seeded brain, **when** counted, **then** each plan's share is within 5 percentage points of weight / sum of weights and the Body share within 5 points of `attack.bodyChance` (test thresholds).
- AC10. **Given** an Attack whose last punch has ended, **when** the brain enters Recover, **then** `MoveAxis` is -1 for B ticks (B in `recover.backOffMinFrames` to `backOffMaxFrames`) and 0 for the next P ticks (P in `pauseMinFrames` to `pauseMaxFrames`), `GuardHeld` is false and no press is made on any of those ticks, and on the next tick it is Approach with a new plan (walking stops earlier only if the opponent reaches its own `movement.minX` bound, by the move rules).
- AC11. **Given** the opponent in Approach, Measure or Attack (before its last press), **when** a player punch Lands on it (bout outcome), **then** on the next tick the brain is in Recover with new B and P, and no further press of the plan is made; a punch it had already started runs to its end exactly by the move rules; **and given** Recover (or step 2 Defend), **then** a Landed punch changes nothing in the brain.

**Bout and outcomes (step 1)**
- AC12. **Given** the outcome table of Design 4, **when** each row is set up (attacker punch Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut; target Head and Body; defender Idle, Guarding, GuardRaising, a slip in Startup, Active and Recovery, and a defender in its own punch thrown out of guard), **then** the outcome is: Missed whenever `PunchWillLand` is false; Slipped only for Jab or Cross to the Head while the defender `IsEvading`; Blocked only while the defender `IsBlocking` (so GuardRaising is Landed); otherwise Landed; **and** the same table gives the same result for the player attacking the opponent and the opponent attacking the player.
- AC13. **Given** a bout with a forced CPU jab at a gap inside its reach, **when** the player holds S from at least `guard.raiseFrames` ticks before the CPU jab's first Active tick, **then** that outcome is Blocked; **when** the player presses Q (separately E) so that the CPU jab's first Active tick falls inside the slip's Active ticks before any counter punch, **then** it is Slipped; a CPU body jab against the same slip is Landed; **when** the player does nothing, **then** Landed; **when** the gap is above the jab's reach, **then** Missed.
- AC14. **Given** a seeded 3-minute bout where the player walks forward and back at random (scripted), **then** on every tick the root gap is at least `movement.minSeparationM` (within 1e-9), each fighter's Core X is inside its bounds, and the opponent's world X is the negation of its Core X; **and** the bout order of Design 2 is followed (a test fighter double that records call order, or equivalent).
- AC15. **Given** perception, **when** the player's state changes on tick T (scripted: a jab pressed on T), **then** the brain's snapshot shows the change exactly on tick T + `perception.delayFrames` and not before; **and** before the bout's tick `delayFrames` + 1 it sees the start snapshot.
- AC16. **Given** a seeded bout of 3 minutes against a passive player standing at the CPU's attack gap (separately: a player who holds S the whole time), **when** CPU punches are counted, **then** the average is between 12 and 36 punches per minute (test thresholds, printed; real elite amateurs throw about 20 per minute [S17][S18]) for each of 10 seeds; **and** against the guarding player every in-reach CPU punch is Blocked.
- AC17. **Given** any seeded bout with step 1 behaviour (no Defend; in step 2 the test sets `defend.guardChance` and `slipChance` to 0 in a copy, and separately checks that with defence on the gap is still at least `measure.minFrames`), **when** the CPU's punch presses are listed, **then** between the end of each Attack and the next Attack's first press there are at least `recover.backOffMinFrames` + `recover.pauseMinFrames` + `measure.tellFrames` ticks with no CPU punch press, and in the Recover ticks among them `GuardHeld` is false (the counter window).

**Defence (step 2)**
- AC18. **Given** a scripted source forcing "guard" (separately "slip", separately "nothing") and the brain in Approach, Measure or Recover with a free fighter, **when** the player starts a jab on tick T at a gap <= jab reach + `defend.maxGapOverReachM`, **then** the brain rolls exactly once, on tick T + `delayFrames`; with "guard" `GuardHeld` is true for exactly `defend.guardHoldFrames` ticks from that tick; with "slip" one slip press (side by the next roll) on that tick; with "nothing" no change; **and** a cancelled second jab (Double Jab) or a flow cross is a new punch and gets its own roll; **and** no roll happens in Start or Attack, when the fighter is not free, or beyond the gap limit; **and given** 2000 rolls (seeded), **then** guard, slip and nothing shares are each within 5 points of `guardChance`, `slipChance` and 1 minus both, and each slip side within 5 points of half the slips.
- AC19. **Given** Measure entered 2000 times (seeded), **then** the guard share is within 5 points of `measure.guardChance`; and in the tell ticks guard is never held. **And given** step 2 and the AI guarding, **when** a player punch in reach reaches its first Active tick while the opponent `IsBlocking`, **then** the outcome is Blocked, no `ImpactLanded` / `ContactLanded` is raised and the opponent's `HitReaction` stays inactive; the same for Slipped (a player jab or cross to the head while the opponent `IsEvading`).

**Godot adapter (smoke or playtest)**
- AC20. (step 1) **Given** the ring with `AiSwitch.Enabled` true and a fixed seed, a passive player, **when** it runs 3 seconds, **then** the opponent root stays still for `start.idleFrames` ticks, then moves toward the player (its world X decreases), its feet step while it walks (boxer-footwork walking rules apply to it: a planted foot does not slide, AC6 there) and both boxers stay inside the camera frame on every frame.
- AC21. (step 1) **Given** the opponent in each stance, **when** it throws a jab and a cross (forced plans), **then** its lead glove (left in orthodox, right in southpaw) extends for the jab and its rear glove for the cross with the torso turn of that stance, as player-controls AC24 / AC25 mirrored for facing -X; **and** a landing CPU punch's glove front is within `contact.touchToleranceM` + 1 cm of the player's target part at its contact tick and never inside the player by more than `contact.penetrationToleranceM` + 1 cm on any tick (punch-contact AC14 and head-body AC13 with the roles swapped).
- AC22. (step 1) **Given** a CPU jab that Lands on a passive player, **when** the tick after the contact is read, **then** the player's head (Head target) or torso (Body target) has moved away from the opponent per punch-contact AC14 with the roles swapped, the player root, legs and feet have not moved because of it, and `CpuLabel` reads `CPU Jab: Landed` for `feedback.cpuTextFrames` ticks; **and given** the player holds S, **then** `CPU Jab: Blocked` and no player reaction; **and given** the player slips into it, **then** `CPU Jab: Slipped` and no reaction; **and given** the gap is above reach, **then** `CPU Jab: Missed`.
- AC23. (step 1) **Given** the fight, **then** the player's controls, Contact text, combo label, target label, controls hint and camera push-in on the player's landed punches behave as before (the existing smoke checks pass with `AiSwitch.Enabled` true where they do not depend on a fixed opponent, and all of them pass with it false); the camera does **not** push in on CPU punches.
- AC24. (step 1) **Given** `AiSwitch.Enabled` false, **when** the whole existing smoke runs, **then** it passes unchanged and the opponent root never moves (punch-contact AC13 and the other fixed-opponent checks).
- AC25. (step 1) **Given** a fight in progress with the AI mid-attack and the player reacting, **when** Escape then New Game is chosen, **then** the new ring starts with the opponent at `ring.opponentX` in Start (still for `start.idleFrames`), no reaction on either boxer and no CPU text.
- AC26. (step 1) **Given** project.godot, **then** `[input]` is unchanged and `Smoke.CheckInputMap` passes unchanged.
- AC27. (step 2) **Given** the AI guarding (forced), **when** the player's jab reaches it in range, **then** the Contact label reads `Blocked: Jab`, the opponent does not react, the camera does not push in; **given** the AI slipping (forced) into a player cross to the head, **then** `Slipped: Cross`; **given** a player body jab into the slipping AI, **then** `Contact: Jab` and the opponent reacts.
- AC28. (step 2) **Given** the AI guarding in Measure and then its tell, **when** watched, **then** its gloves are in the raised guard pose while guarding and drop back to the stance pose during the last `measure.tellFrames` ticks before its punch (player-controls AC31 and AC32 for the opponent).

## Balance values
All tunable numbers live in `data/balance/ai-opponent.json` (new; draft values written, ranges in each block's `_comment`):
- `start.idleFrames` (60; 0 to 180).
- `perception.delayFrames` (18 = 0.30 s; 6 to 30). The AI's reaction time.
- `approach.insideReachM` (0.10; 0.00 to 0.30), `approach.rangeSlackM` (0.15; 0.05 to 0.40).
- `measure.minFrames` (30; 15 to 120), `measure.maxFrames` (75; min to 180), `measure.guardChance` (0.6; 0 to 1; step 2), `measure.tellFrames` (15; 6 to `minFrames`).
- `attack.jabWeight` (5), `attack.crossWeight` (3), `attack.oneTwoWeight` (2) (each 0 to 10, at least one above 0), `attack.bodyChance` (0.25; 0 to 0.6).
- `recover.backOffMinFrames` (20; 0 to 60), `recover.backOffMaxFrames` (40; min to 90), `recover.pauseMinFrames` (20; 10 to 90), `recover.pauseMaxFrames` (45; min to 120).
- `defend.guardChance` (0.35), `defend.slipChance` (0.15) (each 0 to 1, sum at most 1), `defend.guardHoldFrames` (30; 10 to 90), `defend.maxGapOverReachM` (0.2; 0.0 to 0.5). Step 2.
- `feedback.cpuTextFrames` (45; 20 to 120).

Read-only references: `data/balance/player-moves.json` (every move rule, `movement.*`, `guard.*`, `feedback.contactTextFrames`, `tickRate`); `data/balance/fighters.json` `ring.playerX`, `ring.opponentX`; `data/balance/hit-reaction.json` (the player's reaction uses the same blocks); `data/balance/footwork.json` (the opponent's walking uses the same step rules). No existing file changes. The seed is not a balance value (per fight in the game, fixed in smoke and tests).

**Tuning direction for the playtest:** harder = lower `perception.delayFrames`, lower `measure.*Frames` and `recover.*Frames`, raise `oneTwoWeight`, `defend.guardChance` and `slipChance`. Easier = the reverse. A difficulty setting is out of scope.

## Boxing notes
Sources: docs/boxing/sources.md. The opponent reuses the reviewed move rules of player-controls.md, head-body-punches.md and punch-variety-and-pace.md; their citations stand.
- A slip moves the head off the line of an incoming straight punch and is followed by a counter [S2][S3]; a slip does not evade hooks [S3]. This is why only a jab or cross to the head can be Slipped.
- A guard with the hands up and the elbows tucked protects the head and body against straight punches [S1][S3]; a blocked or deflected punch does not score, and contact on the arms generally does not score [S15]. This is why Blocked gives no reaction.
- A punch that stops short of the target does not score [S15] (Missed).
- Elite amateur men throw about 20 to 21 punches per minute on average [S17][S18]; the AI's forgiving default rate is set near that (AC16 bounds).
- Body punches make an opponent lower the hands so the attacker can then go to the head [S1][S2]; the AI does not use this tactic yet (its target is a plain random choice).

GAMEPLAY ABSTRACTION: the AI decides on what the player did 0.30 s earlier (a fixed perception delay) instead of a real boxer's reading of cues and anticipation — forgiving default; one number sets the difficulty. No claim is made about real human reaction times.
GAMEPLAY ABSTRACTION: the AI picks its next attack (jab, cross or One-Two, head or body) by fixed weights before it approaches instead of choosing punches from the opponent's position and openings [S2][S3] — a simple, readable and testable opponent.
GAMEPLAY ABSTRACTION: before every attack the AI stands still and drops any guard for 0.25 s (the tell) instead of disguising its punches — forgiving: the player can see a punch coming; real boxers try to avoid telegraphing.
GAMEPLAY ABSTRACTION: after every attack and after being hit the AI walks back and stands with its guard down instead of staying in range, defending or countering — a guaranteed counter window for a forgiving default.
GAMEPLAY ABSTRACTION: either slip side evades any jab or cross to the head instead of a side chosen to suit the incoming punch [S2] — side-on camera and two slip keys; the side rule is a boxing question below.
GAMEPLAY ABSTRACTION: a held guard blocks every punch, hooks, uppercuts and body punches included, and a guard still rising blocks nothing, instead of a guard that covers straights well [S1][S3] and other punches only with the right cover (elbow block against body hooks and uppercuts [S1][S3]) — one readable defence key.
GAMEPLAY ABSTRACTION: a punch's outcome (landed, blocked, slipped, missed) is decided on one tick from the defender's state instead of glove contact with the arms or head — the existing contact rule is a root-gap check; the glove does not collide with the raised guard (Known limitation).
GAMEPLAY ABSTRACTION: a landed punch has no damage, health or stamina effect for either boxer instead of scoring and accumulated damage [S15] — M1 adds them in a later task.
GAMEPLAY ABSTRACTION: both boxers move only along one line and the AI only walks forward and back instead of circling, cutting off the ring or using angles — roadmap M1 limits footwork.

## Boxing claims to verify (for boxing-consultant)
1. Slip and incoming punch side: which slip side (to the lead-hand side or rear-hand side) is taught against a jab and against a cross, for orthodox against orthodox and against southpaw? [S2] says the side depends on the punch; the game lets either side work (abstraction above). Is that acceptable, or should one side be required?
2. Does a slip evade an uppercut? The spec says no (only jab and cross to the head can be slipped). [S3] covers hooks only; confirm or mark as abstraction.
3. A high guard against hooks and uppercuts to the head: is "guard blocks it" defensible as an abstraction, or does a source say the high guard is weak against them?
4. The tell: is there an allowed source on boxers setting their feet (stopping) before punching, which would make the stop-before-attack a real cue rather than only a game cue? If not, it stays an abstraction.
5. Backing off after a combination: is retreating out of range after an attack a taught pattern (e.g. "punch and move out")? If not sourced, it stays an abstraction; no claim is made.
6. Punch rate: is 12 to 36 punches per minute a fair band around [S17][S18] for a forgiving sparring partner (no claim beyond the averages is made)?

## Out of scope
- Health, damage, stamina, knockdowns, KO, scoring, points decision, round end, HUD bars (later M1 tasks).
- Difficulty levels or a difficulty menu; an adaptive or learning AI; per-boxer AI styles from the roster stats (stats stay display-only).
- The AI throwing hooks or uppercuts, body-then-head tactics, combinations other than the One-Two, feints, counters out of its own slip, punches out of its guard.
- The AI reacting to the player's hooks and uppercuts differently from straights (the defence roll treats every punch alike).
- Lateral movement, circling, clinches, ropes and corners behaviour, cutting off the ring.
- A stronger visual tell (wind-up pose, glow, sound) — a later tech-artist task if wanted (QUESTION Q2).
- Guard collision (the glove stopping on raised gloves, #22 X3) and a slip-aware struck surface (Known limitation, QUESTION Q3).
- Camera push-in or shake for CPU punches; impact puff (#22 X1); sound.
- Any change to the player's keys, move timings, reach, cancels, buffer, combos or the contact geometry; any new InputMap action.
- Gamepad, rebinding, pause, settings. Any external asset (image, model, font, sound). Writing code or tests (this is a spec).

## Amendments to other specs (applied after G2)
1. **player-controls.md:** "Idle opponent" and AC16 hold only with `AiSwitch.Enabled` false; with the AI on, the opponent's X moves and the player's forward bound is its current X - `minSeparationM` (AC13 there: "opponentX" means the opponent's X on that tick). Out of scope loses "Opponent AI or any opponent movement, punches, blocking, slipping". The deferred "which slip side clears which punch" is decided here (either side, abstraction; pending boxing claim 1).
2. **punch-contact.md:** section B "Only the opponent is struck": the player is now also struck, by the same reaction; AC11, AC13 (opponent root never moves) hold with `AiSwitch.Enabled` false.
3. **head-body-punches.md / punch-variety-and-pace.md:** the Contact rule is unchanged; in step 2 a Contact against a blocking or evading opponent is Blocked or Slipped (Design 4 here) and raises no `ContactLanded` / `ImpactLanded`.
4. **boxer-footwork.md:** "the idle opponent bounces on a fixed cycle" holds with AI off; with AI on the opponent's walking uses the same step rules.

## QUESTIONS
**For the client (through the Producer):**
1. (Q1, size) The whole feature is about 450 to 560 production lines, over the ~400-line limit. Ship it in **two PRs** (step 1: the opponent attacks and you can block, slip or get hit; step 2: the opponent also guards and slips your punches)? Recommended: yes, you can play against an attacking opponent after step 1.
2. (Q2, tell) The only warning before a CPU punch is that it stops in range and (if guarding) drops its guard for 0.25 s, then punches with normal speed (a jab is out in 0.08 s). Is that readable enough, or do you want a visible wind-up (a later tech-artist task)? Recommended: try it at the playtest first.
3. (Q3, known limitation) When a punch is blocked, the glove still visibly reaches the face through the raised gloves (text says `Blocked`, nobody reacts). OK for now, with guard collision (#22 X3) as a later task?
4. (Q4, difficulty) Forgiving defaults: the CPU reacts 0.3 s late, attacks about every 2 to 3 s (one jab, cross or One-Two), backs off with its guard down after each attack and after being hit, and (step 2) defends about half the punches it sees in time. OK as the starting point?

**For the Producer:** ESCALATE: producer — re-classify (diff estimate over ~400 lines; three systems). Two-step split proposed above.
**For boxing-consultant:** "Boxing claims to verify" 1 to 6.
**For tech-artist:** none now (no new visuals: the opponent uses the existing animator, footwork and reaction). Q2 may create one later.
**For the developer (no client answer needed):** `FighterInput` stays the only brain output; do not give the brain a reference to the fighter beyond a read-only state view. The random source must be an interface so tests can script rolls; do not assert exact sequences of a library RNG. Keep all existing tests untouched: `PlayerFighter`'s constructor and behaviour with a fixed opponent must not change. The player's struck pose (for the CPU's landing plan) is built like `OpponentController.Struck` today. `AiSwitch.Enabled` false must produce today's game exactly (AC2, AC24).

## Playtest checklist
Five things the client checks by hand at G3 (step in brackets).
1. (step 1) Start a fight and do nothing: for about a second the opponent just bounces, then it walks toward you with its feet stepping, stops at punching distance, waits a moment, and throws a jab, a cross or a quick jab-cross. Each time "CPU Jab: Landed" (or Cross) appears and your boxer's head or body rocks back. Then it backs off a little and stands with its hands at rest before coming again.
2. (step 1) Hold S as it comes in: its punches show "CPU Jab: Blocked" / "CPU Cross: Blocked" and your boxer does not rock. Now let go and press Q or E just as you see it stop and start its punch: some jabs and crosses show "CPU ...: Slipped" (body punches still land). Walk back out of its range: its punches show "Missed".
3. (step 1) Counter it: right after its attack, while it backs off with its guard down, walk in and land a jab or a One-Two: your "Contact" text and the camera push-in appear as before, it rocks back and it backs off again. Both boxers stay on screen all the time, wherever you walk.
4. (step 1) Play a minute in each stance and with both boxers as the opponent: its jab uses its front glove and its cross its back glove (mirrored for southpaw), its glove stops on your head or body instead of passing through, and Escape then New Game starts a fresh fight with the opponent back at its start. It should feel beatable: it never throws long flurries and always leaves you a moment to hit back.
5. (step 2) Its guard: while it waits in range it sometimes holds its gloves up; punch into that guard and you see "Blocked: Jab" with no reaction and no camera push-in. Watch its gloves drop just before it punches (the tell) and hit it then. Throw a few one-twos: now and then it slips or covers the second punch ("Slipped: Cross" or "Blocked: Cross"), but a single jab usually gets through.
