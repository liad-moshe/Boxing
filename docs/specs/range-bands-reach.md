# Spec: Range bands and live reach (slice F3)

Status: APPROVED (G2, 2026-12-22)   Issue: #53

Slice F3 of docs/specs/fight-feel-architecture.md (APPROVED at G2, 2026-12-17; Part 2 "T2 Range band" and "Reach versus
pressure" (live reach only), Part 4 T7 (the Outside rest regen), AC1, AC12, AC13, Q4, boxing claim 8). This is the short
slice spec the architecture asks for: it carves F3 out, adds no new mechanic and points back to the architecture for
everything it does not repeat. Where the two differ, this file wins for slice F3 only. It builds on slices F1
(docs/specs/stamina-condition.md, PR #49) and F2 (docs/specs/health-ko-points.md, PR #52). Tunables: the `rangeBands` and
`reach` blocks of `data/balance/fight-feel.json` (gap-filled for this slice, one value changed, see Balance values) and the
existing `stamina.restRegenMult`.

## Goal
Give the bout one shared range band (Pocket, Mid, Outside) that later slices (camera F6, exchange F5, ropes F13, clinch
F14) read, make the reach stat change how far each boxer's punches land, and let a boxer who steps right out of range
recover stamina faster. Distance becomes a resource: backing out is how you get your stamina back faster in this game (a
game rule, not a claim about boxing, see the abstraction lines in Boxing notes), and the long-armed boxer has a small edge
at the end of his range (pillar 1, readable fundamentals).

## Player story
As a player, I want backing well out of range to refill my stamina faster, and a long-armed boxer to reach a little
farther than a short-armed one, so that I learn to manage distance instead of standing in front of the opponent.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none new) | - | No new key and no input change (docs/kb/input-map.md is untouched). The band changes only with the gap, which the existing walk keys and the CPU's walk change. |

## Scope of this slice
Built here (the three systems of the slicing table: Core band; reach from stats; AI engage check):
1. **Core band:** a per-bout `RangeBand` (Pocket / Mid / Outside) from the tick's root gap with hysteresis (T2), exposed
   read-only on the bout, plus its one rule consumer that F1 reserved for F3: the Outside rest regen
   (`stamina.restRegenMult`, R3).
2. **Reach from stats:** each boxer's effective `reachM` per punch kind, scaled by his reach stat, used by every rule
   that today reads a punch's `reachM` (R2).
3. **AI engage check:** the CPU's engage gap and head-reach checks re-proven with live reach for every roster pairing, a
   new setup check that the CPU never stalks from Outside, and the CPU's defence read using the player's effective reach
   (R4).

**What F3 does with `restRegenMult`: it WIRES it** (R3). F1 parsed it and gave it no effect, and F1's AC33.3 says "no rest
multiplier before slice F3"; T2 lists it as the meaning of Outside. The architecture's other uses of the band stay
reserved for their slices: Pocket camera (F6), exchange flag and hit-stop extra (F5), fury decay Outside (F15), pinned
hysteresis (F13).

These are **later slices, not built here**: stopping jab and slip-step (F12); ropes, Pinned and pivot (F13); clinch (F14);
camera framing and the Pocket camera state (F6); exchange, hit-stop and shake (F5); CPU tactics that choose a band (F21);
issue #50 (tired guard raise and slip).

## Rules

### R1. The range band (T2)
- One band per bout, shared by both boxers, from the root gap `g` returned by the tick's **one** range query (`Bout.Gap`,
  taken after the player's tick; ai-opponent.md rule B3, AC9). No second gap is computed for the band.
- Let P = `rangeBands.pocketMaxM`, M = `midMaxM`, h = `hysteresisM`. The **plain band** of a gap is Pocket if g <= P,
  Mid if P < g <= M, Outside if g > M. All comparisons are exact as written within 1e-9 (a gap within 1e-9 above a
  boundary counts as at it).
- **Start:** a new bout (New Game, ring reload) starts in the plain band of its start gap (3.0 m today, so Outside), no
  hysteresis.
- **Each tick**, from the previous band B and this tick's g:
  | Previous band B | Rule | New band |
  |---|---|---|
  | any | the plain band of g is B or nearer than B | the plain band of g (entering a nearer band happens at the boundary) |
  | Pocket | g > P but g <= P + h | Pocket (hysteresis) |
  | Mid | g > M but g <= M + h | Mid (hysteresis) |
  | any | otherwise (g above B's boundary + h) | the plain band of g |
  The hysteresis lag applies only when moving to a farther band. (A jump of more than one band in one tick cannot happen
  at walk speed; the last row decides it if a test forces one.)
- The band is computed right after the range query, before the brain decides, so every rule of the same tick (R3, and
  later slices) reads this tick's band. It is exposed read-only on the bout (for tests and later slices); it never
  changes a fighter's input, position or timing in F3.
- **Invariant (cross rule, Balance values):** M is at least the longest base `reachM` x (1 + `reach.maxShare`), so no
  punch of any boxer can land while the band is Outside (Outside means g > M).

### R2. Live reach
- Each boxer's reach multiplier, fixed for the whole bout from his own fighters.json entry (the player's and the
  opponent's picks; the same boxer twice is allowed; no picks means the first roster entry for both, as today):
  `reachMult` = 1 + clamp((reach stat - `reach.neutralStat`) x `perStatPointShare`, -`maxShare`, +`maxShare`).
- His **effective reach** of each punch kind = base `reachM` (player-moves.json, `moves.<kind>.reachM`) x `reachMult`.
  Both boxers use the same formula (the CPU is the second fighter under the same rules).
- The effective reach replaces the base reach in every rule that reads a punch's reach for that boxer:
  1. the root-gap reach check of his own punches (`PunchInReach`, and the Contact on the first Active tick);
  2. the `reachM` argument of the player's live head-reach check (head-body-punches.md Design 3a), asked as today once on
     the tick a player Head punch starts;
  3. the `reachM` argument of each call that builds the CPU's head-reach table at ring setup (ai-opponent.md X4; still at
     most one call per CPU Head punch kind per ring, never in a tick);
  4. the CPU's defence read (ai-opponent.md D1): "the gap is within that punch's reach" uses the **player's** effective
     reach of that punch kind (so the CPU reads every player punch that can land, and none that cannot).
- Unchanged: the miss pose of an out-of-reach punch (`visual.punchExtendH`), walk speed, `movement.minSeparationM`, the
  walk bounds, the band thresholds (R1 is per bout, not per boxer), every frame count, the hit outcome rules, damage and
  points. The visual arm length (`look.armLengthScale`) is a look value and is not changed or read by this rule.
- With `perStatPointShare` 0 every multiplier is exactly 1 and every reach is exactly as before F3.
- Shipped effect (from the shipped files; tests read the files): Ghost (reach 7) x1.03, Anvil (reach 5) x1.00.
  | Punch | Base reachM | Anvil | Ghost | Ghost's edge |
  |---|---|---|---|---|
  | Jab | 1.10 | 1.10 | 1.133 | +3.3 cm |
  | Cross | 1.25 | 1.25 | 1.2875 | +3.75 cm |
  | Lead hook / rear hook | 0.85 / 0.96 | 0.85 / 0.96 | 0.8755 / 0.9888 | +2.6 / +2.9 cm |
  | Lead uppercut / rear uppercut | 0.84 / 0.95 | 0.84 / 0.95 | 0.8652 / 0.9785 | +2.5 / +2.9 cm |
  A Head punch still lands only where the head-reach check also says yes; for Ghost the check is now asked up to his
  longer reach, so his head-reach limit is never shorter than before and may be up to 3 percent longer (the test prints it).

### R3. Outside rest regen (the F1 hook)
- F1's regen rule (stamina-condition.md R3) gains one multiplier: on a tick on which regen runs, the regen is also x
  `stamina.restRegenMult` when **this tick's band is Outside** and the boxer's state at the end of the tick is **not a
  punch** (any phase of any punch kind). It multiplies with `guardRegenMult` (guarding Outside: x `guardRegenMult` x
  `restRegenMult`).
- Unchanged: the regen delay (`regenDelayFrames` after the last cost), the costs, max stamina, the condition and its
  hysteresis. Walking, guarding and slipping are "not a punch" (a slip's own cost restarts the delay anyway).
- Both boxers follow the same rule (the band is shared). With `stamina.enabled` false there is no regen at all; with
  `restRegenMult` 1 the regen is exactly F1's.
- This supersedes F1's AC33.3 clause "a boxer at an Outside-band gap regens at the same rate as at any other gap": that
  F1 test is updated to expect R3 (with `restRegenMult` set to 1 it still passes as written).

### R4. AI engage check
The brain's states, rolls and numbers are unchanged (ai-opponent.md Parts A and D); F3 only re-proves its distances
under live reach and adds one setup check.
- **E1 (head reach, AC31 re-run):** for every CPU boxer against every player boxer of the roster, in both CPU stances, the
  CPU's head-reach table limit (built with the CPU boxer's effective reach, R2.3) of the first Head punch of every plan in
  `attack.plans` is at least `approach.engageGapM`. Live reach can only raise a limit for a boxer above the neutral stat,
  so the tightest pairing stays Anvil's jab on Ghost (about 0.83 m, `engageGapM` 0.80).
- **E2 (root reach):** for every roster boxer, `engageGapM` is at most his effective reach of the first punch of every
  plan (body plans included).
- **E3 (band, new):** `engageGapM` + `reengageMarginM` must be at most `rangeBands.midMaxM`, so the CPU's Stalk zone (where
  its attack rolls and tells start) is never Outside. Checked when the bout's tunings are combined (Core; both files
  parsed), it throws naming `approach.engageGapM` if broken. Shipped: 0.80 + 0.10 = 0.90 <= 1.33 (Stalk is in Pocket).
- E1 and E2 are Core tests that print the limits (like AC31); a roster or data change that breaks them must lower
  `engageGapM` (as decision XD3 did), not change the rule.
- The brain's view gets no band in F3 and the brain never reads it (no behaviour change; CPU use of bands is F21). The
  CPU's defence read uses the player's effective reach (R2.4); the brain's constructor takes those reach values as plain
  numbers, so ai-opponent.md AC9's reflection check still passes.

### R5. Order inside one bout tick
1. The player ticks (his effective reach decides his Contact).
2. The one range query gives `Gap`; **the band is updated (R1).**
3. The brain decides (its defence read uses the player's effective reach); the CPU ticks (its effective reach decides its
   Contact).
4. Outcomes, `costs.blockedHit` (F1), health and points (F2) as today.
5. Stamina settles: regen with the guard multiplier and **the Outside rest multiplier (R3)**, then the condition (F1 R3, R4).
After the bout ends (F2 R7) the band, like everything else, stops changing.

### R6. What the player sees (and does not)
- **Sees:** stamina bars refill faster while both boxers are well apart (gap above `midMaxM`, Outside) and his boxer is not
  punching; with Ghost, punches land from a few centimetres farther than with Anvil; the CPU defends a Ghost jab thrown at
  the far edge of Ghost's reach.
- **Does not see in F3:** no band label, marker or HUD element, no camera change (the Pocket camera is F6), no new sound,
  no change to the CPU's distances or rhythm, no new key. The reach edge is about 3 cm, deliberately small (the client
  asked for small per-point stat effects, Q4): it is proven by the Core tests, and the playtest only checks that nothing
  looks wrong at the edge of reach.

## Acceptance criteria
Architecture AC numbers are reused (AC1, AC12, AC13) and split into sub-criteria; new ones are AC-F3-x. "Core" is an xUnit
test in tests/Core.Tests; "S" is the headless smoke scene; "P" is the playtest. Tests read expected numbers from the parsed
data files (never literals), so a legal tuning change keeps them green. Seeded bouts use `randomSeed`. Test rosters may
use any stats in 1..`statMax`.

**Data**
- AC1.1. (Core) **Given** the shipped fight-feel.json and player-moves.json, **when** the F3 parser reads the
  `rangeBands` block, **then** `pocketMaxM`, `midMaxM` and `hysteresisM` are read with their shipped values, **and** a
  copy with any key missing, of the wrong type, out of the range in the block's `_comment`, or breaking a cross rule
  (`pocketMaxM` + `hysteresisM` >= `midMaxM`; `midMaxM` below the largest base `reachM` x (1 + `reach.maxShare`)) throws an
  error whose message names the key (for example `rangeBands.midMaxM`).
- AC1.2. (Core) **Given** the shipped fight-feel.json and fighters.json, **when** the F3 parser reads the `reach` block,
  **then** `neutralStat`, `perStatPointShare` and `maxShare` are read with their shipped values, **and** a copy with any
  key missing, of the wrong type, or out of range (`neutralStat` not whole or outside 1..`statMax`; `perStatPointShare`
  outside 0 to 0.03; `maxShare` outside 0 to 0.08) throws naming the key (for example `reach.maxShare`). **Given** a copy of
  ai-opponent.json with `engageGapM` + `reengageMarginM` above `midMaxM`, **when** the bout's tunings are combined,
  **then** it throws naming `approach.engageGapM` (E3).

**Range band (T2)**
- AC12.1. (Core) **Given** P, M, h from the file and a scripted gap sequence starting from a new band at 3.0 m, **when** the
  gap takes, one per tick, the values 3.0, M+0.01, M, P+0.01, P, P-0.1, then P+0.01, P+h, P+h+0.01, M, M+h, M+h+0.01,
  M+0.01, M, **then** the band after each tick is Outside, Outside, Mid, Mid, Pocket, Pocket, Pocket, Pocket, Mid, Mid,
  Mid, Outside, Outside, Mid (the lag only when moving farther; at a boundary within 1e-9 the nearer band holds). **Given**
  the same sequence driven through a real bout with `rangeProbe`, **then** `Bout`'s band equals the sequence above on every
  tick and the probe is still called exactly once per tick.
- AC12.2. (Core) **Given** a gap that oscillates across P (separately across M) by +-(h / 2) every tick for 600 ticks after
  entering the nearer band, **then** the band never changes; **given** it oscillates by +-(h x 1.5), **then** it changes on
  the ticks the table of R1 says, and never more than once per tick. **Given** a new bout at each of the gaps
  `movement.minSeparationM`, P, M and 3.0, **then** its first band is the plain band of that gap.
- AC12.3. (Core) **Given** an ended bout (F2 R7), **when** 600 more ticks run with any input, **then** the band is unchanged
  from the end tick.

**Live reach (AC13)**
- AC13.1. (Core) **Given** reach stats 1 to `statMax` (test roster) and each of the six punch kinds, **then** each boxer's
  effective reach = base `reachM` x (1 + clamp((stat - `neutralStat`) x `perStatPointShare`, -`maxShare`, +`maxShare`))
  within 1e-12, for the player and for the CPU; **given** `perStatPointShare` 0, **then** every effective reach equals the
  base `reachM` exactly. **Given** the roster's Ghost and Anvil, **then** Ghost's multiplier is 1 + 2 x `perStatPointShare`
  (1.03 shipped) and Anvil's is 1.
- AC13.2. (Core) **Given** Ghost against Anvil (and Anvil against Ghost), Idle, at the gap g = (base jab `reachM` + Ghost's
  effective jab reach) / 2, **when** each boxer throws a Body jab (separately a Body cross at the cross's midpoint gap),
  **then** Ghost's punch is `PunchInReach` and reports Contact (Landed) on its first Active tick, and Anvil's is not in reach
  and reports no Contact, both when Ghost is the player and when Ghost is the CPU (`CpuInputOverride`). **Given** a gap at
  or below the base reach, **then** both boxers' root-gap results are the same as before F3 (live reach never shortens a
  boxer at or above the neutral stat). **Given** Ghost's Head jab at g, **then** `PunchInReach` is true and whether it
  lands equals the head-reach check asked with Ghost's effective reach (the test prints Ghost's head-reach limit on Anvil
  for jab and cross, before and after F3).
- AC13.3. (Core, E1 and E2) **Given** the shipped data, every CPU boxer against every player boxer of the roster and both
  CPU stances, **when** the CPU head-reach table is built with the CPU boxer's effective reach and a counting limit
  function, **then** the function is still called exactly once per CPU Head punch kind, each limit is at least
  `movement.minSeparationM` and at most that boxer's effective reach of that kind, and for every plan whose first punch is
  a Head punch the limit is at least `approach.engageGapM` (the test prints all limits); **and** for every roster boxer
  `engageGapM` is at most his effective reach of every plan's first punch; **and** ai-opponent.md AC31 to AC34 still pass.

**Outside rest regen (R3)**
- AC-F3-1. (Core) **Given** stamina below max, the regen delay over, and the band Outside, **when** a boxer stands Idle
  (separately walks, separately holds guard), **then** his regen that tick is `regenPerSecond` x `restRegenMult` / tickRate
  (x `guardRegenMult` too while GuardRaising or Guarding); **given** the same with the band Mid or Pocket, **then** it is
  F1's value (no rest multiplier); **given** the band Outside and the boxer in any phase of a punch at the end of the tick,
  **then** no rest multiplier; **given** a tick inside the regen delay, **then** no regen at all whatever the band. **Given**
  the band changes from Outside to Mid, **then** the multiplier stops on that same tick (the band of the tick, R5). The
  CPU follows the same rule. **Given** `restRegenMult` 1, **then** the stamina trace equals the same bout's without R3.

**AI defence read (R2.4)**
- AC-F3-2. (Core) **Given** Ghost as the player against a CPU eligible for a read (D1), **when** Ghost throws a jab at a
  gap above the base jab `reachM` and within his effective jab reach, **then** the brain draws its one number on tick S +
  `reactDelayFrames` as for any in-reach punch; **given** the same gap with Anvil as the player, **then** no draw and no
  defence (the punch cannot land); **given** a gap above the player's effective reach, **then** no draw (ai-opponent.md AC26
  unchanged otherwise).

**Safety and determinism**
- AC-F3-3. (Core) **Given** `reach.perStatPointShare` 0 and `stamina.restRegenMult` 1, **when** a seeded 3-minute scripted
  bout runs for each roster pairing, **then** every tick's positions, states, phases, outcomes, stamina, conditions,
  health, points, result and `AiRandom.Draws` equal the pre-F3 build's (the existing Bout, fighter, AI, stamina and health
  tests pass unchanged, apart from F1's AC33.3 Outside clause, R3). **Given** the shipped data and Anvil against Anvil with
  `restRegenMult` 1, **then** the same holds (Anvil is at the neutral reach stat).
- AC-F3-4. (Core) **Given** the same seed and the same player input, **when** two fresh bouts run to their end, **then** the
  band, effective reaches, stamina and every F2 value are equal on every tick; **and** the existing Core per-tick time budget
  test (`checks.coreBudgetMs`) still passes with F3 on.

**Look at the edge of reach**
- AC-F3-5. (S) **Given** the ring with Ghost against Anvil (and Anvil against Ghost), the AI on and a scripted punch per
  kind and target at the gap equal to the attacker's effective reach of that kind (and at that gap - 0.01), for the player's
  punches and, via `CpuInputOverride`, the CPU's jab and cross, **then** the existing glove-surface checks of `SmokeContact`
  (and of ai-opponent.md AC36 for the CPU) hold on every tick: on the contact tick a landing Body punch's glove is short of
  the surface by at most `contact.touchToleranceM` + 0.01 m and a landing Head punch's by at most `aim.maxShortfallM` +
  0.01 m (both in data/balance/hit-reaction.json), the glove never sinks in by more than `contact.penetrationToleranceM` +
  0.01 m, its arm stretch stays within `contact.maxArmStretch`, and a Head punch beyond the head-reach limit is the short
  miss of head-body-punches.md Design 4b; **and** every existing smoke check passes unchanged with Anvil against Anvil.
  Clarified 2026-12-24 to match the existing contact rules; this relaxes the G2 wording for Head punches.
- AC-F3-6. (P) The five playtest items below.

## Balance values
All tunable numbers live in data/balance/fight-feel.json, not in this spec or in code.
Pointer: data/balance/fight-feel.json → `rangeBands`: `pocketMaxM`, `midMaxM`, `hysteresisM`; `reach`: `neutralStat`,
`perStatPointShare`, `maxShare`; `stamina.restRegenMult` (existing, first used here). Read-only references:
data/balance/player-moves.json (`moves.<kind>.reachM`, `movement.minSeparationM`, `tickRate`), data/balance/fighters.json
(`stats.reach`, `statMax`), data/balance/ai-opponent.json (`approach.engageGapM`, `approach.reengageMarginM`,
`defence.reactDelayFrames`), fight-feel.json `stamina` (`regenPerSecond`, `regenDelayFrames`, `guardRegenMult`, `enabled`).
| Key | Shipped | Range (parser) | Why |
|---|---|---|---|
| `rangeBands.pocketMaxM` | 0.96 | above `minSeparationM` + 0.1; + `hysteresisM` below `midMaxM` | the base rear hook reach: hooks and uppercuts are thrown here |
| `rangeBands.midMaxM` | **1.33** (was 1.25) | 1.0 to 1.6; at least longest base `reachM` x (1 + `maxShare`) = 1.325 | Outside must mean no punch lands (T2), even with live reach |
| `rangeBands.hysteresisM` | 0.05 | 0.02 to 0.15 | about 1.5 ticks of one boxer walking (3.3 cm per tick); no flicker |
| `reach.neutralStat` | 5 | whole, 1 to `statMax` | Anvil's reach stat: Anvil is unchanged |
| `reach.perStatPointShare` | 0.015 | 0 to 0.03 | Ghost (7) +3 percent, the "about 3 percent" of the approved architecture |
| `reach.maxShare` | 0.06 | 0 to 0.08 | caps a stat-10 boxer at +6 percent (+7.5 cm on the cross) |
| `stamina.restRegenMult` | 1.8 (unchanged) | 1 to 4 (F1 parser) | Outside, not punching: 18 instead of 10 stamina per second |
Gap-fill done by this spec: the ranges, cross rules and ownership in the `rangeBands` and `reach` `_comment`s. One value
change: **`midMaxM` 1.25 to 1.33.** Why: with live reach Ghost's cross reaches 1.2875 m and a stat-10 boxer's 1.325 m, so at
1.25 a cross could land while the band says Outside, which breaks T2 ("nothing lands") and would give rest regen to a boxer
standing in his own punching range. 1.33 covers every legal stat. Effect on other blocks: none today (no other slice reads
the band yet); for F6 the Mid framing must keep both boxers in frame up to 1.33 + 0.05 m, still a short gap (camera
AC7 uses `midMaxM`, so it follows automatically). The CPU's Stalk zone (0.80 to 0.90 m) is inside Pocket.
Where the band sits in a shipped bout (hand estimate): the bout starts Outside (gap 3.0); the CPU walks in to 0.80 (Pocket)
and stalks there; after each plan it backs off about 0.67 m (to about 1.47 m, Outside for a few ticks); a player who walks
back at the same time opens the gap faster. So Outside is where the bout starts and where a boxer goes to reset; the CPU
always closes again (no CPU band tactics before F21).
Rest regen in numbers: Idle Outside 18 per second instead of 10; guarding Outside 9 instead of 5; the 0.5 s regen delay
after the last cost is unchanged. After that delay, TIRED back to FRESH (35 to 40 percent, 5 points) takes about 0.3 s
Outside instead of 0.5 s, and empty to full about 5.6 s Outside instead of 10 s (neutral stamina stat).
Developer notes (no client answer needed): update the fighters.json `_comment` (reach is now live) and the fight-feel.json
top-level `_comment` (the `rangeBands` and `reach` blocks are read from F3), as F1 and F2 did; the brain receives the
player's effective reach values as numbers at construction (no fighter reference, AC9).

## Boxing notes
Lasting notes: docs/boxing/defence-and-distance.md, docs/boxing/bout-structure.md. Claim 8 of the architecture covers this
slice (reach association only; style labels are design intent).
- Heavyweight world-title champions (1889 to 2019; 83 champions against 154 challengers, figures from media archives)
  averaged about 3.6 cm more reach than the challengers as a group [S26][S30]. This is a group-mean association in one
  weight class, not proof that reach wins and not a rule for any single boxer; the abstract gives no mean reach and does not
  say how reach was measured, so the game claims no percentage and no conversion from arm span to punch reach. Ghost's edge
  (about 2.5 to 3.75 cm, by punch) is set to be of the same size in centimetres, not calibrated to the study; no game text
  says reach wins fights.
- Stepping back just out of the opponent's reach, letting the punch fall short and coming back in is a taught defence
  [S2][S3][S19]; the jab is taught to find and keep the range [S3][S19][S2]; elite amateur bouts show long-range straight
  punching and short-range hooking as distinct ways of working [S18]. That is the whole sourced basis: distance matters for
  defence and for choosing punches. These sources give no distances in metres, no named bands and nothing about recovering
  stamina by moving away.
GAMEPLAY ABSTRACTION: the gap is sorted into three named bands (Pocket, Mid, Outside) with fixed metre thresholds (set from
the game's own punch reaches) and a hysteresis lag instead of the continuous distance real boxers manage [S2][S3][S19][S18]
— readable states for the camera and later rules; the names are internal labels, not shown in F3 and not claimed as boxing terms.
GAMEPLAY ABSTRACTION: a boxer out of range who is not punching recovers stamina `restRegenMult` times faster instead of a
sourced recovery rule (no allowed source gives one; [S23][S24][S25] cover fatigue effects only) — a readable game reason to
step out instead of standing in front of the opponent (T7); it is not offered as a fact about boxing.
GAMEPLAY ABSTRACTION: the reach stat scales every punch's reach by a small fixed share per point instead of a boxer's measured
arm span [S26][S30]; the edge is set to the same size in centimetres as the champions' group-average edge but is a tuning
value, and the study's reach is a body measurement, not a punching distance — makes the roster stat count (client Q4) without
deciding fights.
GAMEPLAY ABSTRACTION: the visual arm length (`look.armLengthScale`) and the rule reach are separate values instead of one
body — the look gives Ghost arms about 28 percent longer than Anvil's (1.15 vs 0.9) while the rule edge is about 3 percent
instead of one body; the look stays as approved, the rule stays small and testable.
GAMEPLAY ABSTRACTION: the band is the same for both boxers (one root gap) instead of each boxer's own effective range — the
longer-armed boxer's edge lives in his reach, not in the band.

### Boxing claims for review (boxing-consultant)
REVIEWED 2026-12-21 (work/53/boxing-review.md; registry row S30 added). Verdicts: 1 CHANGE (wording only), applied above in
the Boxing notes bullet, the reach abstraction lines and the Q2 text; 2 OK (as limited: the sources support step-back
defence and the jab for range, not metres, bands or recovery by moving away); 3 ABSTRACTION (no real-boxing claim once the
Goal line and the abstraction line were reworded, applied above); 4 CHANGE, deferred: the roster style-label rewording is not part of F3 and is to be done
in the next task that touches data/balance/fighters.json, and no later than F12 (see Q3).
1. (Architecture claim 8) Live reach: "Ghost out-reaches Anvil by about 3 percent (3 to 4 cm), the same order as the reach
   edge of heavyweight champions over challengers, an association only [S26]". Check the wording and that nothing implies
   reach wins.
2. "Stepping just out of reach and returning is a taught defence; the jab finds and keeps the range" [S2][S3][S19]: already
   reviewed for the architecture; confirm it supports the Outside band as worded.
3. Faster stamina recovery Outside: labelled a GAMEPLAY ABSTRACTION with no source; confirm no real-boxing claim is implied.
4. Existing player-facing roster text (fighters.json Ghost "archetype": "Out-boxer", "wins from a distance"; Anvil
   "Slugger", "short arms") versus the architecture rule "style labels are not sourced and never appear in player-facing
   text": not changed by F3 (see Q3); advise whether it needs a source or a rewording.

## Out of scope
- Stopping jab and slip-step (F12); ropes, Pinned, pivot and R (F13); clinch and F (F14).
- Camera framing, the Pocket camera state, chase (F6, F7); exchange, hit-stop, shake, impact audio (F5, F9).
- Any band label, marker, debug text or HUD element (see Q1); any change to the stamina or health bars.
- CPU behaviour that reads the band or chooses a range, per-boxer AI styles, any change to `ai-opponent.json` values or to
  the brain's states and rolls (F21).
- Fury decay Outside (F15), the pinned hysteresis (F13), body-damage effects (F11), issue #50 (tired guard raise and slip).
- Changing roster stats, the visual arm length, the Character Select text, or the speed and defense stats (display-only).
- Any new key, settings or difficulty; any external asset.

## Playtest checklist
Five things the client checks by hand at G3.
1. Pick Anvil against Anvil and play a short round as usual: the CPU walks in to the same distance, attacks with the same rhythm, and jabs land and miss at the same distances as before this change; nothing new appears on the screen.
2. Tap J quickly until your word says TIRED, then hold A to back well away from the CPU (more than an arm's length plus a step) and stop punching: your stamina bar refills clearly faster than when you stand still right in front of the CPU without punching.
3. While backed far away, hold guard (S): the bar still refills, more slowly than with your hands down but faster than guarding up close; as soon as you throw a punch from far away, the faster refill stops.
4. Pick Ghost against Anvil, then Anvil against Ghost: at the very end of the range Ghost's punches still land a hair farther than Anvil's (a few centimetres, a deliberately small edge you may not see by eye), and every landing glove stops on the face or body, never sinking in or hovering short.
5. In both matchups the CPU still walks in to its usual distance and its jabs and one-twos still reach you; it never stands far away throwing at the air, and it still blocks or slips some of your jabs, including Ghost's longest ones.

## QUESTIONS
For the client (the Producer relays them at G2; each has a recommendation):
- Q1. Band indicator: F3 changes no visible element; the band only shows through faster stamina refill when far apart (and
  later through the Pocket camera of F6). Add a small on-screen word (POCKET / MID / OUTSIDE) for this playtest?
  Recommendation: **no**; it adds a fourth system (HUD) and is debug text, while the F6 camera is the real cue. If you want
  it, it can be a later one-line follow-up.
- Q2. Size of the reach edge: the approved "about 3 percent" is only about 3 to 4 cm, which you will not see by eye.
  Keep it (**recommended**: it matches the approved design and the source's order of size, in centimetres), or double it
  with one data value (`reach.perStatPointShare` 0.03, Ghost +6 percent, about 7 cm)?
  Boxing-consultant answer (2026-12-21): realism-neutral. The source is a group mean and says nothing about an individual's
  edge, so neither 3 nor 6 percent is refuted or supported; keeping about 3 percent keeps the "same size in centimetres"
  wording true. If doubled, the Boxing notes and abstraction wording must change to "about twice the group-average edge in
  [S26], a tuning value". Whether the edge is felt is a design call for the client.
- Q3. Roster text: Character Select shows Ghost as "Out-boxer ... wins from a distance" and Anvil as "Slugger ... short
  arms", but the approved architecture says style labels are not sourced and never appear in player-facing text. Leave it
  for now (**recommended**: not part of F3, the boxing-consultant advises first) or reword it in a small follow-up?
  Boxing-consultant answer (2026-12-21): reword soon, not blocking F3: in the next task that touches
  data/balance/fighters.json and no later than F12, because "wins from a distance" promises a win path the game says it will
  never claim. The archetype words may stay if the architecture rule is relaxed to "labels are fictional character flavour,
  never offered as sourced boxing classifications". Suggested text (for the designer to approve in that task): Ghost "Long,
  quick and slippery; likes to work at range."; Anvil "Heavy hands, stocky and durable; takes a punch to give one."
For the Producer (no client answer needed):
- Q4. Wiring `restRegenMult` (R3) is the simplest reading of T2 plus F1's "first used by slice F3"; the brief listed it as
  "confirm in spec". It is a few lines in the F1 stamina regen and gives the slice its only clearly visible effect. If the
  client prefers to keep F3 invisible, set `restRegenMult` aside (leave it reserved) and drop AC-F3-1 and playtest items 2
  and 3; nothing else changes.
- Q5. AI engage "uses the band" is read as the new setup check E3 (the CPU never stalks from Outside) plus the AC31 re-run
  with live reach. Alternative considered and not taken: a runtime brain guard "no attack roll while Outside", which can
  never fire with the shipped data (Stalk is at 0.80 to 0.90 m) and duplicates E3.
