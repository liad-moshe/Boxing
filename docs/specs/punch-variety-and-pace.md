# Spec: Punch variety, combinations and a faster pace

Status: DRAFT   Issue: #27   Boxing review: work/27/boxing-review.md (done; applied, see "Boxing review outcome")

Builds on docs/specs/player-controls.md (#10/#12), docs/specs/punch-contact.md (#21), docs/specs/head-body-punches.md (#24) and docs/specs/boxer-footwork.md (#14). Amendments to those specs are listed at the end and are applied after G2.

## Size and order of work (read first)
This request is bigger than one mechanic. Counted against the routing trigger (more than 3 systems or about 400 lines of diff), the whole spec touches **six systems**: (1) Core move rules (`PlayerFighter`, `MoveSet`, new combo table), (2) Core punch geometry (`PunchContact` plan and pose for two new punch paths), (3) the pose and animator (`PoseBlend`, `FighterAnimator`), (4) footwork mapping and smoothing (`Footwork`, `UpperBodyLean`), (5) the opponent reaction and the camera push-in (`HitReaction`, `FightCameraRig` kind mapping), (6) the fight controller, input map and HUD. Estimated total: about 700 to 900 production lines and 900 to 1200 test lines.

**Proposal: three ordered steps, each its own PR with its own G3 playtest** (one spec, approved once at G2):
| Step | Content | Systems | Estimate (prod / tests) |
|---|---|---|---|
| **1. Pace, slip-then-punch, chains and combos** | New timings (Part P), input buffer, slip counter window, punch out of guard (Part S), chain and combo rules with the combo table, combo name on screen, double jab (Part C for jab and cross only). No new key. | Core move rules; fight controller/HUD; data only for footwork | 200 to 280 / 300 to 400 |
| **2. Hooks** | Lead hook (U) and rear hook (I): new states and keys, hook pose and glove path (Design H), hook reaction, push-in and footwork mapping, the hook combos switch on. | Core move rules (extend), Core punch geometry, pose/animator, footwork, reaction/camera, controller | 350 to 450 / 350 to 450 |
| **3. Uppercuts** | Lead uppercut (M) and rear uppercut (comma): uppercut path (Design U), chin aim, uppercut reaction, the uppercut combos switch on. Reuses everything step 2 built. | Same as step 2, smaller | 150 to 220 / 200 to 280 |

Step 1 alone answers two of the client's three complaints (pace, slip-then-punch) and delivers named combinations with the two punches that exist. Step 2 is still over the trigger on its own; it cannot be cut smaller without shipping a hook key with no hook look. **ESCALATE: producer — re-classify** (see QUESTIONS P1). Steps are written **(step 1)**, **(step 2)**, **(step 3)** below, so they are never confused with the `[S#]` boxing citations.

## Goal
Make the fight feel like boxing on TV: quicker punches with less dead time, a counter that always fires out of a slip, punches straight out of the guard, the famous punches (hooks and uppercuts), and well-known combinations that the game recognises by name and rewards with a slightly quicker follow-up. All within the rules the game has today (contact, hit reaction, guard, slip evasion): no damage, health or stamina is added.

## Player story
As a player, I want to throw jabs, crosses, hooks and uppercuts in fast, flowing combinations, punch straight out of a slip or my guard without my key presses being swallowed, and see the game name the classic combination I just threw, so that the fight has the rhythm of real boxing.

## Controls
| Action | Key (physical) | Type | Step | Notes |
|---|---|---|---|---|
| fight_jab | J | press | existing | Lead-hand straight (unchanged key). |
| fight_cross | K | press | existing | Rear-hand straight (unchanged key). |
| fight_lead_hook (new) | U | press | 2 | Lead-hand hook: left glove in orthodox, right in southpaw. |
| fight_rear_hook (new) | I | press | 2 | Rear-hand hook: right glove in orthodox, left in southpaw. |
| fight_lead_uppercut (new) | M | press | 3 | Lead-hand uppercut. |
| fight_rear_uppercut (new) | , (comma) | press | 3 | Rear-hand uppercut. |
| fight_body | L | held | existing | Unchanged rule, now for every punch: held when the punch key is pressed = body, not held = head (see Behaviour S4 for buffered presses). |
| fight_guard | S | held | existing | Now also lets punches start out of the guard (`guard.punchFromGuard`). |
| fight_slip_left / fight_slip_right | Q / E | press | existing | Unchanged keys; shorter slip and an earlier counter window. |
| fight_forward / fight_back | D / A | held | existing | Unchanged keys; faster walk. |

**The punch grid (mnemonic).** The right hand's keys form a 2 x 3 grid: the **left column (U, J, M) is the lead hand**, the **right column (I, K, comma) is the rear hand**; the **top row is hooks**, the **home row is straights**, the **bottom row is uppercuts**. The index finger covers the lead column, the middle finger the rear column, the ring finger rests on L (body). Like J and K, the new keys follow the punch's **role** (lead or rear), never left or right, so a southpaw's U throws the right glove [S10] (lead hook and rear hook are defined by role in both stances there).

**No clash with docs/kb/input-map.md.** U, I, M and comma are bound to nothing today; player-controls.md lists U and I as free. None is Escape, Enter, keypad Enter, an arrow key or Space. Each is one physical key in project.godot `[input]` (kb-keeper adds the rows: handler `FightController._PhysicsProcess`, fresh press, `IsActionJustPressed`). Step 1 adds no key.

**Alternatives considered (QUESTION C1):**
- *Modifier keys* (hold U while pressing J for a lead hook, hold M with J for a lead uppercut): keeps J/K as "the hand", but a body hook would need three keys at once (U + L + J). Rejected.
- *Number keys 1 to 6* (the coaching number system): the left hand already sits on Q, E, A, S, D, and the number row is a reach for both hands. Rejected.
- *Overhand* (a looping rear-hand punch): offered as extra E1, not in this spec (it needs its own path, see Optional extras).

### On-screen feedback (code only)
- `Contact: <punch>` (existing label) names the new punches: `Contact: Lead Hook`, `Contact: Rear Hook`, `Contact: Lead Uppercut`, `Contact: Rear Uppercut` (step 2 and 3). Jab and Cross texts are unchanged.
- **New `ComboLabel`** (step 1): default font, same white-with-black-outline style as the Contact text, a little smaller, directly under the Contact text. Text `Combo: <name>` (the combo's `name` from data), shown for `combo.labelFrames` ticks; a newer combo replaces it and restarts the count. Same timer behaviour as `ContactBanner` (the developer may reuse that class).
- **Controls hint** per step (the text below is exact):
  - step 1: unchanged.
  - step 2: `A / D  move    J  jab    K  cross    U / I  hook    L  body (hold)    S  guard (hold)    Q / E  slip left / right    Esc  menu`
  - step 3: `A / D  move    J / K  jab / cross    U / I  hook    M / ,  uppercut    L  body (hold)    S  guard    Q / E  slip    Esc  menu`

## What exists today (baseline)
- Jab 6/3/9 ticks (18), cross 8/4/14 (26), slips 3/15/12 (30), walk 1.6 m/s, guard raise 4 ticks. Only Recovery can be cancelled: jab into cross, slips into jab or cross; the cross into nothing. No input buffer: a press the state cannot take is dropped. While guard is held, punches are ignored.
- **Root cause of the slip complaint** (Producer finding, confirmed against `PlayerFighter.CanStart`): a punch is accepted only in the last 12 of the slip's 30 ticks; a press in the first 18 ticks (60 percent of the slip) is silently thrown away, and a press while the guard key is still down is thrown away too.

## Design
### Part P: faster pace (step 1, data plus one footwork value)
The startups were already at or under a measured throw-to-contact time [S6]; what reads as slow is the **dead time**: long recoveries, a cross that cannot chain, a 0.5 s slip with a late counter window, dropped presses, and the walk. So recoveries are cut more than startups, and chaining is opened (Part C).

| Value (file -> key) | Before | After | Reason |
|---|---|---|---|
| player-moves -> `moves.jab` startup / active / recovery (total) | 6 / 3 / 9 (18 = 0.30 s) | **5 / 2 / 7 (14 = 0.23 s)** | Less dead time; startup 0.083 s is slightly under a real throw-to-contact (0.11 to 0.14 s [S6]) on purpose (7 ticks would be the first value inside it; 5 keeps the pace and keeps the cross the slower straight). |
| `moves.cross` | 8 / 4 / 14 (26 = 0.43 s) | **7 / 3 / 10 (20 = 0.33 s)** | Ratio to the jab 1.43 (was 1.44): still > 1 and <= 1.5 (player-controls AC3). Startup 0.12 s is inside the measured range [S6]. |
| `moves.slipLeft` / `slipRight` | 3 / 15 / 12 (30 = 0.50 s) | **3 / 12 / 9 (24 = 0.40 s)** + counter window (Part S) | Quicker head movement; evade window 0.20 s is still generous (nothing attacks the player yet). |
| `guard.raiseFrames` | 4 | **3** | Guard snaps up faster (0.05 s). |
| `movement.walkSpeedMps` | 1.6 | **2.0** | Closing the distance takes about 0.95 s instead of 1.2 s from the start position. |
| footwork -> `smoothing.upperBodyFrames` | 5 | **4** | Required: it must be <= the smallest punch startup minus `combo.flowSkipFrames` (5 - 1), see Part C and AC14. |
| New punches (step 2 / 3) | none | lead hook 7/3/11 (21), rear hook 8/3/13 (24), lead uppercut 7/3/11 (21), rear uppercut 8/3/13 (24) | Hooks are delivered slower than jab and cross [S4]; uppercut timing has no source, set like the hooks (GAMEPLAY ABSTRACTION). |

Unchanged on purpose: reach of jab and cross, `guard.moveSpeedMultiplier`, every `hit-reaction.json` reaction frame count (the combo stacking check still passes with the faster moves, AC15), `camera.json`, the start positions.

Effective rhythm (for the client briefing, derived from the data): a one-two now completes in 27 ticks (0.45 s) instead of 35 (0.58 s), or 26 ticks with the combo flow skip; a 4-punch chain jab, cross, jab, cross, each pressed as soon as allowed, takes 42 ticks (0.70 s) from the first press to the last glove back.

### Part S: slip-then-punch and punch out of guard (step 1)
Three changes, together:

**S1. Input buffer (one slot).** Every fresh press of a timed move (any punch or slip) that **cannot start on its own tick** is remembered in a single buffer slot with its move, its press tick P and the `BodyHeld` level of tick P. On every later tick T with T - P <= `input.bufferFrames` the buffered move starts on the **first** tick it is legal (same legality as a fresh press that tick, including the chain limit). After that it is dropped (expired). A newer fresh press that cannot start replaces the slot (latest press wins). A fresh press that starts at once clears the slot.

**S2. Slip counter window.** A punch may cancel a slip from **Active frame `moves.<slip>.punchCancelFromActiveFrame`** on (shipped 7 of 12, i.e. tick 10 of the 24-tick slip), and through all of Recovery as before. On the tick the punch starts, the slip ends: `IsEvading` is false from that tick. A slip still cannot cancel into a slip. With the buffer, a punch pressed on any tick from tick 2 of the slip fires; the earliest it fires is tick 10 (still 6 ticks after the evade began). Holding off the press keeps the full evade window; pressing early trades evasion for an earlier counter (a readable cost).

**S3. Punch out of guard.** With `guard.punchFromGuard` true (shipped), a punch press in GuardRaising or Guarding starts the punch like from Idle (`IsBlocking` false for the whole punch). When the punch ends with the guard key still held, the next tick is GuardRaising as today (the guard comes back over `guard.raiseFrames`). Same tick from Idle: guard held and a punch pressed: step (2) of the tick puts the fighter in GuardRaising, step (3) then starts the punch, so **the punch wins** (before: the guard won). With `punchFromGuard` false the old rule holds exactly (punches ignored while guard is held), and a buffered press then waits in the slot until it expires or the guard key is released.

**S4. Target of a buffered punch.** The target (head or body) is the `BodyHeld` level **on the press tick** (stored in the slot), not on the start tick. For a punch that starts on its press tick this is the same tick, so #24 behaviour is unchanged. Releasing L between the press and the start does not change the target.

**Order inside one tick (amends player-controls "Order inside one tick"):** (1) move timer and move end, (2) guard held or released, (3a) buffer expiry: drop the slot if T - P > `input.bufferFrames`, (3b) fresh presses: take only the highest-priority fresh press of this tick (priority SlipLeft, SlipRight, Jab, Cross, LeadHook, RearHook, LeadUppercut, RearUppercut); if it is legal now, start it and clear the slot; else store it in the slot (replacing); every other fresh press of this tick is dropped, (3c) if nothing started in (3b) and the slot is filled and its move is legal now, start it (with the stored target) and clear the slot, (4) walking, (5) contact and combo name.

Edge cases (each is an AC):
- **Buffer expiry.** A cross started on tick 1 reaches Recovery on tick 11 (7 startup + 3 active). J pressed on tick 2 has expired by then (11 - 2 = 9 > 8) and nothing happens; J pressed on tick 3 fires on tick 11. (Inside a jab no press can expire: its Recovery starts 7 ticks after it.)
- **Two buffered presses.** J then K, both while the slip is still in Startup: K replaces J; only the cross fires. (Latest wins. A queue was rejected because it lets mashing play long strings by itself.)
- **Buffered press vs guard.** With `punchFromGuard` true, a buffered punch fires on the first tick it is legal whether the guard key is held or not. With it false, it waits while the guard is held and fires on the tick the key is released (step (2) puts the fighter in Idle before step (3c)), if not expired.
- **Slip into punch while evading.** A punch started at the counter window ends the evade on that tick (`IsEvading` false, `EvadeSide` None). A buffered slip press during a punch starts on the first tick the punch's Recovery allows a slip (punches now cancel into slips, Part C).
- **Buffered press and walking.** The tick a buffered move starts, the fighter does not walk (as for any move start).
- **Same tick as a slip.** Q and J on the same tick from Idle: the slip starts and J is dropped (not buffered), as today's priority rule.
- **New ring.** Escape and New Game start with an empty slot and no chain.

### Part C: chains, combos and the flow bonus (rules in step 1; hook and uppercut entries come alive in steps 2 and 3)
**C1. Cancel matrix.** Only Recovery can be cancelled (and the slip counter window, S2). The targets are data (`moves.<move>.cancelInto`). Shipped final matrix (the step-1 file holds only jab, cross and slip names; steps 2 and 3 append the new punches as below):
| From (Recovery) | Into |
|---|---|
| Lead-hand punch: jab, leadHook, leadUppercut | every rear-hand punch (cross, rearHook, rearUppercut), jab, leadHook, slipLeft, slipRight |
| Rear-hand punch: cross, rearHook, rearUppercut | every lead-hand punch (jab, leadHook, leadUppercut), slipLeft, slipRight |
| Slip (from Active frame `punchCancelFromActiveFrame`, and Recovery) | every punch |
New against today: jab into jab (double jab), cross into jab, every punch into either slip. The game's rule: hands alternate; the lead hand may also double (double jab, double hook); the rear hand never follows itself. Every taught example in the sources fits it [S1][S2][S3], but no source states it as a rule, so it is a game rule (see Boxing notes).

**C2. Chain.** A punch started by cancelling a punch's Recovery joins that punch's chain (chain length + 1). A punch started from Idle, GuardRaising, Guarding or a slip starts a new chain of length 1. Starting a slip ends the chain. When the chain length equals `combo.maxChainLength` (4), the current punch's Recovery still cancels into a slip but **not into a punch**; a punch press is then buffered (S1) and starts on the free tick after the punch, as a new chain of length 1 if still inside the buffer window. This keeps mashing from becoming an endless string (vision: button-mashing doesn't win). The cap of 4 is a **game cap**: taught combinations run 2 to 3 punches [S2][S3], so every named combo fits with one punch to spare.

**C3. Combo table.** `combos.list` in player-moves.json: each entry has a `name` and `punches` (2 to `maxChainLength` items). Each item is a punch name, optionally with `:head` or `:body` (target required); without a suffix either target matches. Validation at load (MoveDataException naming the entry): unknown punch name, an unknown suffix, fewer than 2 or more than `maxChainLength` items, a duplicate name, or a duplicate punch list (suffixes included). An entry naming a punch the build cannot throw yet never matches (so step 1 ships the whole list). **Several matches:** when more than one entry equals the chain, the most specific wins (more `:head` / `:body` suffixes), then the earlier entry in the list (e.g. jab to the body then cross to the head is "Body Jab, Cross to the Head", not "One-Two").

**C4. Flow bonus.** A chained punch (chain length >= 2) whose chain so far, this punch included, from the chain's first punch, equals the **start** (a prefix, possibly the whole) of at least one combo entry is a **flow punch**: it starts on startup frame **1 + `combo.flowSkipFrames`** instead of frame 1, so its startup is that many ticks shorter; active and recovery are unchanged. `Phase` and `PhaseFrame` report it as such (its first tick is Startup, frame 1 + skip). Nothing else changes: the pose follows `PhaseFrame` as today, so the glove simply starts a little further along. A chained punch that matches no entry is a normal chain punch (no skip). A chain's first punch is never a flow punch.

**C5. Combo name.** When the chain so far exactly equals an entry, its name is reported on the **first Active tick** of the punch that completed it (whether that punch lands or not; there is no damage, the reward is rhythm). If a longer entry continues the same chain, its name replaces the shorter one when it completes (One-Two, then One-Two-Hook). Core exposes the completed combo per tick (null on most ticks), like `Contact`.

**C6. Shipped combo list** (every sequence is taught in the coach-education manuals; the display names are the game's except One-Two [S1], Double Jab [S1] and Double Hook [S2]):
| Step | Name | Punches | Source |
|---|---|---|---|
| 1 | One-Two | jab, cross | [S1][S3] |
| 1 | Double Jab | jab, jab | [S1] |
| 1 | Double Jab, Cross | jab, jab, cross | [S1][S3] |
| 1 | Body Jab, Cross to the Head | jab:body, cross:head | [S3] |
| 1 | One-Two-Jab | jab, cross, jab | [S3] |
| 1 | Jab to the Head, Jab to the Body | jab:head, jab:body | [S1] |
| 1 | Jab to the Body, Jab to the Head | jab:body, jab:head | [S1] |
| 1 | Jab, Cross to the Body, Jab | jab:head, cross:body, jab:head | [S3] |
| 2 | Jab, Hook | jab, leadHook | [S2] (taught with a forward step, which the game does not model) |
| 2 | One-Two-Hook | jab, cross, leadHook:head | [S2][S3] |
| 2 | One-Two, Hook to the Body | jab, cross, leadHook:body | [S2] |
| 2 | Hook, Cross | leadHook, cross | [S3] |
| 2 | Double Hook | leadHook:body, leadHook:head | [S2] |
| 3 | Body Uppercut, Hook to the Head | rearUppercut:body, leadHook:head | [S2] (taught as a counter after a slip) |
| 3 | Hook, Body Uppercut, Hook | leadHook:head, rearUppercut:body, leadHook:head | [S2] |
Dropped after the boxing review (no allowed source, and no sourced combination is longer than 3 punches): One-Two-Hook-Cross, Cross-Hook-Cross, Jab-Rear Uppercut-Hook-Cross. The list is data only and may grow later.

### Design H: the hook (step 2)
- **Rules:** new `FighterState` values LeadHook and RearHook (timed moves, punches). Every rule that today says "Jab or Cross" now says "any punch": `Target` latch, `PunchInReach` (root gap <= this punch's `reachM`), `PunchWillLand`, the head-reach check (asked with the punch's own state), `Contact` (new `ContactKind` values), cancels, chains. `FighterInput` gains optional `LeadHookPressed`, `RearHookPressed` (default false, so every existing construction compiles unchanged). `StanceRules.PunchSide`: lead-hand punches -> lead side, rear-hand punches -> rear side.
- **Where it lands:** the end point is the existing plan (punch-contact.md and head-body-punches.md Design 3, 3a, 3b): the glove's own lane, the target part's aim height (`aim.headHeightShare` or `aim.bodyHeightShare`), the same tiers, caps, fallback, head reach and surface clearance, with two hook-specific changes. (a) **Bent arm:** tier 2 (elbow straightening) opens the elbow at most to 180 - `visual.bentArmMinElbowDeg` degrees; any reach still missing goes to tier 3 (lean) and tier 4 (stretch) as today. (b) **Elbow hint:** out to the glove's own side and raised by `visual.hookElbowLiftH` x H toward the glove's height (the elbow comes up and out), never above the glove centre.
- **Path:** during **Startup only** the glove gets an extra sideways offset **outward** (away from the body centre line, on the punching glove's side, mirrored for southpaw by the glove's side) of `visual.hookArcW` x W x 4b(1 - b), where b is the startup blend (0 at rest, 1 at the end of startup). It is 0 at b = 0 and b = 1, peaks at b = 0.5, so the glove swings out and comes round into the target; it is exactly 0 on the contact tick and in Recovery (the glove returns as the straights do).
- **Torso turn:** like the cross turn, scaled by the blend: lead hook `visual.leadHookTorsoTurnDeg` in the **opposite** direction to the cross turn (lead shoulder coming across), rear hook `visual.rearHookTorsoTurnDeg` in the **same** direction as the cross turn. Mirrored by stance like the cross.
- **Footwork (F):** lead-hand punches (jab, lead hook, lead uppercut) use the `footwork.json` `jab` block (weight onto the lead leg); rear-hand punches (cross, rear hook, rear uppercut) use the `cross` block (rear foot pivot and heel lift). The pelvis turn is `cross.hipTurnShare` x that punch's signed torso turn for every punch (0 for the jab). The upper-body smoothing full-scale yaw becomes (largest turn in one direction) + (largest turn in the other) over every punch and slip turn (with the shipped values: rear hook 30 + lead hook 20 = 50 degrees, was 45); the hip-yaw full-scale likewise. No new footwork key.

### Design U: the uppercut (step 3)
- **Rules:** as Design H with LeadUppercut and RearUppercut and inputs `LeadUppercutPressed`, `RearUppercutPressed`.
- **Where it lands:** the plan, with the bent-arm cap of H(a); **Head target aim** = chin + `aim.uppercutHeadHeightShare` x head span (the chin and jaw, lower than the straights' and hooks'); Body target aim = `aim.bodyHeightShare` as every body punch. Elbow hint: **below** the glove and close to the body (the forearm near vertical).
- **Path (vertical):** during Startup, for b <= `visual.uppercutDipShare` the glove centre sinks smoothly (smoothstep) from its rest height to the **dip height**; for b > `uppercutDipShare` it rises smoothly to the plan's height, reaching it exactly at b = 1. Dip height = min(rest height, aim height) - `visual.uppercutDipH` x H, but **never lower than the legal floor** (struck torso bottom + the attacker's glove radius x the attacker's H, i.e. the glove's lowest point stays at or above the torso bottom: head-body-punches AC6 legal height holds on every tick, also for a body uppercut). Forward travel follows the blend as today. Recovery is the straight return.
- **Torso turn:** `visual.leadUppercutTorsoTurnDeg` opposite to the cross turn, `visual.rearUppercutTorsoTurnDeg` the same direction as the cross. Footwork as F.

### Design R: reaction, camera push-in and Contact text (steps 2 and 3)
- Each punch maps to a reaction entry in hit-reaction.json: jab -> `reaction.jab`, cross -> `reaction.cross`, lead and rear hook -> `reaction.hook`, lead and rear uppercut -> `reaction.uppercut`. The head share (1 for Head, `reaction.bodyHitHeadShare` for Torso), the yaw sign rule (face turns away from the striking glove's side), envelope, stacking and cap are exactly punch-contact.md section B. Because every hook and uppercut amount is <= the cross's, the cap (`stackCapShare` x the cross's peak) is unchanged. Read: a hook mostly **turns** the head (yaw as large as the cross's, pitch small), an uppercut mostly **tips it back** (pitch as large as the cross's, yaw small).
- Validation (HitReactionDataException naming the key): `reaction.hook` and `reaction.uppercut` with the same keys as `reaction.jab`, amounts >= 0 and <= the cross's same amount, frame counts whole (attack, return >= 1; hold >= 0).
- Camera push-in: `punchIn.jabM` for the jab, `punchIn.crossM` for every other punch (no new camera key; the push-in still listens to `ContactLanded(kind)`).
- Contact text: `Contact: Lead Hook`, `Contact: Rear Hook`, `Contact: Lead Uppercut`, `Contact: Rear Uppercut`.

## Acceptance criteria
AC1 to AC16, AC20 to AC27 and AC31 to AC36 are xUnit tests in `tests/Core.Tests` using the shipped data (all numbers derived from the files, not typed into the tests). AC17 to AC19, AC28 to AC30 and AC37 to AC39 are smoke-scene checks (headless, scripted input with `Input.ActionPress` / `ActionRelease`) or the playtest. "Every punch" means every punch the step builds. "Both stances" as in player-controls.md.

**Data and pace (step 1)**
- AC1. **Given** the shipped `player-moves.json`, **when** parsed, **then** it yields `input.bufferFrames`, `combo.maxChainLength`, `combo.flowSkipFrames`, `combo.labelFrames`, `combos.list`, `guard.punchFromGuard` and `moves.slipLeft|slipRight.punchCancelFromActiveFrame` with the shipped values and every existing key with its #27 value; **and given** a copy with one of them missing, `bufferFrames` < 1, `maxChainLength` < 2, `flowSkipFrames` < 0 or >= the smallest punch `startupFrames`, `labelFrames` < 1, `punchCancelFromActiveFrame` outside 1 to that slip's `activeFrames`, `punchFromGuard` not a boolean, or a combo entry that is invalid by C3, **when** parsed, **then** it throws `MoveDataException` and the message names the bad key or entry.
- AC2. **Given** the shipped data, **then** the jab total < the cross total <= 1.5 x the jab total (player-controls AC3 kept); the jab, cross and slip frame counts and `walkSpeedMps`, `guard.raiseFrames` are the #27 values of Part P (pins the pace change; the test prints before and after); and AC2 to AC4, AC9, AC11 of player-controls.md pass with the new numbers.

**Buffer and slip counter (step 1)**
- AC3. **Given** a Jab started on tick 1, **when** Cross is pressed on tick t for each t from 2 to the jab's last Active tick, **then** the Cross starts on the jab's first Recovery tick exactly when (first Recovery tick - t) <= `input.bufferFrames` (with the shipped data: always); **and given** a Cross started on tick 1, **when** Jab is pressed on tick t for each t from 2 to the cross's last Active tick, **then** the Jab starts on the cross's first Recovery tick exactly when (first Recovery tick - t) <= `bufferFrames`, and otherwise nothing starts and the cross runs to its end (with the shipped data: t = 2 expires, t >= 3 fires); **and** in no case does anything start before the first Recovery tick.
- AC4. **Given** a slip started on tick 1, **when** Jab (separately Cross) is pressed on tick t for each t from 2 to the slip's last tick, **then** the punch starts on tick max(t, C) where C = 1 + `startupFrames` + `punchCancelFromActiveFrame` - 1 (the first counter tick), provided max(t, C) - t <= `bufferFrames`, and the slip has ended on that tick (`IsEvading` false, `EvadeSide` None); **and** with the shipped data every t from 2 to the slip's last tick gives a punch (no dead press after the slip's first tick); **and** for both slip sides and both stances.
- AC5. **Given** a slip in Startup, **when** J is pressed and on a later tick of the Startup K is pressed, **then** only the Cross starts (at the first counter tick) and no Jab follows it; **and given** a slip, **when** Q or E is pressed during it, **then** no second slip ever starts from that slip (slip-to-slip stays impossible), though the press may still start a slip from a later free tick if inside the buffer window.
- AC6. **Given** Idle, **when** SlipLeft and Jab are pressed on the same tick, **then** the slip starts and the jab never starts (not buffered); **and** the same-tick priority of player-controls AC15 holds for every pair of presses, extended with LeadHook, RearHook, LeadUppercut, RearUppercut after Cross (step 2 and 3 extend the test).
- AC7. **Given** a punch pressed with `BodyHeld` true and buffered, **when** L is released before it starts, **then** its `Target` is Body; **and** pressed with `BodyHeld` false and L pressed before it starts, **then** Head; **and** for an unbuffered punch `Target` equals the #24 behaviour (head-body-punches AC2 and AC3 pass).

**Guard (step 1)**
- AC8. **Given** Guarding (and separately GuardRaising) with `punchFromGuard` true, **when** Jab (or Cross) is pressed, **then** it starts on that tick, `IsBlocking` is false on every tick of the punch, and if guard is still held when it ends the next tick is GuardRaising frame 1, then Guarding after `raiseFrames`; **and given** Idle with guard held and a punch pressed on the same tick, **then** the punch starts that tick.
- AC9. **Given** a copy of the data with `punchFromGuard` false, **when** player-controls AC10 and AC15 (guard plus punch) are run, **then** they pass unchanged (punch ignored, guard wins); **and given** a punch buffered during a slip while guard is held, **then** it starts on the tick guard is released if that tick is within `bufferFrames` of the press, else never.

**Chains and combos (step 1)**
- AC10. **Given** the shipped cancel lists, **when** each punch is in Recovery (and each slip at or after its counter window), **then** exactly the moves of the C1 matrix (as far as the step builds them) start when pressed, and every other press is ignored or buffered; in particular jab -> jab and cross -> jab start, cross -> cross does not, and every punch -> either slip starts.
- AC11. **Given** a chain of punches each pressed on the first tick its predecessor allows (alternating J and K), **when** the chain reaches `maxChainLength` punches, **then** the next punch press does not cancel the last one; it starts on the first free tick after that punch (if within `bufferFrames`) with chain length 1; **and** a slip press in the last punch's Recovery still starts the slip; **and** the chain length is 1 after any start from Idle, guard or a slip.
- AC12. **Given** jab then cross cancelled on the jab's first Recovery tick, **then** the cross's first tick is Startup with `PhaseFrame` = 1 + `flowSkipFrames`, the cross reaches Active `flowSkipFrames` ticks earlier than an unchained cross, and its Active and Recovery lengths are unchanged; **and given** a test copy of the list holding only `jab:head, cross`, **when** jab (L held) then cross are chained, **then** the cross matches no entry and starts at `PhaseFrame` 1, while jab (L not held) then cross starts at 1 + `flowSkipFrames`; **and** the first punch of any chain starts at `PhaseFrame` 1.
- AC13. **Given** the shipped list, **when** each step-1 entry of C6 is thrown as a chain (J,K; J,J; J,J,K; J(L),K; J,K,J; J,J(L); J(L),J; J,K(L),J), **then** the reported combo name is exactly that entry's name on the first Active tick of the completing punch and null on every other tick; **and** the most-specific rule of C3 holds: J(L),K reports "Body Jab, Cross to the Head" (not "One-Two"), J,J(L) reports "Jab to the Head, Jab to the Body" (not "Double Jab"), J,K(L),J reports "Jab, Cross to the Body, Jab" (not "One-Two-Jab"), while J,K(L) alone reports "One-Two"; **and** for J,J,K the names reported are "Double Jab" then "Double Jab, Cross"; **and** a test copy with two equally specific entries for the same chain reports the earlier one; **and** a punch out of range (no Contact) still completes a combo; **and** a chain broken by a slip or by reaching Idle starts matching again from its next punch.
- AC14. **Given** the shipped `player-moves.json` and `footwork.json`, **then** `smoothing.upperBodyFrames` <= (smallest punch `startupFrames`) - `combo.flowSkipFrames` (replaces boxer-footwork AC31); **and** boxer-footwork AC29 holds for a slip cancelled into a punch on its **first counter tick** and for a flow punch (shortened startup) in both stances: the smoothed lean equals the raw punch lean by the punch's first Active tick.
- AC15. **Given** the shipped `hit-reaction.json` and `player-moves.json`, a first punch A whose reaction is registered on tick 0 (struck part Head), **when** a second punch B allowed by A's `cancelInto` has its contact registered g ticks later, **then** every channel of A's reaction is still at least 20 percent of A's peak on the tick before B's contact, for every g from A.activeFrames + B.startupFrames - `flowSkipFrames` to A.activeFrames + A.recoveryFrames - 1 + B.startupFrames (B cancelled on any Recovery tick of A, with or without the flow skip), for every A and B the step builds; **and** a lone hit of each kind ends (exactly 0) within 36 ticks for the jab and 60 ticks for every other kind. (Replaces the two g-ranges of punch-contact AC18; the thresholds are unchanged.)
- AC16. **Given** any scripted input sequence of step 1 (walk, every punch, chains, slips, guard, L at random ticks), **when** run once with `BodyHeld` as scripted and once always false, **then** `X`, `State`, `Phase`, `PhaseFrame`, `IsBlocking`, `IsEvading` and the chain length are identical on every tick, except where a combo entry with a `:head` or `:body` suffix makes the flow skip or the combo name differ (head-body-punches AC4 extended: the target now may change a flow skip, nothing else).

**Adapter (step 1, smoke or playtest)**
- AC17. **Given** the fight scene, **when** J then K are pressed 4 ticks apart, **then** `ComboLabel` reads `Combo: One-Two` from the cross's first Active tick for `combo.labelFrames` ticks and is empty afterwards; the Contact text, camera push-in and opponent reaction behave as before for each punch.
- AC18. **Given** the fight scene in both stances, **when** Q is pressed and J pressed 3 ticks later (inside the slip's Startup), **then** the jab fires on the slip's first counter tick with the stance's lead glove; **and when** S is held and J pressed, **then** the jab fires, the gloves leave the guard pose for the punch and the guard pose returns while S is still held.
- AC19. **Given** project.godot at step 1, **then** `[input]` is unchanged (no new action); `Smoke.CheckInputMap` passes unchanged.

**Hooks (step 2; uppercuts in step 3 add the same checks with their own keys, AC31 to AC39)**
- AC20. **Given** the shipped data, **when** parsed, **then** `moves.leadHook` and `moves.rearHook` exist with whole frame counts >= 1, positive `reachM` within the tuning range of their `_comment`, totals >= the cross total and <= 2 x the jab total; the cancel lists of every move equal the C1 matrix for the built punches; and the `visual` hook keys (`leadHookTorsoTurnDeg`, `rearHookTorsoTurnDeg`, `hookArcW`, `hookElbowLiftH`, `bentArmMinElbowDeg`) exist and are inside their ranges (a copy with one missing or out of range throws naming the key); **and** `reaction.hook` parses with the rules of Design R.
- AC21. **Given** an Idle player, **when** LeadHook (separately RearHook) is pressed, **then** the timeline follows its frame counts; `Target` latches like a jab; `PunchInReach` uses its own `reachM`; `Contact` reports `LeadHook` (`RearHook`) on its first Active tick when it will land; the head-reach check is asked with that state; and in both stances `StanceRules.PunchSide` gives the lead side for LeadHook and the rear side for RearHook.
- AC22. **Given** every pair, both hooks, both stances, both targets and every landing gap (head-body-punches definition, with the hook's `reachM` and its own head reach limit), **when** the hook's plan and pose are evaluated at every tick, **then** head-body-punches AC5, AC6 (legal height), AC7, AC8, AC17(a) and AC18 hold for the hooks exactly as for the straights; **and** the elbow angle (between upper arm and forearm directions) is at least `bentArmMinElbowDeg` on every tick; **and** the elbow centre is never above the glove centre; **and** the test prints per pair the head reach limit of each hook (recorded in the PR). If the head-reach floor of AC17(a) fails for a hook, the developer lowers that hook's `reachM` inside its range, then stops and reports (BLOCKED, back to the designer).
- AC23. **Given** a landing hook, **when** the glove's sideways offset from the straight plan's lane is sampled each tick, **then** it is outward (toward the punching glove's own side) and equals `hookArcW` x W x 4b(1 - b) within 1e-9 on every Startup tick, is at least 0.9 x `hookArcW` x W on the Startup tick nearest b = 0.5, and is exactly 0 on every Active and Recovery tick; mirrored for southpaw (the sign follows the glove's side).
- AC24. **Given** a hook at full blend, **when** the torso turn is read, **then** the rear hook turns by `rearHookTorsoTurnDeg` in the same direction as the cross and the lead hook by `leadHookTorsoTurnDeg` in the opposite direction, in both stances (signs mirrored); **and** footwork: a lead hook uses the jab weight shift with no rear-foot pivot, a rear hook pivots the rear foot like the cross; the pelvis turn is `hipTurnShare` x the signed torso turn; **and** boxer-footwork AC26 to AC28 hold with the new full-scale yaw (a rear hook cancelled into a lead hook reaches its raw lean within `upperBodyFrames` ticks with no per-tick step above the limit).
- AC25. **Given** a landed hook with struck part Head (separately Torso), **when** the reaction is stepped, **then** it follows punch-contact AC8 and AC17 with the `reaction.hook` peaks and frames; its yaw sign follows the striking glove's side (AC9 there); **and** stacking with any other kind keeps every channel within `stackCapShare` x the cross's peak.
- AC26. **Given** the shipped list, **when** J,U; J,K,U; J,K,U(L); U,K; U(L),U are thrown as chains, **then** "Jab, Hook", "One-Two-Hook", "One-Two, Hook to the Body", "Hook, Cross" and "Double Hook" are reported as in AC13 (J,K,U also reports "One-Two" at the cross first), **and** U,U (both head) reports no name; **and** the flow skip applies to every chained punch that extends a prefix (e.g. U after J,K starts at `PhaseFrame` 1 + skip; the second U of U(L),U too; the second U of U,U does not).
- AC27. **Given** the camera rig, **when** a hook contact is registered, **then** the push-in uses `punchIn.crossM`; a jab uses `jabM` as before.
- AC28. **Given** project.godot at step 2, **then** `[input]` has exactly the step-1 actions plus `fight_lead_hook` (physical U) and `fight_rear_hook` (physical I), one key each, none on Escape, Enter, keypad Enter, an arrow key or Space, and no other action uses U or I; the controls hint is the step-2 text.
- AC29. **Given** the fight in both stances (smoke), **when** U (then I) is pressed in range, **then** the stance's lead (rear) glove is further out to its own side than in Idle at mid-Startup, ends on the opponent within `contact.touchToleranceM` + 1 cm of the target part, `ImpactLanded` carries the target part, the Contact text reads `Contact: Lead Hook` (`Rear Hook`), and the glove is never inside the opponent by more than `contact.penetrationToleranceM` + 1 cm on any tick.
- AC30. **Given** U held 2 seconds, **then** exactly one hook starts; **and given** U pressed out of range, **then** no reaction and no Contact text.

**Uppercuts (step 3)**
- AC31. As AC20 for `moves.leadUppercut`, `moves.rearUppercut`, the keys `leadUppercutTorsoTurnDeg`, `rearUppercutTorsoTurnDeg`, `uppercutDipH`, `uppercutDipShare`, `bentArmMinElbowDeg`, `aim.uppercutHeadHeightShare` (strictly between 0 and 1, pinned by a test to its range 0.05 to 0.3) and `reaction.uppercut`.
- AC32. As AC21 for LeadUppercut and RearUppercut.
- AC33. As AC22 for the uppercuts, with the Head aim height = chin + `uppercutHeadHeightShare` x head span (head-body AC6's preferred-height check uses it); **and** the elbow centre is below the glove centre on every Active tick.
- AC34. **Given** a landing uppercut, **when** the glove centre height is sampled each Startup tick, **then** it decreases (non-strictly) until b reaches `uppercutDipShare`, its lowest value equals the dip height of Design U within 1e-6 (including the legal-floor clamp), it then increases (non-strictly) to the plan's height at b = 1; **and** for the Body target the glove's lowest point is at or above the struck torso bottom on every tick (head-body AC6 legal height) for every pair, both stances and every landing gap; the test prints the smallest margin per pair.
- AC35. As AC24 (turns and footwork) and AC25 (reaction with `reaction.uppercut`) for the uppercuts.
- AC36. **Given** the shipped list, **when** comma(L), U and U, comma(L), U are thrown as chains, **then** "Body Uppercut, Hook to the Head" and "Hook, Body Uppercut, Hook" are reported as in AC13; **and** comma (head), U reports no name.
- AC37. As AC28 for step 3: plus `fight_lead_uppercut` (physical M) and `fight_rear_uppercut` (physical Comma); the controls hint is the step-3 text.
- AC38. As AC29 for M and comma: at the uppercut's lowest Startup tick the punching glove is lower than in Idle, at contact it is on the chin area (Head target) or the torso (Body target), Contact text `Contact: Lead Uppercut` / `Contact: Rear Uppercut`.
- AC39. As AC30 for M and comma.

## Balance values
All numbers live in data files, not in this spec or in code (the tables above quote them for the client).
Pointer: `data/balance/player-moves.json` ->
- `input.bufferFrames` (new, 8; range 4 to 10).
- `combo.maxChainLength` (new, 4), `combo.flowSkipFrames` (new, 1; range 0 to 2 and <= smallest punch startup - `footwork.smoothing.upperBodyFrames`), `combo.labelFrames` (new, 60).
- `combos.list` (new): the named combinations (C6).
- `guard.punchFromGuard` (new, true); `guard.raiseFrames` (4 -> 3).
- `moves.jab|cross` frame counts (Part P table), `cancelInto` (C1 matrix, step-1 subset now).
- `moves.slipLeft|slipRight` frame counts (3/15/12 -> 3/12/9), `punchCancelFromActiveFrame` (new, 7).
- `moves.leadHook|rearHook|leadUppercut|rearUppercut` (new; read from steps 2 and 3): frame counts, `reachM`, `cancelInto`.
- `movement.walkSpeedMps` (1.6 -> 2.0).
- `visual.leadHookTorsoTurnDeg`, `rearHookTorsoTurnDeg`, `leadUppercutTorsoTurnDeg`, `rearUppercutTorsoTurnDeg`, `hookArcW`, `hookElbowLiftH`, `uppercutDipH`, `uppercutDipShare`, `bentArmMinElbowDeg` (new; ranges in the JSON comment).
`data/balance/footwork.json` -> `smoothing.upperBodyFrames` (5 -> 4).
`data/balance/hit-reaction.json` -> `reaction.hook`, `reaction.uppercut` (new), `aim.uppercutHeadHeightShare` (new, 0.15). Read-only: `reaction.jab|cross`, `contact.*`, `aim.*`.
`data/balance/camera.json` -> `punchIn.jabM`, `punchIn.crossM` read-only (mapping in Design R).

**Step-wise data rule.** The step-1 file already holds every value of this spec. The current parser ignores unknown keys, so the four new moves and the new `visual` keys are inert until steps 2 and 3 read them. The only lists that step 2 and step 3 must edit are the `cancelInto` lists of jab, cross and the slips (append the built punches per C1).

**Tuning order** if a check fails: (1) hook or uppercut `reachM` down inside its range (AC22, AC33); (2) `visual.bentArmMinElbowDeg` down to 25; (3) `visual.hookArcW` and `uppercutDipH` inside their ranges (pose only). `contact.maxArmStretch`, `contact.leanInMaxDeg` and `aim.maxShortfallM` are not touched; if the checks still fail the developer stops and reports (BLOCKED, back to the designer).

**Note for the developer (test impact, no behaviour change):** `GoldenFollowTraceTests` replays a camera trace recorded at 1.6 m/s using `movement.walkSpeedMps` from the shipped file; with 2.0 it no longer matches. Pin that test's walk step to the recorded 1.6 m/s as a named test constant (it guards widescreen camera behaviour, not the walk speed). Other tests that typed 1.6 or old frame counts (e.g. `FootworkTests`) are updated to read the data. Tests that encode the old rules (no buffer, guard blocks punches, no jab -> jab, cross cancels nothing) are rewritten to this spec's ACs and listed in the PR.

## Boxing notes
Sources: docs/boxing/sources.md. Claims without a source are listed under QUESTIONS for boxing-consultant and are **not** stated as fact here.

Real boxing this spec relies on (already sourced):
- A real throw to first contact takes about 0.11 to 0.14 s for jab and cross, a whole punch about 0.4 to 0.5 s [S5][S6].
- Combination punches are delivered faster than a single maximal punch [S4]; jab and cross are delivered faster than hooks [S4]. This is the basis of the flow skip and of the hooks being slower than the straights.
- The four fundamental punches studied in both stances are the jab, cross, lead hook and rear hook, named by the lead and rear role [S10]. The cross, hook and uppercut are distinct punches with their own body action [S8].
- Solar plexus and liver area are named as targets of the body hook [S2]; the elbow block is the taught defence against hooks and uppercuts to the body [S1][S3].
- A slip is followed at once by a counter [S2][S3]; slips do not evade hooks [S3] (relevant when the opponent attacks; not used here).
- Only the punching hand leaves the guard while the other stays up [S1][S2]: punching straight out of the guard is the real form.
- Hooks and uppercuts are bent-arm punches: the manuals teach the hook with the elbow at about 90 degrees [S2][S3], and measured elbow angles at impact are about 115 degrees for the hook and about 100 for the rear uppercut [S8]. The `bentArmMinElbowDeg` cap (elbow never opens past 145 degrees) is consistent with this.
- Lead and rear uppercuts go to the head (rising to the chin) and to the body, so a body uppercut is a taught punch [S2][S3]; the rear uppercut is taught as a medium-to-short-range counter [S2]. That supports `aim.uppercutHeadHeightShare` at the chin and jaw.
- Range order: straights are the long-range punches, hooks medium-range, uppercuts short-range [S3]; the data's reach order (straights > hooks > uppercuts) follows it. The metres are tuning values.
- Every combination in the shipped list is a taught sequence (sources per entry in C6) [S1][S2][S3]. Taught combinations are 2 or 3 punches long [S2][S3]. In the taught examples the hands alternate except for lead-hand repeats (double jab, double hook) [S1][S2][S3]; no source states this as a rule.
- Real output: elite amateur men averaged about 20 to 21 punches per minute over a bout [S17][S18], i.e. about one punch every 3 seconds; the TV feel comes from bursts, not from the average.

GAMEPLAY ABSTRACTION: whole-punch totals of 0.23 s (jab) and 0.33 s (cross) and bursts of four punches in 0.7 s instead of about 0.4 to 0.5 s per punch [S5][S6] and about 20 punches per minute on average [S17][S18] — the client's request for a TV-like pace. The jab startup (0.083 s) is slightly under a measured throw-to-contact (0.11 to 0.14 s [S6]); the cross startup (0.117 s) is inside it.
GAMEPLAY ABSTRACTION: slip length (0.40 s, counter from tick 10) and walk speed (2.0 m/s) are tuning values instead of real durations or step speeds, which no allowed source gives [S4] — readable, quicker rhythm.
GAMEPLAY ABSTRACTION: the hook and uppercut torso turns have a fixed sign (lead hook and lead uppercut opposite to the cross, rear ones the same way) and sizes of 10 to 30 degrees instead of the real rotation, for which no allowed source gives a direction or an angle [S3][S8] — readable punch differences from the side-on camera.
GAMEPLAY ABSTRACTION: "Jab, Hook" is thrown on the spot instead of with the forward step it is taught with [S2] — the game has no punch step.
GAMEPLAY ABSTRACTION: combination names are shown for chains that match a table entry, whether or not they land, instead of real combinations, which are chosen against an opponent and thrown as set-ups [S2][S3] — a visible reward without a scoring system. The display names are the game's, except One-Two [S1], Double Jab [S1] and Double Hook [S2]; the coaching number system (1 jab, 2 cross, ...) is not in the allowed sources and is not used.
GAMEPLAY ABSTRACTION: hooks and uppercuts are slower than the straights by a few ticks and uppercuts are timed like hooks instead of measured durations (hooks slower than straights is sourced [S4]; uppercut timing is not) — readable cost for the power punches.
GAMEPLAY ABSTRACTION: a punch may follow a slip only from the middle of the evade, which ends the evade, instead of a counter whose timing is not tied to fixed frames [S2][S3] — a readable trade between defence and counter speed.
GAMEPLAY ABSTRACTION: a pressed key is remembered for 0.13 s and the latest press wins instead of a boxer's continuous intent — keyboard input arrives a little early; the short window and single slot keep mashing from playing for the player.
GAMEPLAY ABSTRACTION: a punch thrown out of the held guard drops blocking for the whole punch instead of the free hand staying up as a partial guard [S1][S2] — keeps guard a single readable state; the opponent does not attack yet.
GAMEPLAY ABSTRACTION: a chain cap of 4 (a game cap) with strict alternation (only the lead hand may double, the rear hand never follows itself) instead of any sequence a boxer can throw, where taught combinations run 2 to 3 punches [S2][S3] — readability and anti-mash (vision pillar 1). The game does not claim that real boxers never repeat the rear hand.
GAMEPLAY ABSTRACTION: a recognised combination starts its next punch one tick sooner and shows its name instead of any measurable effect of a well-drilled combination beyond speed [S4] — a visible reward without a damage system.
GAMEPLAY ABSTRACTION: hooks and uppercuts reuse the straight punch's end point (glove lane, aim height, reach tiers) with an added outward arc (hook) or dip-and-rise (uppercut) instead of the real curved path and body action [S8] — reuses the tested contact system; the look is approximate.
GAMEPLAY ABSTRACTION: footwork for hooks and uppercuts reuses the jab (lead hand) or cross (rear hand) leg action instead of each punch's own foot pivot and weight transfer [S8] — no new footwork system in M1.
GAMEPLAY ABSTRACTION: a hook mostly turns the head and an uppercut mostly tips it back, with amounts at or below the cross's, instead of a sourced real reaction (no allowed source gives the direction of head motion [S12][S13]) — readability of which punch landed.
GAMEPLAY ABSTRACTION: every punch, hooks and uppercuts included, chooses head or body with L and shares the Contact rule (root gap within reach) instead of the set-up and exposure each real punch needs [S1] — one readable rule.
Kept from earlier specs: stance mirroring, the head-reach short miss, the legal-height margin above the torso bottom [S16], and the body-punch abstractions of head-body-punches.md.

## Out of scope
- Damage, health, stamina, scoring, knockdowns, punch power differences, accuracy or any new rule other than the buffer, the slip counter window, punch from guard, the cancel matrix, chains, the flow skip and the combo name.
- The overhand, the shovel hook, the check hook, feints, pivots, steps with punches, stance switches, a level change for body punches (head-body E2), a body-specific reaction (head-body E3).
- Opponent AI, attacks, blocking, the opponent guard opening (#22 X3), the impact puff (#22 X1); which slip side evades which punch.
- Changing reaction frame counts, camera values, start positions or `guard.moveSpeedMultiplier`.
- A combo list editor, combo scoring or a combo counter beyond the name label; showing the coaching number system on screen; any HUD beyond the Contact text, the combo label, the target label and the controls hint.
- Gamepad bindings, rebinding, mouse in the fight.
- Any external asset (image, model, font, sound); any code or test (this is a spec).

## Amendments to other specs (applied after G2)
1. **player-controls.md:** Controls table and AC22 gain the step-2 and step-3 actions; "No input buffer" and "While guard is held, jab and cross are ignored" are replaced by Part S; the per-state input table and "Order inside one tick" are replaced by Part S's order; the cancel bullets by C1; AC5, AC6 ("Jab pressed in Jab Recovery is ignored"), AC7, AC8, AC10, AC15 (guard wins) are amended as AC3 to AC10 here; the "no buffering" and "no punching from guard" and "only chains are jab -> cross and slip -> punch" abstraction lines are replaced by this spec's; Out of scope loses "Hooks, uppercuts", "double jab", "Input buffering; combos beyond the cancel rules".
2. **head-body-punches.md:** "Target latched on the tick the punch starts" becomes "on the press tick" (S4; identical for an unbuffered press); every "Jab or Cross" rule applies to every punch; AC4 as AC16 here; Out of scope loses "Hooks, uppercuts".
3. **punch-contact.md:** AC18 replaced by AC15 here; Design R mapping of kinds to reaction entries; push-in mapping.
4. **boxer-footwork.md:** AC31 replaced by AC14 here; AC29's worst case is the slip's first counter tick and the flow punch; footwork mapping F for the new punches; full-scale yaw rule.
5. **roadmap.md** (Producer): "Hooks, uppercuts" move out of "What M1 deliberately skips".

## Optional extras (for G2)
None is built unless the client accepts it.
| # | Idea | Cost / benefit | Default |
|---|---|---|---|
| E1 | Overhand (rear hand, looping over the top), e.g. key O. | A third path shape (arc up and over) and its own reaction; about step-3 size. Famous punch, but overlaps the rear hook visually from a side-on camera. | Not built; a later task. |
| E2 | Show the coaching number with the combo name (`Combo: One-Two-Hook (1-2-3)`). | Trivial text, but the number system must be sourced first and differs between gyms. | Not built. |
| E3 | Buffer depth 2 (a queue) instead of one slot. | Small; makes fast combos more forgiving but lets mashing play strings. | Not built (rejected, see S1). |

## QUESTIONS
**For the client (through the Producer):**
1. (C1, keys) New punches on the **grid U / I = lead / rear hook, M / , = lead / rear uppercut** (left column lead hand, right column rear hand; J / K unchanged; L still means body for every punch). OK, or would you prefer a different layout (e.g. modifiers held with J / K)?
2. (S3, guard) Punches may now start **straight out of the held guard** (blocking stops for that punch, the guard comes back up if S is still held). Recommended; the alternative is to keep "no punching while guarding" (one data switch, `guard.punchFromGuard`).
3. (Order) Ship in three PRs: **step 1 pace + slip-then-punch + combos with jab/cross**, then step 2 hooks, then step 3 uppercuts, each with its own short playtest? (Recommended: you feel the pace fix within one PR.)

**For the Producer:** P1 re-classify (see "Size and order of work": six systems overall; step 2 alone is above the line). If the client wants one PR, expect about 1600 to 2100 diff lines. Per-step playtest checklists can be supplied on request; the checklist below tags each item with its step.

**For boxing-consultant:** done (work/27/boxing-review.md). No open item.
**For tech-artist:** none (M1).

## Boxing review outcome (2026-12-08)
| Review item | Decision |
|---|---|
| B2h, B2j, B2l: One-Two-Hook-Cross, Cross-Hook-Cross, Jab-Rear Uppercut-Hook-Cross not sourced | **Dropped.** Replaced with sourced sequences: One-Two, Hook to the Body [S2]; Hook, Body Uppercut, Hook [S2]; Jab, Cross to the Body, Jab [S3]; Jab to the Head, Jab to the Body and the reverse [S1]. |
| B2d: "Upstairs" is gym slang | Renamed "Body Jab, Cross to the Head". |
| B2k: Double Hook | Renamed "Double Hook" (the source's name). |
| B2m: Rear Uppercut, Hook needs targets | Now `rearUppercut:body, leadHook:head` ("Body Uppercut, Hook to the Head"). |
| B2g: One-Two-Hook | Lead hook target set to head, so that it is distinct from the new body version. |
| B4b: jab startup is not "close to" a real throw | Reworded as "slightly under". Jab kept at 5 ticks: 7 would make it equal to the cross startup and undo much of the pace fix. |
| B3: chain cap 4 | Kept, labelled a game cap (the sourced combinations are 2 to 3 punches). Alternation is labelled a game rule. |
| B1b, B1c, B2n, B4a, B4c to B4e, B5b, B6 | Kept as or added as GAMEPLAY ABSTRACTION lines (Boxing notes). |
| Several entries matching the same chain (new because of the suffixed entries) | New rule C3: the most specific entry wins, then the earlier one (AC13). |

## Playtest checklist
Five things the client checks by hand at G3 (the step in brackets is the PR that first makes the item checkable).
1. (step 1) Walk in with D: it is noticeably quicker. Throw J and K: each punch snaps out and is back faster than before, and J, K, J, K pressed quickly flow into each other; mashing J and K never strings more than four punches without a short pause.
2. (step 1) Press Q (or E) and then J or K at any moment while the head is still moving, even right away: the punch always fires as the slip comes out, never "nothing happens". Hold S and press J: the jab fires out of the guard and the gloves go back up while S is still held.
3. (step 1) Throw J then K quickly: "Combo: One-Two" appears under the Contact text. Try J, J, K ("Double Jab, Cross") and, holding L only for the first J, J then K ("Body Jab, Cross to the Head"); the name appears even when the punches miss.
4. (step 2) Press U and I near the opponent: the glove swings out to the side and comes round into the side of the head, which turns away; J, K, U shows "One-Two-Hook", and holding L for the U gives "One-Two, Hook to the Body": that hook lands on the side of the body, above the waistband. U with L, then U without L shows "Double Hook". In southpaw, U throws the right glove.
5. (step 3) Press M and comma close in: the glove dips a little and rises into the chin, the head tips back; from further away the uppercut falls short where a jab would still land. Comma with L held, then U, shows "Body Uppercut, Hook to the Head".
