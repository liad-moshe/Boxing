# Spec: Overcommit and counters (slice F4)

Status: APPROVED (G2, 2026-12-26)   Issue: #55

Slice F4 of docs/specs/fight-feel-architecture.md (APPROVED at G2, 2026-12-17; Part 3 "T5 Overcommitment and counters",
AC1, AC21, AC22, AC23, Q6, boxing claim 7). This is the short slice spec the architecture asks for: it carves F4 out and
points back to the architecture for everything it does not repeat. Where the two differ, this file wins for slice F4 only.
It builds on F1 (docs/specs/stamina-condition.md), F2 (docs/specs/health-ko-points.md) and F3
(docs/specs/range-bands-reach.md). Tunables: the `overcommit` and `counter` blocks of `data/balance/fight-feel.json`, plus the
existing `stamina.costs.whiffExtra` and `scoring.counterBonus`, which F4 is the first to use.

## Goal
Make a missed big punch cost something. A cross, hook or uppercut that hits nothing leaves the boxer open for longer, and a
punch that catches him there, or while he is still winding up a big punch, is a Counter that hurts more. Patience and
timing beat mashing (pillar 1).

## Player story
As a player, I want my slip or step back to turn the opponent's wild punch into a stronger hit of my own, and my own wild
misses to be risky, so that I win by reading the opponent instead of throwing everything.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none new) | - | No new key and no input change (docs/kb/input-map.md is untouched). |

## Scope of this slice
Built here (the three systems of the slicing table):
1. **Core whiff and counter:** the whiff rule (R1), the Counter rule and its effects (R3, R4), and the CPU's minimal whiff
   punish (R6).
2. **Fighter Recovery:** the longer Recovery and its cost (R2).
3. **Banner:** the "Counter!" text (R5).

**Deferred from T5, on purpose:**
- **The whiff lurch** (`overcommit.lurchDeg`): the value is parsed and validated here but has no effect. It is a new pose, so
  it belongs with the animator work of slice F8, where the tech-artist decides the look (see Q1). In F4 the player sees a
  whiff as the glove coming back more slowly.
- **The event list** (`FightEvent`: Whiff, Counter): F5. F4 exposes the same facts read-only on the bout and the fighter (R3).
- Momentum on a Counter (F15), hit-stop and shake (F5), sounds (F9), richer CPU counter tactics (F21).

## Rules
Terms: a **power punch** is a cross, lead hook, rear hook, lead uppercut or rear uppercut, to the head or the body. All rules
are the same for the player and the CPU.

### R1. What is a whiff
Decided once per punch, from the whole Active phase:
| What happened during Active | Whiff? |
|---|---|
| No Contact: the gap is beyond the punch's effective reach (head or body) | **Yes** |
| No Contact: a short head miss (gap in reach, but the glove cannot reach the head) | **Yes** |
| Contact with outcome **Slipped** (only a jab or cross to the head can be slipped) | **Yes** |
| Contact with outcome **Blocked** (only a head punch can be blocked) | No |
| Contact with outcome **Landed** | No |
So a body punch whiffs only by being out of reach, and a hook or uppercut only by distance. A Contact on any Active tick
counts, not just the first. A jab can be a whiff by this table, but nothing in F4 follows from it: the jab is exempt.

### R2. WhiffRecovery: longer Recovery and its cost
- When a power punch enters Recovery (its **first Recovery tick**, W) as a whiff, on that tick:
  1. its Recovery length becomes the move's `recoveryFrames` + `overcommit.extraRecoveryFrames[kind]` (`cross`; `hook` for both
     hooks; `uppercut` for both uppercuts), fixed for that punch;
  2. the boxer pays `stamina.costs.whiffExtra` once, under F1's cost rules (never below 0, restarts the regen delay).
- **WhiffRecovery** is the state from tick W to the last tick of that longer Recovery, or until the punch is cancelled.
- **Cancels are unchanged.** A slip, or a named follow-up punch, can still cancel from tick W on. The cancel ends
  WhiffRecovery on the tick the new action starts, but the `whiffExtra` cost stays paid, also when the cancel is on W itself.
- The rule C7 reset (punch-variety-and-pace.md) starts after the last tick of the longer Recovery, as after any punch.
- `Phase` reads Recovery for all of it, and the pose eases back over the longer length with no snap.
- Never extended and never charged: a jab, a Landed punch, a Blocked punch, a slip.
- Order: paying on W comes before that tick's own action cost, regen and condition update. The condition latched by an action
  starting on W is still the one from the end of the tick before (F1 R4).

### R3. What is a Counter
A Contact is a Counter when **both** hold on the contact tick, read after both fighters have ticked (the moment the
Landed / Blocked / Slipped outcome is decided):
1. the outcome is **Landed** (a Blocked or Slipped punch is never a Counter); and
2. the struck boxer is in **PowerStartup** (Phase Startup of a power punch) or in **WhiffRecovery**.

- Any punch kind can be a Counter, jabs and body punches included. The attacker needs no slip or guard first.
- A boxer in either window is neither guarding nor evading, so every Contact on him is Landed and therefore a Counter.
- **Not open:** Active ticks of any punch; Recovery of a Landed or Blocked punch; every phase of a jab; slips, guard, Idle.
- **Exact windows** in ticks (both ends included), shipped data, not cancelled:
  | Punch | PowerStartup, Fresh / Tired / Exhausted | WhiffRecovery |
  |---|---|---|
  | Cross | ticks 1 to 7 / 10 / 13 | Recovery ticks 1 to 13 (10 + 3) |
  | Lead hook, lead uppercut | ticks 1 to 7 / 10 / 13 | Recovery ticks 1 to 16 (11 + 5) |
  | Rear hook, rear uppercut | ticks 1 to 8 / 11 / 14 | Recovery ticks 1 to 18 (13 + 5) |
  A flow punch starts `flowSkipFrames` later in its Startup, so its window is that much shorter. The window opens on the
  punch's start tick itself, and closes before the first Active tick.
- **Trades.**
  - Both in power Startup: the boxer whose punch reaches Active first lands a Counter. The struck boxer is not stunned (F2),
    so his own punch goes on. It is an ordinary hit if it lands, because the first punch landed and so is not a whiff.
  - Both make Contact on the same tick: both are in Active, so **neither** is a Counter; both land as ordinary hits. Two
    Counters on one tick are impossible.
- Exposed read-only: the strike of the tick says whether it was a Counter, and each fighter says whether he is in
  WhiffRecovery.

### R4. What a Counter does
- **Damage:** F2's formula with its reserved `counterMult` term = `counter.damageMult`:
  damage = `headDamage[kind]` x powerFactor x chinFactor x conditionMult x `damageMult` x targetMult.
  Everything multiplies and nothing is capped: a Tired boxer's Counter is 0.85 x 1.4 = 1.19 of a Fresh ordinary hit; a body
  Counter keeps `bodyHealthShare`.
- **Wear:** unchanged formula, `wearShare` of the (larger) loss.
- **Punch points:** the punch's normal weight **+** `scoring.counterBonus` (added once, never multiplied). Shipped: jab 2, power 3,
  body 2.
- **Hit reaction:** each peak amount of the punch's reaction x `counter.reactionMult`, **before** the existing stack cap
  (`reaction.stackCapShare` x the cross's peak), which still limits the sum. Frame counts are unchanged. Shipped: a lone
  Counter cross reaches exactly the cap.
- **Unchanged:** the struck boxer's state, timing, input and stamina (no stun), the CPU brain's reaction to being hit, the
  camera push-in, the glove squash and the existing texts.

### R5. What the player sees
- A new text label directly under the "Hit by CPU" line, in the same outlined style and size:
  | Who landed it | Text | Colour |
  |---|---|---|
  | The player | `Counter!` | white, like the Contact text |
  | The CPU | `CPU Counter!` | the warm red of the Hit by CPU text |
- It appears on the contact tick and stays `feedback.contactTextFrames` ticks (45 = 0.75 s). A newer Counter by either boxer
  replaces it and restarts the count; other hits do not. The existing "Contact: ..." and "Hit by CPU: ..." texts still show.
- It has its own label, so the second punch of a One-Two does not wipe "Counter!" after a few ticks.
- No text is shown for a whiff.

### R6. The CPU's minimal whiff punish (gap-fill)
T5 expects the CPU to take these windows, but the shipped CPU never looks at them, so AC23 would rest on luck. The
architecture allows "a minimal CPU use of its mechanic only where an AC needs it". This is that minimum:
- When a player's power punch enters WhiffRecovery on tick W, the brain checks **once**, on tick W + `counter.aiPunishDelayFrames`.
  It may punish only if: the player is still in that WhiffRecovery; the brain is in Approach, Stalk or Recover; its fighter is
  Idle, GuardRaising or Guarding; and the gap is within the CPU's effective reach of `defence.counterPunch` (ai-opponent.json).
  *Clarification after G2 (2026-12-26):* its fighter must also be able to start that punch, so that a press on this tick
  starts it. Inside its own rule C7 reset it cannot, unless the punch is a named follow-up there (the cross is after the
  CPU's jab, not after its cross). Then nothing is drawn or pressed, and there is no later check for this whiff.
- If so, it draws one number. Below `aiPunishChance` it enters Recover (as after its slip-counter) and presses
  `defence.counterPunch` to the head on that tick. Otherwise it carries on as if nothing happened. There is no tell: the
  player's own miss is the warning.
- If any condition fails, or `aiPunishChance` is 0, nothing is drawn. The defence read (ai-opponent.md D1) of the same tick
  goes first; if it starts a defence there is no punish check.
- The brain gets two more yes/no values in its view (player in WhiffRecovery; and, clarification after G2 2026-12-26, its
  fighter can start `defence.counterPunch` now) and plain numbers in its tuning: no fighter, geometry or delegate
  (ai-opponent.md AC9 still holds).
- Shipped timing: a Fresh CPU's cross lands on the 11th tick of the player's Recovery, inside every window of R3. A Tired
  CPU's lands on the 14th (too late for a missed cross), an Exhausted one's on the 17th (only rear hook and uppercut).
- Known limitation: the brain knows no head-reach table, so an Anvil CPU punishing Ghost from beyond about 1.00 m throws a
  cross that falls short, and is itself open.

### R7. Order inside one bout tick
1. The player ticks (R2 is applied when his punch enters Recovery). 2. The range query and the band. 3. The brain decides
(R6), the CPU ticks (R2). 4. Outcomes; a Slipped outcome is noted on the attacker for R1; the Counter flag (R3).
5. `blockedHit`, then damage and points with the Counter effects (R4), then KO, clock and decision (F2 R5).
6. Stamina settles (F1, F3). After the bout ends nothing changes; a Counter that ends the fight still shows its text.

### R8. Off switch
There is no new `enabled` key. As in F3, the overcommit setup of a bout is optional: without it a bout is exactly the pre-F4
one (no extension, no `whiffExtra`, no Counter, no punish draw). The game always passes it; the older smoke sections
may run without it.

## Acceptance criteria
Architecture AC numbers are reused and split; new ones are AC-F4-x. "Core" is an xUnit test in tests/Core.Tests; "S" is the
headless smoke scene; "P" is the playtest. Tests read expected numbers from the parsed files, never literals.

**Data**
- AC1. (Core) **Given** the shipped fight-feel.json, **when** the F4 parser reads `overcommit` and `counter`, **then** every key is
  read with its shipped value, **and** a copy with any key missing, of the wrong type or out of the range in its block's
  `_comment` (including `extraRecoveryFrames.jab` other than 0) throws an error naming the key (for example
  `overcommit.extraRecoveryFrames.hook`).

**Whiff and Recovery**
- AC21.1. (Core) **Given** each of the five power punches, to the head and to the body, for the player and for the CPU, **when**
  it is thrown out of reach, **then** its Recovery lasts `recoveryFrames` + `extraRecoveryFrames[kind]` ticks, its Startup and
  Active are unchanged, and the boxer is in WhiffRecovery on exactly those Recovery ticks. The same holds for a short head miss
  (head-reach check answering no) and for a head cross that is Slipped.
- AC21.2. (Core) **Given** a jab with any result, or a power punch that Landed or was Blocked, **then** its length equals the move
  data, the boxer is never in WhiffRecovery and no `whiffExtra` is paid.
- AC21.3. (Core) **Given** a power punch that whiffs, **then** `stamina.costs.whiffExtra` is paid once, on its first Recovery tick,
  and the regen delay restarts there. **Given** it is cancelled on any Recovery tick by a slip or a named follow-up, **then** the
  cancel is legal on the same ticks as before F4, WhiffRecovery is false from the cancel tick on, and the cost was still paid
  once.
- AC21.4. (Core) **Given** a whiffed power punch not cancelled, **then** the C7 reset covers the `unnamedResetFrames` ticks after its
  longer Recovery, and its pose amounts fall on every Recovery tick, stay within 0 to 1 and never change by more per tick
  than the same punch's normal Recovery.

**Counter**
- AC22.1. (Core) **Given** B in each phase of each punch kind (whiffed, Landed and Blocked), a slip, the guard or Idle, **when** A's
  punch reaches him, **then** it is a Counter exactly when R3 says so. The test covers the first and last tick of each window and
  the tick just outside it, each attacker kind, both targets, Tired and Exhausted Startup, a flow punch, and both boxers as A.
- AC22.2. (Core) **Given** a Counter, **then** the health lost equals the same hit's ordinary loss x `damageMult` (within 1e-9) for
  Fresh, Tired and Exhausted, head and body; wear is `wearShare` of that loss; and the points rise by the normal weight +
  `counterBonus`. **Given** any other Landed punch, **then** damage and points equal F2's.
- AC22.3. (Core) **Given** both boxers in power Startup with A reaching Active first, **then** A's hit is a Counter, B's punch still
  plays on, and B's hit, if it lands, is not. **Given** both make Contact on the same tick, **then** neither is a Counter.
- AC22.4. (Core) **Given** a Counter from rest, **then** each reaction peak is min(peak x `reactionMult`, `stackCapShare` x the
  cross's peak), with unchanged frame counts; **given** any run of stacked Counters, **then** no amount passes that cap.
- AC22.5. (S) **Given** a scripted Counter by the player (separately by the CPU), **then** the label reads `Counter!` in white
  (`CPU Counter!` in the warm red) from the contact tick for `contactTextFrames` ticks, and stays when an ordinary hit follows.
  At 16:9 and 4:3 it overlaps no other HUD text, bar, clock or end text. **Given** an ordinary, Blocked or Slipped hit, **then**
  it stays hidden.

**CPU punish**
- AC-F4-1. (Core) **Given** `aiPunishChance` 1 and a whiffed player power punch meeting every R6 condition, **then** the CPU starts
  `defence.counterPunch` on tick W + `aiPunishDelayFrames`, draws once, enters Recover, and a Fresh CPU's punch lands as a
  Counter for all five kinds. **Given** any one condition broken, a whiffed jab, or chance 0, **then** there is no punch and no
  draw. **Given** the shipped chance over 1000 eligible whiffs, **then** the punished share is within 0.05 of it.

**Balance (AC23)**
- AC23. (Core) **Given** the setup, scripts and measures below, **then** over seeds 1 to 10:
  (a) the fundamentals script has the better damage ratio in at least 8 seeds; and
  (b) with M and F the total Counters **taken** by the masher and by the fundamentals script, M >= 3 x F and M >= 10.
  - *Setup:* Anvil against Anvil; shipped data, with stamina, health, range and overcommit all on; `boutEnd.roundSeconds`
    replaced by 90; AI `randomSeed` = the seed; no head-reach check (as in F2's feel tests). Each script plays its own fresh
    bout per seed, until the KO or time-up.
  - *Every tick* the script reads the bout as the previous tick left it. g = the gap; J and R = the player's effective jab and
    cross reach.
  - *Masher:* never guards or slips. Walks forward while g > R, else stands. On ticks 0, 6, 12, ... with g <= R it draws n
    from its own `AiRandom(1000 + seed)` and presses punch number floor(6n) of: jab, cross, lead hook, rear hook, lead uppercut,
    rear uppercut, to the head. It draws at no other time.
  - *Fundamentals:* holds guard on every tick and walks forward while g > J. It makes at most one press per tick, the first
    that applies:
    1. in a slip, on the tick before its first counter frame (Active frame `punchCancelFromActiveFrame` - 1), and g <= R:
       press the cross;
    2. not in a punch or slip, the CPU in Startup of a **head cross** at PhaseFrame <= (its Startup length - the slip's
       `startupFrames`), and g within the CPU's effective cross reach: press slip left;
    3. not in a punch or slip, the CPU not in a punch, g <= J, and the player's condition Fresh: press the jab.
  - *Damage ratio:* dealt = CPU health lost, taken = player health lost, at the end of the bout. Fundamentals is better when
    dealt(F) x taken(M) > dealt(M) x taken(F). This avoids dividing by zero; a tie counts as not better.
  - The test prints dealt, taken, Counters and result per seed for both scripts.

  **If the shipped values miss AC23**, the developer may tune only these, in this order, one at a time, in the smallest step
  that passes, and records the final values in the data file:
  | Order | Key | Shipped | Allowed for AC23 |
  |---|---|---|---|
  | 1 | `counter.aiPunishChance` | 0.5 | 0.3 to 0.8 |
  | 2 | `counter.aiPunishDelayFrames` | 3 | 1 to 5 |
  | 3 | `overcommit.extraRecoveryFrames` hook and uppercut (kept equal) / cross | 5 / 3 | 4 to 8 / 2 to 5 |
  | 4 | `counter.damageMult` | 1.4 | 1.25 to 1.75 |
  Not allowed: changing the scripts, seeds or measures, `health.*`, `stamina.*`, ai-opponent.json or player-moves.json. If no
  value in these ranges passes, stop and send the printed table to the designer.

**Safety**
- AC-F4-2. (Core) **Given** a bout without the overcommit setup, **when** a seeded 3-minute script runs, **then** every tick equals the
  pre-F4 build's and all existing Core tests pass unchanged. **Given** the setup on, the same seed and the same input, **then** two
  bouts are identical on every tick, and the per-tick time budget test (`checks.coreBudgetMs`) passes.
- AC-F4-3. (Core, forgiving) **Given** the setup on, **then** F2's AC-F2-5 (a), (b) and (c) still pass.
- AC-F4-4. (P) The five playtest items below.

## Balance values
All tunable numbers live in data/balance/fight-feel.json, not in this spec or in code (numbers above are illustrations).
Pointer: data/balance/fight-feel.json → `overcommit`: `extraRecoveryFrames` (`jab`, `cross`, `hook`, `uppercut`), `lurchDeg` (parsed
only); `counter`: `damageMult`, `reactionMult`, `aiPunishChance`, `aiPunishDelayFrames`; `stamina.costs.whiffExtra`;
`scoring.counterBonus`. Read-only: player-moves.json (frames, reach, `feedback.contactTextFrames`), ai-opponent.json
(`defence.counterPunch`), hit-reaction.json (`reaction.*`).

Changes to the approved blocks:
- **No approved value changed** (extra Recovery 0 / 3 / 5 / 5, `damageMult` 1.4, `reactionMult` 1.3, `whiffExtra` 3, `counterBonus` 1).
- **New keys:** `counter.aiPunishChance` 0.5 and `counter.aiPunishDelayFrames` 3 (R6). About half of your big misses in reach are
  punished: often enough to teach, not every time (forgiving default). They sit here, not in ai-opponent.json, like
  `surge.aiAttackChanceMult`.
- **Stricter range:** `extraRecoveryFrames.jab` must be exactly 0, because the jab exemption is an approved rule, not a tuning value.
- `lurchDeg` keeps its value but waits for F8.

AC23 has **not** been run: these values are a hand estimate. The risk is known: each landed punch sends the CPU back and
restarts its attack cooldown, so a masher who keeps landing is rarely attacked. The punish (R6) is what makes his misses cost.
Size estimate: about 250 to 330 lines of implementation, without tests.

## Boxing notes
Lasting note: docs/boxing/defence-and-distance.md. Claim 7 of the architecture covers this slice; the one addition to it is
counters after a block [S2].
- Coaches teach returning to a balanced stance after punching [S19].
- A defence is followed by a counter, for example a slip and then a punch [S2][S3][S19].
- A step back lets the punch fall short, and the boxer then comes back into range [S2][S3][S19].
- A jab that lands before an incoming lead hook disrupts the attack [S3][S19].
- In one study of elite amateur bouts, winners threw fewer air punches than losers [S25] (an association, not a cause).

GAMEPLAY ABSTRACTION: a missed power punch gets a fixed number of extra Recovery ticks and a stamina cost instead of any measured
cost of a miss (coaches teach returning to a balanced stance after punching [S19]; no registered source read for this slice
measures what a miss costs) — a readable price for wild punches.
GAMEPLAY ABSTRACTION: a hit in a fixed window gets a damage, reaction and points bonus instead of any measured effect (no allowed
source gives a vulnerability window or a counter bonus) — makes timing pay visibly.
GAMEPLAY ABSTRACTION: the jab is exempt from both windows, although coaches teach counters against the jab too [S2] — it stays
the safe probe.
GAMEPLAY ABSTRACTION: a blocked power punch gets no extra Recovery and no Counter window instead of the counters coaches teach
after a block, for example a jab after blocking a lead hook [S2] — one simple lesson: make him miss.
GAMEPLAY ABSTRACTION: the CPU punishes a miss by a fixed delay and a chance instead of reading the opponent — forgiving, testable.

### Boxing claims for review (boxing-consultant)
1. The five sourced lines above, as worded (architecture claim 7, already reviewed).
2. Resolved (boxing review, 2026-12-25): counters after a block hold on [S2]. [S3] was dropped from that line because its block
   case was not checked.

## Out of scope
- Momentum, fury and surge (F15); hit-stop, exchange, shake and the event list (F5); any sound (F9).
- The whiff lurch and any other new pose, tint or effect (F8); banner styling (M2).
- CPU counter tactics beyond R6: baiting, choosing the punch or target, stepping in to punish (F21).
- Composure and heart (F20), body damage (F11), pivots caught as Counters (F13), the stopping jab (F12).
- Any stun or stagger; new cancel rules; a penalty for whiffed jabs; changes to reach, move frames or the CPU's attack rhythm.
- Open issues #38 and #50. Any new key, setting or external asset.

## Playtest checklist
Five things the client checks by hand at G3. Pick Anvil for both boxers.
1. Stand just out of range and throw a hook (U or I): the glove takes visibly longer to come back than after a hook that lands. A missed jab (J) comes back as quickly as ever.
2. Stand about one step outside the CPU's stopping distance and miss five or six hooks on purpose: about half the time the CPU answers with a cross and a red "CPU Counter!" shows, and your health drops more than from a normal hit.
3. Make the CPU miss: slip (Q or E) just as its cross comes, or step back (A) and then in again (D), and punch at once. When you catch it, a white "Counter!" shows and its health bar takes a bigger bite than from the same punch normally.
4. Hold guard (S), block a CPU cross and punch back: no "Counter!" appears for that blocked punch, only the normal texts, and all texts stay readable without covering each other.
5. Play one round mashing every punch key and one round with jabs, guard and slips: mashing gets you countered much more often, and the patient round clearly goes better.

## QUESTIONS
None open. The client answered both at G2 (2026-12-26):
- Q1. The approved design also has the boxer's body lurch forward on a big miss. **Answer: the lurch waits for slice F8** (the
  visual slice); in F4 the slower glove shows the miss.
- Q2. The CPU gets one new habit: when you miss a big punch within its reach, it answers with a cross. **Answer: yes, it
  punishes about half of those misses** (`counter.aiPunishChance`).
