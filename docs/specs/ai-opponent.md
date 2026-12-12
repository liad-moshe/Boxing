# Spec: AI opponent that fights back

Status: APPROVED (G2, 2026-12-13)   Issue: #35

Builds on docs/specs/player-controls.md (#10/#12), punch-contact.md (#21), head-body-punches.md (#24), boxer-footwork.md (#14) and punch-variety-and-pace.md (#27). It replaces the "idle opponent" of those specs; the amendments are listed at the end and are applied after G2. The earlier attempt (branch task/35-ai-opponent-fighting, PR #37) is not used.

## Size and order of work (read first)
The whole feature touches more than three systems: (1) Core fight rules (`PlayerFighter` with a moving opponent, a new pure "bout" that ticks both fighters, hit outcome), (2) a new Core AI brain with its tuning and seeded random numbers, (3) the opponent adapter (root movement, arms, footwork), (4) the player adapter (the player's boxer reacts when hit, HUD text). So it ships in **ordered steps, each its own PR and G3 playtest**, under one G2 approval. Steps are written **(1a)**, **(1b)**, **(2)**, **(3)** below so they are never confused with `[S#]` citations.

| Step | Content | Systems | Estimate (prod / tests) |
|---|---|---|---|
| **1a. The opponent moves** (ships first) | Both fighters move. The AI walks in to jab distance, holds there, follows a retreating player, never attacks yet. Bout tick order, mirrored coordinates, seeded random numbers, the tuning file, the one-range-query rule. | Core rules, Core AI, opponent adapter | 150 to 200 / 150 to 200 |
| **1b. The opponent attacks** | Think, tell, attack (jab, cross, One-Two, body jab, body jab then cross), recover and back off, cooldown. A landed CPU punch makes the player's boxer react and shows `Hit by CPU: <punch>`. | Core AI, opponent adapter, player adapter | 150 to 200 / 150 to 220 |
| **2. Defence rules (both boxers)** | Hit outcome: a guard blocks head punches, a slip evades straight head punches; `You blocked` / `You slipped` / `Blocked` / `Slipped` texts. Makes the player's existing guard and slip work against the CPU. | Core rules, both adapters (text and reaction only on a landed hit) | 80 to 120 / 120 to 160 |
| **3. The opponent defends** | The AI reads player punches and sometimes guards or slips (forgiving chances) and sometimes counters after a slip. | Core AI, opponent adapter (poses already exist) | 100 to 150 / 150 to 200 |

If step 1a or 1b still passes about 400 diff lines, the Producer may ship 1a and 1b as they are written (each is already independently playable). Every acceptance criterion carries its step tag. Optional extra X1 (the CPU's glove stops on the player's body) would be a step 4 with its own addendum (QUESTION C5).

## Goal
The opponent stops being a punching bag: it walks in, picks its moment, throws jabs, crosses and one-twos with the same rules as the player, backs off, and later guards and slips. It is tuned **forgiving** (vision client decision): it warns before it attacks, throws one short plan at a time with a back-off and a cooldown after it, and leaves openings, so a new player can read it and learn the basics. Every outcome stays readable from the side-on camera (vision pillar 1), with code-only visuals (pillar 2).

## Player story
As a player, I want an opponent that comes at me, attacks with readable timing and defends sometimes, so that I have to use distance, guard, slips and my own punches like in a real sparring round instead of hitting a statue.

## Controls
**The AI has no controls and adds no key.** It drives its own fighter through the same `FighterInput` value the keyboard fills for the player. No InputMap action is added, removed or re-bound; docs/kb/input-map.md is unaffected (no clash). The player's keys are unchanged:

| Action | Key | Notes |
|---|---|---|
| (none added) | — | The CPU is driven by the AI brain in `src/Core`, not by input actions. |
| fight_forward / fight_back | D / A | Unchanged. Walking back out of a CPU punch's reach during its tell makes it miss (step 1b). |
| fight_guard | S (held) | Unchanged keys. From step 2 a held guard (Guarding) blocks the CPU's head punches. |
| fight_slip_left / fight_slip_right | Q / E | Unchanged keys. From step 2 a slip's Active window evades the CPU's jab or cross to the head. |
| every punch key, fight_body, Esc | as today | Unchanged. |

### On-screen feedback (code only, default font, same white-with-black-outline style as the Contact text)
- **(1b) `HitTakenLabel`:** top centre, directly under the `ComboLabel`. Text `Hit by CPU: Jab` / `Hit by CPU: Cross` (the punch name as in the Contact text), in a warm red code constant so it never reads as the player's own contact. Shown for `feedback.contactTextFrames` ticks (player-moves.json); a newer one replaces it and restarts the count (the `ContactBanner` class may be reused). One `GD.Print` line per CPU hit.
- **(2)** The same label reads `You blocked: Jab` or `You slipped: Cross` when the player defends a CPU punch; the player's own `Contact` label reads `Blocked: Jab` or `Slipped: Jab` when the CPU defends one of the player's punches (possible from step 3).
- The controls hint, the `AimLabel` and the CPU's floating `Tag` are unchanged.

## What exists today (baseline)
- `PlayerFighter` holds a fixed `OpponentX` set in its constructor; its walk bound is `OpponentX - movement.minSeparationM`. Contact is reported on a punch's first Active tick when the root gap is within its `reachM` (and, for a Head punch, the head-reach check said yes on its start tick).
- `OpponentController` (game/) only feeds the opponent's footwork bounce and its hit reaction; it has no fighter, never moves and never punches. `FightController` owns the player's `PlayerFighter` and raises `ContactLanded` / `ImpactLanded`. `HitReaction` (Core) already takes the struck boxer's facing and the striking glove's side "so a future opponent attack can reuse it".
- The discarded attempt stuttered because a head-reach query (`PunchContact.HeadReachLimit`, a scan of about 50 plans) ran several times per tick, costing 60 to 75 ms per tick. This spec forbids it in the tick loop (rule P1, AC9, AC10, AC22).

## Design

### Part B: the bout (Core, step 1a)
- **B1. Moving opponent.** `PlayerFighter` gets an opponent position that can change each tick (for example `Tick(input, opponentX)` or a setter; the developer's call). The walk bound is recomputed every tick from the current opponent position. Reach, `PunchInReach`, `PunchWillLand` and `Contact` use the gap of the current tick. With an opponent position that never changes, every existing behaviour and test is unchanged.
- **B2. Same rules for the AI.** The CPU is a second `PlayerFighter` built from the same `MoveSet` (player-moves.json): the same timings, reach, guard, slips, buffer, named follow-ups, flow skip and reset. It works in its own **mirrored** coordinates: its X is minus its world X, and its opponent position is minus the player's world X. So its "forward" (`MoveAxis` +1) is toward the player, its start is `-ring.opponentX`, its back bound is `movement.minX` (world `-movement.minX`), and the minimum separation is the same. The CPU's stance only changes which glove the adapter moves (as for the player).
- **B3. Bout tick (pure, one call per physics tick).** A Core type (name is the developer's call, e.g. `Bout`) owns both fighters and the brain and does, in this order: (1) tick the player with the keyboard input and the CPU's current world X; (2) compute the root gap **once** (the one range query of this tick, P1); (3) ask the brain for the CPU's `FighterInput`, giving it a read-only view (the gap, the CPU fighter's state, phase and phase frame, the player's state, phase, phase frame and target, the tick number, and whether a player punch landed on the CPU on the previous tick); (4) tick the CPU with that input and the player's new mirrored X; (5) decide the hit outcome of each fighter's `Contact` of this tick (Part H; in steps 1a and 1b every Contact is Landed). The adapter calls it exactly once per physics tick from one node; both controllers then read it.
- **B4. Walk freeze.** On any tick on which the player is in a punch (any phase), the brain's `MoveAxis` is 0. This keeps the gap constant for the whole of every player punch, which is what the landed-glove look of #21 and #24 assumes (it plans the glove from the punch's first tick). The player may walk during the CPU's punches (stepping out of range is a taught defence [S2][S3][S19]).
- **B5. Random numbers.** The brain uses its own small deterministic generator in Core (an integer algorithm such as SplitMix or xorshift written in the code, not `System.Random`), seeded from `randomSeed`, giving numbers in [0, 1). It draws only at the decision points named in Part A and Part D, a fixed number of draws per decision, so the same seed and the same player input give the same fight tick for tick. Each new ring (New Game) starts a fresh brain with the same seed.
- **B6. Switch.** A global adapter switch (like `FootworkSwitch`, e.g. `AiSwitch.Enabled`, default on) turns the AI off: the CPU then stands and bounces exactly as on main. The smoke uses it for every existing check that assumes a still opponent.

### Rule P1: per-tick cost
- The brain gets the gap as a number in its view. It has no reference to a fighter, `PunchContact`, `BodySurface`, a head-reach function or any geometry; its constructor takes only the AI tuning, the move data it needs (reach values, frame counts) and the seed. Comparing the one gap with reach values from data is free; computing another distance is not allowed.
- In steps 1a to 3 the CPU's fighter has **no head-reach check** (its Head punches land on the root-gap rule alone; see Known limitations), so no AI code calls `HeadReachLimit` or plans a glove. The player's existing head-reach check is unchanged: asked once on the tick a player Head punch starts.

### Part A: the brain's offence (steps 1a and 1b)
Brain states (these are the brain's own states, not `FighterState`):

| State | MoveAxis | Presses | Leaves when |
|---|---|---|---|
| **Wait** (start) | 0 | none | `start.delayFrames` ticks have passed -> Approach |
| **Approach** (1a) | +1 | none | gap <= `approach.engageGapM` -> Stalk |
| **Stalk** (1a; rolls from 1b) | 0 | none | gap > `engageGapM` + `reengageMarginM` -> Approach; an attack roll succeeds -> Tell (1b) |
| **Tell** (1b) | 0 | none, for exactly `attack.tellFrames` ticks | tell over -> Attack; a player punch landed on the CPU -> Recover |
| **Attack** (1b) | 0 | the plan's punches (below) | the CPU fighter is free after the plan's last punch, or a press expired unstarted -> Recover |
| **Recover** (1b) | -1 for `recover.backOffFrames` ticks, then 0 | none | back-off over -> Approach (or Stalk if gap <= `engageGapM`) |
| **Defend** (3) | 0 | guard held, or one slip press and maybe one counter press (Part D) | guard released or slip over without a counter -> Stalk (or Approach by the gap rule); counter thrown -> Recover |

All `MoveAxis` values are subject to the walk freeze (B4). A landed player punch moves the brain to Recover only from Approach, Stalk or Tell (A5); in Attack, Recover or Defend it changes nothing in the brain.

- **A1. Approach and Stalk (1a).** In step 1a there are no rolls: the AI approaches, stalks, follows a retreating player and never attacks.
- **A2. Attack roll (1b).** In Stalk, once the cooldown is over (no tell may start until `recover.cooldownFrames` ticks after the last Recover entry), the brain draws one number every `stalk.thinkIntervalFrames` ticks counted from entering Stalk; below `stalk.attackChance` -> Tell.
- **A3. Plan choice and tell (1b).** On entering Tell the brain draws one number and picks a plan from `attack.plans` by weight. For `tellFrames` ticks it stands still and presses nothing (the readable warning: the CPU visibly stops and holds). A player punch that lands on the CPU during the tell cancels it (-> Recover, nothing is thrown). If the player walks out of reach during the tell, the CPU throws anyway and misses (stepping back is rewarded).
- **A4. Attack (1b).** The first punch is pressed on the first tick after the tell, aimed by its suffix (`:body` -> `BodyHeld` true; none or `:head` -> false). A second punch is pressed on tick (first punch's first Recovery tick + `attack.followUpDelayFrames`); because every two-punch plan is the start of a `combos.list` entry, it cancels as a named follow-up exactly like the player's One-Two (flow skip included). Each punch is one fresh press (never held, never repeated); the input buffer, the reset and every other rule apply as for the player.
- **A5. Recover (1b).** Entered when the plan ends, or when a player punch lands on the CPU while it is in Approach, Stalk or Tell. It backs off (`MoveAxis` -1, subject to the walk freeze and its bound) for `backOffFrames` ticks, then approaches again. Entering Recover starts the cooldown.
- **A6. No attack while busy.** The brain never presses a punch while its fighter is in a slip or a punch other than the plan's follow-up tick, and never presses guard during a plan.

### Part H: hit outcome (step 2; both fighters, the same rule)
Decided at the end of the bout tick (B3 step 5) for each Contact of that tick, using the **defender's** state after both fighters ticked:
- **H1. Blocked:** the defender `IsBlocking` (Guarding; GuardRaising does not block) and the punch's target is **Head**. Any punch kind.
- **H2. Slipped:** not blocked, the defender `IsEvading` (a slip's Active window, either side) and the punch is a **Jab or Cross** with target **Head**. Hooks, uppercuts and every body punch are not evaded.
- **H3. Landed:** everything else (body punches through a guard, hooks and uppercuts through a slip, any punch on a fighter that is neither).
- **Effects.** Only a Landed outcome gives the struck boxer's hit reaction, the glove squash, the camera push-in (player punches only, as today), the `Contact:` text (player punches) or `Hit by CPU:` text (CPU punches), and counts as "a player punch landed on the CPU" for A3/A5. Blocked and Slipped give only their text. In steps 1a and 1b every Contact is Landed (no rule change for the player: the CPU never guards or slips before step 3).

### Part D: the brain's defence (step 3)
- **D1. Read.** When a player punch starts on tick S, the brain reads it once, on tick S + `defence.reactDelayFrames`, if: the brain is in Approach, Stalk or Recover; the CPU fighter is Idle, GuardRaising or Guarding; the gap is within that punch's `reachM`; and the defence cooldown is over. It draws one number r: **guard** if r < `guardChance` and the punch's target is Head; else **slip** if r < `guardChance` + `slipChance` and the punch is a jab or cross to the Head; else nothing. (A guard roll against a body punch, or a slip roll against a hook, uppercut or body punch, does nothing: the AI only picks a defence that can work, rules H1 and H2.)
- **D2. Guard.** `GuardHeld` true for `guardHoldFrames` ticks from the read tick, then released. **Slip:** one more draw picks the side (left below 0.5); the slip is one fresh press on the read tick.
- **D3. Counter.** When the CPU slipped, one draw on the read tick: below `counterChance` it presses `defence.counterPunch` (head) on the tick its slip reaches `punchCancelFromActiveFrame`, so it fires through the same slip-counter rule as the player's (punch-variety-and-pace S2). Then -> Recover.
- **D4. Cooldown.** No new read for `defence.cooldownFrames` ticks after a defence starts. After a guard or slip without a counter, the brain returns to Stalk (or Approach by the gap rule).

## Known limitations (decided here)
- **(1b to 3) The CPU's glove does not stop on the player's body.** Its punches are posed like a missed player punch (fixed `visual.punchExtendH`, no arm solve), so at a gap well under its reach the glove can look sunk into the player. The CPU attacks from `engageGapM` (just inside the jab's reach), which keeps this small at its own attack distance; it shows only if the player walks in close. The fix is extra X1 (step 4). QUESTION C5.
- **(1b to 3) No head-reach shortening for the CPU** (rule P1): a short-armed CPU's head jab lands at the far end of the root-gap reach where the player's would be a short miss. X1 would add it as a table built once per ring.
- **(2 and 3) A blocked punch's glove still travels to the face** (the struck boxer's guard gloves are not part of the hit surface, punch-contact known limitation, #22 X3).
- **(1b) While the player's own upper body is rocked by a CPU hit,** the player's next landing glove may stop a few centimetres off the CPU's surface (the plan does not include the attacker's own reaction).

## Acceptance criteria
Core ACs are xUnit tests in `tests/Core.Tests` using the shipped `ai-opponent.json`, `player-moves.json` and `fighters.json` (every number derived from the files, not typed into the tests). Adapter ACs are headless smoke checks (scripted input as in `SmokeFight`) or the playtest. "A tick" is one bout tick (B3). "Both stances" means the CPU in Orthodox and in Southpaw.

**Data and determinism (1a)**
- AC1. (1a) **Given** the shipped `data/balance/ai-opponent.json`, **when** parsed, **then** it yields every key listed in Balance values with the shipped numbers; **and given** a copy with a missing key, a frame count that is not a whole number or outside its range (comments in the file), `engageGapM` not above `movement.minSeparationM` or above the smallest first-punch `reachM` of the plans, a chance outside 0 to 1, `guardChance` + `slipChance` above 1, an empty plan list, a plan with 0 or more than 2 punches, a punch name other than `jab` or `cross`, an unknown suffix, a non-positive weight, a duplicate plan name, a 2-punch plan that is not the start of a `combos.list` entry, or a `counterPunch` other than `jab` or `cross`, **when** parsed, **then** it throws and the message names the bad key or plan.
- AC2. (1a) **Given** the generator seeded with `randomSeed`, **when** 1000 numbers are drawn twice from fresh generators, **then** the sequences are identical, every number is in [0, 1), the first five are pinned in the test (recorded once by the developer), and a different seed gives a different first five; **and** the generator does not use `System.Random`.
- AC3. (1a) **Given** a scripted player input sequence of 3 minutes (10800 ticks: walking both ways, every punch, guard, slips) run twice through fresh bouts with the same seed, **when** compared tick by tick, **then** the CPU's `FighterInput`, brain state, fighter state, phase and world X are identical (from 1b this includes the plans chosen; from 3 the defences).

**The bout and the moving opponent (1a)**
- AC4. (1a) **Given** a `PlayerFighter` whose opponent position never changes, **when** every existing `tests/Core.Tests` test runs, **then** all pass unchanged; **and given** an opponent position that changes every tick, **then** on every tick the fighter's X is within `movement.minX` and (opponent position - `movement.minSeparationM`), and `PunchInReach` and `Contact` use that tick's gap.
- AC5. (1a) **Given** a new bout, **then** the player is at `ring.playerX` and the CPU at world `ring.opponentX`; **when** any script runs, **then** on every tick the CPU's world X equals minus its fighter's X, the gap is never below `movement.minSeparationM` (within 1e-9), the CPU's world X is never above `-movement.minX`, and the order of B3 holds: the player's tick uses the CPU position of the previous tick and the CPU's tick uses the player's position of this tick.
- AC6. (1a) **Given** a bout with the player standing still at `ring.playerX`, **when** it runs, **then** the CPU's `MoveAxis` is 0 for the first `start.delayFrames` ticks, then +1 (toward the player) on every tick until the gap is at or below `approach.engageGapM`, then 0 (Stalk), and its X changes per walking tick by exactly `walkSpeedMps` / `tickRate` (the player's walk rule); **and when** the player then walks back so the gap exceeds `engageGapM` + `reengageMarginM`, **then** the CPU walks in again on the next tick and stops again at or below `engageGapM`; **and** a gap between `engageGapM` and `engageGapM` + `reengageMarginM` never makes a Stalking CPU walk.
- AC7. (1a) **Given** any script, **when** the player's state is a punch (any phase) on a tick, **then** the CPU's `MoveAxis` on that tick is 0; **and** the gap on every tick of a player punch equals the gap on its first tick.
- AC8. (1a) **Given** step 1a, **when** a 3-minute script runs with the player standing in range, **then** the CPU never presses a punch, guard or slip.

**Per-tick cost (1a; rule P1)**
- AC9. (1a) **Given** a bout built with a counting range probe (a test hook that replaces the gap computation), **when** 10800 ticks of any script run, **then** the probe is called exactly 10800 times (once per tick); **and** the brain type's constructor parameters are only the AI tuning, move data values and the seed, and it holds no field of type `PlayerFighter`, `PunchContact`, `BodySurface` or a delegate (checked by reflection).
- AC10. (1a) **Given** the 3-minute script of AC3, **when** the whole bout (both fighters and the brain) is ticked 10800 times in the test build, **then** it takes less than `checks.coreBudgetMs` milliseconds in total (the test prints the time); **and given** the smoke scene with the AI on, **when** a 20-second scripted fight runs (player walking in and out, jabbing, guarding), **then** after the first 30 ticks the longest physics tick of the fight nodes (measured with `Time.GetTicksUsec` around their `_PhysicsProcess` bodies) is below `checks.maxTickMs` (printed), and no AI code calls `HeadReachLimit` (a call counter on the adapter's head-reach entry stays at the number of player Head punch starts).

**Opponent adapter (1a, smoke or playtest)**
- AC11. (1a) **Given** the ring with the AI on, **when** 4 seconds pass with no input, **then** the CPU's root X decreases toward the player, its feet shuffle (footwork gets the CPU's walk distance as for the player: lead foot first going forward, rear first going back), it stops with the gap at or below `engageGapM`, and both boxers stay inside the camera frame on every frame; **and given** `AiSwitch.Enabled` false, **then** every existing smoke check passes unchanged and the CPU's root never moves.
- AC12. (1a) **Given** Escape and New Game, **then** the new ring starts with a fresh brain in Wait, the CPU at `ring.opponentX` and no leftover reaction or label.

**Offence (1b)**
- AC13. (1b) **Given** a CPU in Stalk with the cooldown over, **when** it stays in Stalk, **then** it draws exactly one number on every `thinkIntervalFrames`-th tick counted from entering Stalk and none on other ticks, and enters Tell on the next tick exactly when the number is below `attackChance`; **and** a copy with `attackChance` 0 never attacks in 3 minutes, and a copy with 1 enters Tell on the first think tick after the cooldown.
- AC14. (1b) **Given** a CPU entering Tell, **then** it draws one number that picks the plan by weight (a test over 10000 draws gives each plan's share within 0.02 of weight / total), and for exactly `tellFrames` ticks its `MoveAxis` is 0 and every press flag is false; **then** on the next tick the plan's first punch is pressed once with `BodyHeld` true only for a `:body` punch.
- AC15. (1b) **Given** each shipped plan thrown by the CPU, **when** its fighter is compared with a separate `PlayerFighter` fed the same `FighterInput` sequence and the same opponent positions, **then** state, phase, phase frame, target, chain length, combo name and Contact are identical on every tick (same rules); **and** for a 2-punch plan the second punch starts on (first punch's first Recovery tick + `followUpDelayFrames`) with `PhaseFrame` 1 + `combo.flowSkipFrames` and chain length 2 (a named follow-up), and its combo name (`One-Two`, `Body Jab, Cross to the Head`) is reported on its first Active tick.
- AC16. (1b) **Given** a CPU punch whose gap on its first Active tick is within its `reachM`, **then** it reports Contact on that tick (the root-gap rule, no head-reach check, P1); **and given** the player walks back during the tell so the gap is above that punch's `reachM` on its first Active tick, **then** no Contact and no `Hit by CPU` text.
- AC17. (1b) **Given** the CPU's plan has ended (fighter free after the last punch), **then** the brain is in Recover on the next tick, its `MoveAxis` is -1 for `backOffFrames` ticks (0 on ticks of the walk freeze, and its X stops at its bound), then it approaches again; **and** no Tell starts until `cooldownFrames` ticks after the Recover entry; **and** over any 3-minute script no two plan starts are closer than `cooldownFrames` + `tellFrames` ticks (the test prints the average start-to-start time with the player standing in range).
- AC18. (1b) **Given** a CPU in Approach, Stalk or Tell, **when** a player punch lands on it on tick T, **then** on tick T + 1 the brain is in Recover, and a Tell that was running throws no punch; **and given** a CPU in Attack, Recover or (step 3) Defend, **then** a landed player punch changes nothing in the brain.
- AC19. (1b) **Given** any script, **then** the CPU never presses guard or a slip in step 1b, never presses a punch outside an Attack, and never holds a punch key for more than one tick.

**Player adapter (1b, smoke or playtest)**
- AC20. (1b) **Given** the ring with the AI on and both stances for the CPU, **when** a CPU punch lands (Contact), **then** on that tick or the next the player's boxer's head (Head target) or upper body (Body target) moves away from the CPU by the existing reaction rules of punch-contact section B (`reaction.<kind>`, struck part from the CPU's target, the CPU's striking glove side, attacker facing -1), returns to its no-hit pose within 1e-4 after the reaction ends, and the player's root, legs, `PlayerFighter` state and timings are identical to a run in which the reaction is switched off (no hitstun); **and** `HitTakenLabel` reads `Hit by CPU: Jab` (or `Cross`) for `feedback.contactTextFrames` ticks; **and** the player's `Contact` label, combo label and camera push-in do not change.
- AC21. (1b) **Given** the CPU throws a jab (then a cross) in each stance, **then** the stance's lead glove (rear glove) of the CPU extends toward the player at mid-Active, the other glove stays up, and the cross turns the CPU's torso as the player's cross does (mirrored by facing and stance).
- AC22. (1b) **Given** the AC10 smoke run extended with the AI attacking, **then** AC10's tick-time and call-count checks still hold.

**Defence rules (2)**
- AC23. (2) **Given** every punch kind, both targets and a defender in each of Idle, GuardRaising, Guarding, a slip's Startup, Active and Recovery, and a punch, **when** a Contact is resolved, **then** the outcome is Blocked exactly when the defender is Guarding and the target is Head; Slipped exactly when not Blocked, the defender `IsEvading` and the punch is a Jab or Cross to the Head; Landed otherwise (a table test of every case, both fighters as attacker).
- AC24. (2) **Given** a CPU One-Two to the head and the player holding S from before it starts, **then** both punches are Blocked: no player reaction, `HitTakenLabel` reads `You blocked: Jab` then `You blocked: Cross`; **given** the player pressing Q (or E) so the slip's Active window covers the CPU jab's contact tick, **then** Slipped and `You slipped: Jab`; **given** a CPU body jab against the player's held guard, **then** Landed and `Hit by CPU: Jab`; **and given** a test copy in which the CPU guards (a scripted brain), **when** the player's head jab reaches it, **then** the player's `Contact` label reads `Blocked: Jab`, no CPU reaction and no camera push-in.
- AC25. (2) **Given** any script in which the CPU never guards or slips, **then** every player Contact is Landed and the player's labels, the CPU's reaction and the camera push-in are identical to step 1b.

**Opponent defence (3)**
- AC26. (3) **Given** a player punch started on tick S with the CPU eligible (D1), **then** the brain draws exactly one number on tick S + `reactDelayFrames` and none for that punch on other ticks, and guards, slips or does nothing exactly as D1 says for that number, punch kind and target; **and given** the CPU in Tell or Attack, the cooldown running, or the gap above that punch's `reachM`, **then** no draw and no defence.
- AC27. (3) **Given** the shipped data and a single player jab (separately a cross) thrown from Idle at a gap within its reach, **when** the CPU's roll picks guard, **then** the CPU is Guarding on the punch's contact tick and the outcome is Blocked; **when** it picks slip, **then** the CPU `IsEvading` on the contact tick and the outcome is Slipped (both sides; the test prints the tick margins).
- AC28. (3) **Given** a CPU guard, **then** `GuardHeld` is true for exactly `guardHoldFrames` ticks; **given** a CPU slip with a counter drawn, **then** `counterPunch` is pressed so it starts on the slip's first counter tick (punch-variety AC4 rule) as a new chain of length 1, and the brain then enters Recover; **and** no new read happens for `defence.cooldownFrames` ticks after a defence starts.
- AC29. (3) **Given** a 3-minute script in which the player throws a head jab at a gap within reach once every second, **then** the share of those jabs that end Blocked or Slipped is at most `guardChance` + `slipChance` + 0.1, every body jab in a second run lands, and the CPU counters after at most `counterChance` + 0.1 of its slips (the test prints the shares).
- AC30. (3, smoke or playtest) **Given** the CPU guarding or slipping, **then** it shows the existing guard pose (gloves up to the face) or slip pose (dip and lean to its own side) in its stance, and its counter is thrown with the correct glove.

## Balance values
All tunable numbers live in `data/balance/ai-opponent.json` (new), not in this spec or in code.
Pointer: `data/balance/ai-opponent.json` ->
- `randomSeed`; `start.delayFrames`; `approach.engageGapM`, `approach.reengageMarginM`; `stalk.thinkIntervalFrames`, `stalk.attackChance`.
- `attack.tellFrames`, `attack.followUpDelayFrames`, `attack.plans` (name, punches with optional `:head` / `:body`, weight).
- `recover.backOffFrames`, `recover.cooldownFrames`.
- `defence.reactDelayFrames`, `defence.guardChance`, `defence.slipChance`, `defence.guardHoldFrames`, `defence.counterChance`, `defence.counterPunch`, `defence.cooldownFrames`.
- `checks.coreBudgetMs`, `checks.maxTickMs` (test thresholds only).
Read-only references (unchanged): `data/balance/player-moves.json` -> `tickRate`, every `moves.*` frame count and `reachM`, `combo.*`, `combos.list`, `input.bufferFrames`, `guard.*`, `movement.*`, `feedback.contactTextFrames`; `data/balance/fighters.json` -> `ring.playerX`, `ring.opponentX`; `data/balance/hit-reaction.json` -> `reaction.*` (the player's reaction to a CPU hit uses the same blocks). Parsing and validation in Core; the adapter only reads the file, which must be in the exported build.
**Forgiving, in numbers (derived from the shipped file, for the client):** a 1 s pause at the start; a 0.3 s tell before every attack; at most one plan per (cooldown 0.83 s + tell 0.3 s) and in practice one every 2.5 to 3.5 s against a player who stands in range; only jabs, crosses, one-twos and two body-jab plans; 35 percent of the player's punches defended at most (20 guard, 15 slip), never a body punch; a counter after one slip in four.

## Boxing notes
Reviewed by boxing-consultant on 2026-12-13 (sources in docs/boxing/sources.md; claim-by-claim result in work/35/boxing-review.md; lasting note docs/boxing/defence-and-distance.md). The labels B1 to B7 below are claim labels; they are not the bout rules B1 to B6 of the Design section.
- REAL-BOXING CLAIM (B1), confirmed: a guard with the lead hand up, the rear hand near the chin and the chin tucked is the taught protection of the head, and the manuals also teach catches, blocks and parries with the glove and forearm against head punches [S1][S3]. A scoring blow must land cleanly on the target area (head and torso) with the knuckle part of the glove [S20], and the ABC judges' handbook treats blocked or deflected punches and contact on the arms as defended, not scoring [S15]. The World Boxing text does not name blocked punches; the exclusion follows from its target-area and knuckle-surface conditions [S20]. A real guard also covers the body with elbows and forearms [S1][S3] (see the guard abstraction below).
- REAL-BOXING CLAIM (B2), corrected: the sources do not say "the answer to a high guard". They teach that body punches bring the opponent's hands down and open the head: this is the stated main purpose of the jab to the body [S1], and the competition manual says to keep hitting the body until the hands drop and then go to the head [S2]. The taught defence against a body punch is the elbow block, so a real guard does stop body punches [S1][S3].
- REAL-BOXING CLAIM (B3), confirmed in part: a slip is taught against straight punches to the head, with the side chosen against the incoming punch (front-foot side against a jab, rear-foot side against a straight power punch), and slipping the wrong way exposes the boxer to the other hand [S2][S19]. A counter after a defence is taught, for example a lead hook after slipping a jab [S2][S19][S3]. Against hooks the manuals teach a block, a rotary duck or rotation, not a slip [S2][S3]; no source states "a slip never evades a hook", so rule H2 is the game's reading of what is taught. "At once" is the game's tuning, not a sourced timing.
- REAL-BOXING CLAIM (B4), confirmed in part: stepping back out of range is a taught defence against straight punches (and uppercuts); the boxer slides the rear foot back, moves just out of reach and returns into range once the punch has fallen short [S2][S3][S19]. Judges credit footwork as part of defence [S20]. "Boxers reset the distance after an exchange" is not stated as a rule in any allowed source; the nearest sourced facts are returning to the stance after punching and adjusting the range after a combination [S1][S19]. The CPU's automatic back-off is therefore the game's stylisation (abstraction below).
- REAL-BOXING CLAIM (B5), corrected: the jab (lead straight) is taught to find and keep the range and to measure distance, and it can disrupt the opponent's action, for example by landing before an incoming lead hook [S3][S19][S2]. No allowed source says in these words that the jab stops an opponent coming in; the game does not claim it as fact.
- REAL-BOXING CLAIM (B6), confirmed with a note: elite amateurs throw about 20 punches per minute in Olympic bouts and about 21 in World Championship bouts [S17][S18] (the abstracts do not separate thrown from landed punches). The shipped plan weights give about 1.35 punches per plan, so a plan every 2.5 to 3.5 s is about 17 to 24 plans and about 23 to 32 punches per minute: the same order of magnitude, a little above the elite average, not below it. The forgiveness comes from the tell, the single plan, the back-off and the cooldown, not from a low punch count.
- REAL-BOXING CLAIM (B7), confirmed: the one-two (jab, then the rear straight to the head) is a taught combination [S1][S3]. The body jab followed by the rear straight to the head is listed as a two-punch example in the AIBA coaches manual [S3]; the Boxing Canada beginner manual teaches the body jab followed by a jab to the head, not a cross [S1]. So "Body Jab, Cross to the Head" rests on [S3] alone (as in punch-variety-and-pace.md C6).

GAMEPLAY ABSTRACTION: the CPU stops and holds still for 0.3 s before every attack instead of disguising its attacks with feints, timing and rhythm [S1][S3] — a readable warning for a forgiving default (vision client decision).
GAMEPLAY ABSTRACTION: the CPU chooses its moves from a seeded random table with fixed chances instead of a real boxer's reading of and reacting to the opponent, which coach-education drills train [S2] — deterministic and testable; the client asked for a seeded AI.
GAMEPLAY ABSTRACTION: the CPU reads each player punch's kind and target a fixed 2 ticks after it starts and only picks a defence that works, instead of anticipating from cues (a jab takes only about 0.11 to 0.14 s to reach the target [S6], so a real defence starts from anticipation) [S2] — fair, readable and forgiving because the chances are low.
GAMEPLAY ABSTRACTION: a held guard blocks every head punch completely and never a body punch, instead of a guard that covers the head with the gloves and forearms and the body with the elbows and forearms (the elbow block against body punches) [S1][S3] — one readable rule that gives the player a clear counter to a guarding CPU (QUESTION C4).
GAMEPLAY ABSTRACTION: a slip's Active window evades every jab and cross to the head whatever its side, instead of a slip side chosen against the incoming punch, where the wrong side exposes the boxer [S2][S19] — two slip keys and a side-on camera; the side rule stays deferred.
GAMEPLAY ABSTRACTION: a landed punch changes no rule (no hitstun, damage, stamina or knockdown) and only plays the reaction, instead of a hit that hurts, staggers or is scored by judges as a quality blow [S20][S12] — M1 has no damage system yet.
GAMEPLAY ABSTRACTION: the CPU stands still while the player is punching instead of moving freely during an exchange, where boxers are taught to keep moving rather than stand as a target [S1][S2] — keeps the landed-glove look of #21 correct (walk-freeze rule B4 in the Design section).
GAMEPLAY ABSTRACTION: the CPU backs off after every plan and after being hit while coming in, instead of choosing when to step back, move sideways or reset the range [S3][S19] — readable rhythm and space for a new player.
GAMEPLAY ABSTRACTION: the CPU throws only jabs and crosses (head and body) in this issue instead of a boxer's full set with hooks and uppercuts [S1][S2][S3] — a forgiving, readable opponent; hooks and uppercuts are data-only later.
GAMEPLAY ABSTRACTION: the CPU's head punches land on the root-gap reach alone, and its glove is posed like a missed punch, instead of the head-reach rule and glove stop of the player's punches, where a scoring blow must connect cleanly on the target with the knuckle part [S20] — per-tick cost (rule P1); extra X1 restores them.
GAMEPLAY ABSTRACTION: the CPU's punch rate (one plan every 2.5 to 3.5 s) and its defence chances (up to 35 percent of the player's punches) are fixed forgiving tuning values instead of the measured activity of elite bouts (about 20 to 21 punches and 2.5 to 3.6 defensive movements per minute) [S17][S18] — tuned for a new player; "defensive movement" is not defined in the abstracts read, so no direct comparison is made.
GAMEPLAY ABSTRACTION: the CPU (like the player) moves only forward and back along one line instead of circling away from a punch or cutting off the ring [S2] — side-on camera and two-key footwork; circling is already out of scope.
Kept from earlier specs (unchanged): the root-gap Contact rule, same timings for every boxer, stance mirroring, the hit-reaction abstractions of punch-contact.md.

## Out of scope
- Damage, health, stamina, KO, knockdowns, scoring, round end, a points decision; hitstun or any rule effect of being hit.
- Difficulty levels or settings, an AI that learns or adapts, per-boxer AI styles (Ghost and Anvil behave the same), a different seed per fight (QUESTION C3).
- CPU hooks, uppercuts, combinations of three punches, feints, clinches, stance switches, lateral or circling movement, pushing.
- The CPU's glove stopping on the player's body and the CPU head-reach rule (extra X1, step 4); the guard gloves as a hit surface (#22 X3); which slip side evades which punch.
- Camera changes (no push-in or shake on a CPU hit, QUESTION C6), sound, particles, new shaders, a tell marker on screen (extra X2).
- Any new key or input action; gamepad; rebinding.
- Changes to move timings, reach, cancels, the buffer, the reset or any existing data file.
- Any external asset (image, model, font, sound); code or tests (this is a spec).

## Interaction with existing checks (developer note)
Every existing smoke check that assumes a still opponent (camera golden trace, contact sweeps, hit reaction, footwork, aim) runs with `AiSwitch.Enabled` false and must pass unchanged. Core tests that build `PlayerFighter` with a fixed opponent position stay unchanged (AC4). `FightCamera` already reads both roots' X every frame.

## Amendments to other specs (applied after G2)
1. **player-controls.md:** "Idle opponent", AC16 ("the opponent X used by Core never changes") and the Out of scope line "Opponent AI ..." are replaced by this spec (the opponent position may change each tick; with the AI off it never changes).
2. **punch-contact.md:** section B "Only the opponent is struck in M1" -> both boxers can be struck; the player's reaction uses the same rules (AC20 here). Section C "the opponent's AI (it has none)" -> see this spec; the walk freeze (B4) keeps the gap constant during a player punch.
3. **head-body-punches.md / punch-variety-and-pace.md:** Out of scope "Opponent AI, attacks, blocking" -> see this spec; "which slip side evades which punch" stays deferred.
4. **boxer-footwork.md:** the opponent's footwork receives its walk distance and pose blend like the player's; the bounce is unchanged while it stands.

## Optional extras (for G2)
None is built unless the client accepts it.
| # | Idea | Cost / benefit | Default |
|---|---|---|---|
| X1 | Step 4: the CPU's landing glove stops on the player's head or body (the #21/#24 plan for the CPU's arm, the player's surface) and its Head punches use a head-reach table built once per ring (at most one `HeadReachLimit` per CPU punch kind at setup, never in a tick). | About 100 to 150 production lines; a moving gap during the CPU punch needs a re-plan each tick. Benefit: no glove sunk into the player; same look as the player's punches. | Not built; recommended as step 4 (QUESTION C5) |
| X2 | A tell marker: the CPU's `Tag` flashes during the tell. | Small. Benefit: stronger warning; cost: less boxing-like. | Not built |
| X3 | A small camera push-in when the CPU lands. | Small (the rig already supports it). Benefit: the hit is felt; cost: the camera moves more. | Not built (QUESTION C6) |

## QUESTIONS
**For the client (through the Producer):**
- C1. (Steps) Ship in four PRs, each with a short playtest: **1a the opponent walks in and keeps distance**, **1b it attacks**, **2 your guard and slips work against it**, **3 it defends**? Recommended: 1a first. Alternative: merge 1a and 1b into one larger PR. Answered 2026-12-13: four PRs (1a, 1b, 2, 3), 1a first.
- C2. (Tell) Before every attack the CPU stops and holds still for 0.3 s (`attack.tellFrames`), then throws. Enough warning, or also a visible marker (extra X2)? Answered 2026-12-13: no marker, the 0.3 s tell only.
- C3. (Seed) The CPU's choices come from a fixed seed, so the same play gives the same fight every time (good for testing and learning). Keep, or pick a new seed for every New Game (still deterministic within a fight)? Answered 2026-12-13: keep the fixed seed.
- C4. (Guard rule) A held guard blocks every **head** punch and **no body** punch, so a guarding CPU can be beaten by going to the body (L). OK? Alternative: the guard also blocks body straights (closer to real elbows covering the ribs, but then the guard has no counter until hooks are used). Answered 2026-12-13: the guard blocks all head punches and no body punches.
- C5. (Glove look) Build extra X1 (the CPU's glove stops on your body instead of overlapping it when you stand very close) as step 4 of this issue? Recommended: yes, after step 3. Answered 2026-12-13: yes, build X1 as step 4 after step 3.
- C6. (Camera) Should a CPU hit also push the camera in a little (extra X3)? Default: no. Answered 2026-12-13: no camera push on a CPU hit.

**For boxing-consultant:** done 2026-12-13, see Boxing notes and work/35/boxing-review.md.
**For the Producer (size):** four systems in total (see "Size and order of work"); each step stays within three. If 1a or 1b alone passes about 400 diff lines, cut first: AC10's smoke timing (keep the Core budget), then AC14's 10000-draw distribution test (keep the pinned draws).
**For tech-artist:** none (M1, existing poses and labels only).
**For the developer (no client answer needed):** the bout (B3) is ticked from one node once per physics tick; `OpponentController` currently runs first (priority -1) for the one-tick reaction latency, so whichever node owns the bout must keep the player's landed-glove plan reading the CPU's pose of the right tick. The CPU's fighter must never be given `FightController.CanReachHead` or any planning delegate (P1).

## Playtest checklist
Five things the client checks by hand at G3 (the step in brackets is the PR that first makes the item checkable).
1. (1a) Start a fight and do nothing: for about a second the CPU just bounces, then it walks toward you with its feet stepping, stops at about jab distance and stays there without walking into you. Back away with A: it follows and stops again. Walk in with D while it waits: it holds its ground. Throw punches at it: it never walks during your punch.
2. (1b) Stand near it and wait: every few seconds it stops, holds still for a moment, then throws a jab, a cross, a one-two or a jab to the body (with the correct glove for its stance). When it lands, your boxer's head (or body) snaps back and "Hit by CPU: Jab" shows in red at the top; after attacking it takes a step back. It never throws a flurry: you always have time to answer.
3. (1b) When it stops to warn you, step back with A: its punch falls short and no red text appears. Land a jab on it while it walks in or holds still: it backs off instead of attacking.
4. (2) Hold S before its punch comes: head punches show "You blocked: Jab" and your boxer does not react, but its body jab still gets through. Press Q or E just as its jab or cross comes: "You slipped: Cross" and nothing hits you.
5. (3) Jab it repeatedly: most of your jabs land, but sometimes it raises its guard ("Blocked: Jab") or slips ("Slipped: Jab") and now and then fires a punch straight out of its slip; your body punches always land on it.
