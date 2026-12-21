# Spec: Health, wear, KO and points decision (slice F2)

Status: DRAFT   Issue: #51

Slice F2 of docs/specs/fight-feel-architecture.md (APPROVED at G2, 2026-12-17; Part 3 "Body work versus head hunting",
Part 4 "Damage layers", T8 (until F16 health 0 is a KO), T9 "Bout flow" and scoring, AC1, AC28, AC34, AC41). This is the
short slice spec the architecture asks for: it carves F2 out, adds nothing to the design and points back to the
architecture for everything it does not repeat. Where the two differ, this file wins for slice F2 only. It builds on
slice F1 (docs/specs/stamina-condition.md, merged in PR #49). Tunables: the `health`, `scoring` and new `boutEnd` blocks of
`data/balance/fight-feel.json` (gap-filled for this slice, see Balance values).

## Goal
Give both boxers a health bar that landed punches drain (heavier hands hit harder, a better chin takes it better, a tired
boxer hits softer), end the fight with a KO when a bar is empty, and otherwise with a points decision when the round
clock runs out. This turns the sparring loop into the M1 "one complete round" with a winner (roadmap M1 "Decision").

## Player story
As a player, I want my landed punches to empty the CPU's health bar and its landed punches to empty mine, and the round
to end in a KO or a points decision that I can read on the screen, so that every exchange matters and the round has a
winner.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none new) | - | No new key and no input change (docs/kb/input-map.md is untouched). Health is changed only by the existing punch keys. |
| Back to the menu after the bout | Escape (ui_back) | Existing behaviour, unchanged. It is the only way out of the end screen in F2 (see Q3). |
While the bout is over, every fight key does nothing (R7).

## Scope of this slice
Built here (the three systems of the slicing table: Core health; Bout end + scoring; HUD/end text):
1. **Core health** per boxer: health and max health, damage from a Landed punch (kind, target, attacker power, defender
   chin, the F1 condition multiplier), wear on max health.
2. **Bout end and scoring:** a deterministic round clock in bout ticks, punch points per boxer, KO at health 0, a points
   decision at time-up, and a frozen bout after the end.
3. **HUD and end text:** one health bar per boxer above the F1 stamina bar, a round clock, and the end-of-bout text.

These are **later slices, not built here**: counters and `counter.damageMult`/`scoring.counterBonus` (F4); hit-stop,
shake and impact audio (F5, F9); damage visuals such as wobble, heartbeat or a fall (F8); several rounds, per-round cards,
corner and health recovery (F10, F17); body-damage effects (F11); knockdown, count and get-up (F16); eye swelling (F19);
composure and the heart (F20); CPU tactics that read health (F21). Open issue #50 (tired guard raise and slip) is separate.

## Rules

### R1. Health and start
- Each boxer has `health` and `maxHealth`. A new bout (New Game, ring reload) starts both at `health.max` (the same for
  every boxer; GAMEPLAY ABSTRACTION below), and no punch points.
- `share` = health / `health.max` (the base max, not the worn max). Health is a real number, never rounded, never below
  0 and never above maxHealth.

### R2. Damage of a Landed punch
On the contact tick of a punch whose outcome is **Landed** (Defence rules, docs/specs/ai-opponent.md Part H), the
defender's health falls by:

damage = `headDamage[kind]` x powerFactor x chinFactor x conditionMult x counterMult x targetMult

| Term | Value |
|---|---|
| `headDamage[kind]` | `jab` for the jab, `cross` for the cross, `hook` for the lead and the rear hook, `uppercut` for the lead and the rear uppercut |
| powerFactor | 1 + (attacker's power stat - `neutralStat`) x `powerPerPoint` |
| chinFactor | 1 - (defender's chin stat - `neutralStat`) x `chinPerPoint` |
| conditionMult | the damage multiplier the punch latched when it started (F1 R5: 1 Fresh, `stamina.tiredDamageMult`, `stamina.exhaustedDamageMult`); 1 when `stamina.enabled` is false |
| counterMult | 1 in F2 (slice F4 makes it `counter.damageMult` for a Counter) |
| targetMult | 1 for a Head punch, `bodyHealthShare` for a Body punch |

- Stats come from each boxer's own entry in data/balance/fighters.json (the player's and the opponent's picks; the same
  boxer twice is allowed; no picks means the first roster entry for both, as today).
- **No damage** for Blocked, Slipped, out-of-reach misses and short head misses (no Contact). A punch deals damage at most
  once, on its contact tick. Being hit changes no fighter state, timing, input or stamina (no stun in F2; reactions are the
  existing animation only).
- Both boxers use the same formula (the CPU is the second fighter under the same rules).

### R3. Wear (minimal in F2)
- Every health loss L also lowers maxHealth by `wearShare` x L, but maxHealth never goes below
  (1 - `wearMaxLossShare`) x `health.max`. `wearShare` 0 means maxHealth never changes.
- **What wear does in F2: nothing the player can see.** Nothing heals health in a single round, so the worn max only
  matters once health can be restored (the corner, F10/F17; the heart, F20), which heal only up to maxHealth. F2 builds
  the Core bookkeeping (AC28) so those slices plug in; it does not show the worn max on the HUD (deferred to F10).

### R4. Round clock
- With health enabled and a bout running (AI on), the round lasts `boutEnd.roundSeconds` x `tickRate` bout ticks
  (player-moves.json `tickRate`, 60), counted by `Bout.Tick`, not by render frames, so a bout is deterministic. Remaining
  seconds = (round ticks - ticks elapsed) / tickRate. This value replaces the constant `Main.RoundSeconds` (180 today).
- The clock does not run after the bout ends. (No hit-stop pause before F5, no knockdown pause before F16.)
- With health disabled, or with the AI switched off (no bout), the clock keeps its pre-F2 behaviour, is not shown and
  ends nothing.

### R5. Order inside one bout tick
1. Both fighters tick and the outcomes are decided (as today); `stamina.costs.blockedHit` is paid (F1).
2. Damage of each Landed punch is applied (R2, R3) and its punch points are added (R6) — both boxers' strikes of this
   tick, so neither strike can "cancel" the other by landing first.
3. KO check (R7).
4. Stamina regen and the condition update (F1 R3, R4).
5. The clock advances one tick; if it reaches 0 and no KO happened this tick, the decision (R8).

### R6. Punch points
Each Landed punch adds to its thrower's punch points: `bodyWeight` if its target is Body (any kind); otherwise
`jabWeight` for a jab and `powerWeight` for a cross, hook or uppercut (+ `counterBonus` for a Counter, from F4 only).
Blocked, Slipped and missed punches add nothing. Damage, stats and the stamina condition never change the points.

### R7. KO and the end of the bout
- A boxer whose health reaches 0 (at or below 1e-9, then set to exactly 0) in step 3 is **KO**. The bout ends on that
  tick with the other boxer the winner, method KO.
- Both boxers at 0 on the same tick: **double KO, a draw**.
- A KO on the last tick of the round beats the decision (the KO check comes first, R5).
- After the end: `Bout.Tick` changes nothing (positions, states, phases, health, stamina, points, clock and the AI's
  random draws stay exactly as they were on the end tick, whatever the input). The presentation may finish the reactions
  and idle bounce already running, but no punch starts, no boxer walks. No fall or knockdown pose (F16, F8; see Q2).
- The result (winner: player, CPU or none; method: KO, decision or double KO; the two round points and the two punch
  point totals; the end tick) is readable from the bout for the HUD and the tests. The CPU brain gets no health input
  (its view type has no health field), so it decides exactly as before until the end.

### R8. Points decision at time-up (one round)
- At time-up the one round is scored: the boxer with more punch points gets `winnerPoints`, the other `loserPoints`;
  if the totals differ by `evenMargin` or less (0 shipped, so only exactly equal totals) both get `winnerPoints`.
- With one round, the bout total is that round: higher = winner on points; equal = draw. No knockdown deduction can
  occur in F2 (`knockdownDeduct` and `roundFloorPoints` are parsed and validated only).

### R9. HUD
- **Health bars:** one per boxer, a dark back with a fill whose width is `share` of the bar, the player's top-left and the
  CPU's top-right, each directly **above** that boxer's F1 stamina bar and its YOU/CPU tag and condition word, the same
  width, at least as tall, wholly inside the outer thirds of the window width, overlapping nothing else. One plain solid
  colour for the fill, clearly different from all three stamina colours (no art decision; M2 restyles). No number, no
  marks, no worn-max segment, no animation.
- **Round clock:** remaining time as `M:SS` (seconds rounded **up**, so it shows 3:00 at the start and 0:00 only at
  time-up) at the top of the middle third, its text not overlapping the Contact, Combo and Hit-by-CPU text (the developer
  may move those labels down by up to the clock's height).
- **End text**, centred on the screen from the end tick until the scene is left, one line each:
  | Result | Line 1 | Line 2 | Line 3 |
  |---|---|---|---|
  | Player KOs CPU | `KO - YOU WIN` | `Round time M:SS` (time elapsed) | `Esc: menu` |
  | CPU KOs player | `KO - CPU WINS` | `Round time M:SS` | `Esc: menu` |
  | Double KO | `DOUBLE KO - DRAW` | `Round time M:SS` | `Esc: menu` |
  | Decision | `YOU WIN ON POINTS`, `CPU WINS ON POINTS` or `DRAW` | `<winner's> - <loser's>` round points (`10-9`, or `10-10`), then `   Punch points: YOU <n> - CPU <m>` | `Esc: menu` |
  Punch points are shown as whole numbers when every weight is whole (shipped), otherwise with one decimal.
- Read-only: the HUD reads the bout after the tick and writes nothing back. `health.enabled` false, or no bout (AI off),
  hides the health bars, the clock and the end text. New Game shows both bars full and the clock at the full round.

## Acceptance criteria
Architecture AC numbers are reused (AC1, AC28, AC34, AC41) and split into sub-criteria; new ones are AC-F2-x. "Core" is an
xUnit test in tests/Core.Tests; "S" is the headless smoke scene; "P" is the playtest. Tests read expected numbers from the
parsed data files (never literals), so a legal tuning change keeps them green. Seeded bouts use `randomSeed`. Tests may set
health with a test hook (like F1's `Stamina.Set`).

**Data**
- AC1. (Core) **Given** the shipped fight-feel.json, **when** the F2 parser reads the `health`, `scoring` and `boutEnd`
  blocks, **then** every key (including `health.enabled`, all four `headDamage` keys and every `scoring` key) is read with
  its shipped value, **and** a copy with any key missing, of the wrong type, out of the range in its block's `_comment`,
  or breaking a cross rule (a power or chin factor outside 0.5 to 1.5 for a stat in 1..statMax; `loserPoints` >=
  `winnerPoints`; `roundFloorPoints` > `loserPoints`; all three weights 0; `roundSeconds` x tickRate not whole) throws an
  error whose message names the key (for example `health.headDamage.hook`).

**Damage and wear**
- AC28.1. (Core) **Given** an attacker with power p and a defender with chin c (test roster, p and c each 1, neutral and
  `statMax`), **when** each of the six punch kinds Lands to the Head having started Fresh, Tired and Exhausted, **then** the
  defender's health falls on the contact tick by exactly headDamage[mapped kind] x powerFactor x chinFactor x
  conditionMult (within 1e-9), and on no other tick because of that punch.
- AC28.2. (Core) **Given** the same punches with target Body, **then** the loss is the AC28.1 value x `bodyHealthShare`.
  **Given** the outcome Blocked or Slipped, an out-of-reach miss or a short head miss, **then** neither boxer's health
  changes. **Given** `stamina.enabled` false, **then** conditionMult is 1.
- AC28.3. (Core) **Given** a run of losses L1, L2, …, **then** after each one maxHealth = max((1 - `wearMaxLossShare`) x
  `health.max`, `health.max` - `wearShare` x (L1 + … + Ln)) within 1e-9, health is never above maxHealth or below 0, and
  nothing in F2 raises health. **Given** `wearShare` 0, **then** maxHealth equals `health.max` on every tick.
- AC28.4. (Core) **Given** a punch Landed on a boxer, **then** the struck boxer's state, phase, position, input handling,
  stamina and condition on every tick are the same as in the same scripted bout with `health.enabled` false, up to the
  bout's end tick (health adds no stun and no stamina effect).

**Stats live (Q4)**
- AC34. (Core) **Given** power p and chin c from 1 to `statMax`, **then** powerFactor = 1 + (p - `neutralStat`) x
  `powerPerPoint` and chinFactor = 1 - (c - `neutralStat`) x `chinPerPoint`. **Given** both boxers with the same stats and
  the CPU driven by `CpuInputOverride` with the player's script mirrored, **then** both health traces are equal tick for
  tick. **Given** the roster's Anvil and Ghost, **then** Anvil's Landed Fresh head cross on Ghost takes more health than
  Ghost's on Anvil, by exactly the ratio of their factor products. Speed, defense and reach are not read by F2.

**KO and bout end**
- AC-F2-1. (Core) **Given** the CPU's health above 0, **when** a Landed player punch takes it to 0 or below, **then** on
  that tick the CPU's health is exactly 0 and the bout's result is: winner player, method KO, end tick that tick; and the
  same for the player KO'd by the CPU (winner CPU). **Given** both reach 0 on the same tick, **then** the result is a
  double KO with no winner. **Given** a KO on the last tick of the round, **then** the result is the KO, not a decision.
- AC-F2-2. (Core) **Given** an ended bout, **when** 600 more ticks run with any input (every key pressed, a scripted CPU
  override, the brain on), **then** positions, states, phases, health, maxHealth, stamina, conditions, punch points, the
  clock, the result and `AiRandom.Draws` are unchanged from the end tick.

**Points decision (AC41, single round)**
- AC41.1. (Core) **Given** a scripted bout, **then** each boxer's punch points equal the sum over his Landed punches of
  `bodyWeight` (Body target), `jabWeight` (Head jab) or `powerWeight` (Head cross, hook, uppercut), and Blocked, Slipped
  and missed punches add 0; damage, stats and condition change no points.
- AC41.2. (Core) **Given** no KO, **when** the clock reaches 0, **then** the round is scored on that tick: equal punch
  points (within `evenMargin`, 0 shipped) give `winnerPoints`-`winnerPoints` and a draw; totals differing by 1 or more give
  `winnerPoints`-`loserPoints` and a points win for the higher total, for the player and for the CPU; the bout is then
  over (AC-F2-2 applies). `knockdownDeduct` is never applied in F2.
- AC-F2-3. (Core) **Given** `boutEnd.roundSeconds` R, **then** the time-up decision happens on bout tick R x tickRate
  exactly (not one before, not one after), the remaining seconds before it are (R x tickRate - ticks) / tickRate, and the
  clock text is `M:SS` of those seconds rounded up (3:00 on tick 0 for R 180, 0:01 on the tick before time-up, 0:00 at
  time-up). The clock does not change after the end.

**Safety and feel**
- AC-F2-4. (Core) **Given** `health.enabled` false, **when** a seeded 3-minute scripted bout runs, **then** every tick's
  positions, states, phases, outcomes and stamina equal the pre-F2 build's (the existing Bout, fighter, AI and stamina
  tests pass unchanged), no health or result is reported and the bout never ends. **Given** the same seed and input,
  **when** two fresh bouts run to their end, **then** health, points and the result are equal on every tick, and the
  existing Core per-tick time budget test still passes with health on.
- AC-F2-5. (Core, forgiving) **Given** the shipped data, Anvil against Anvil, 10 seeds against the shipped CPU, **then**:
  (a) a player who presses nothing is KO'd in every seed, never before 40 s; (b) a player who holds guard the whole round
  and never punches is never KO'd; (c) a fundamentals script (holds guard, and presses the jab whenever the gap is within
  jab reach and the CPU is not in a punch of its own) wins (KO or points) in at least 8 of 10 seeds. (A
  tuning-tolerant band, not a rule: if no legal tuning of `headDamage` within its ranges meets it, report to the designer
  instead of changing the rules.)

**HUD**
- AC-F2-6. (S) **Given** the ring scene (AI on, health enabled), **then** a YOU health bar and a CPU health bar exist, each
  wholly inside the outer thirds at 16:9 and 4:3, each above its stamina bar and its tag/word line with no overlap of any
  two HUD rects, the YOU one left of the CPU one; the clock text reads `3:00` on the first frame and sits in the middle
  third without overlapping the Contact, Combo or Hit-by-CPU text. **When** a scripted fight lands punches, **then** each
  fill's width equals share x bar width (+-1 px) on every sampled frame. **When** the test hook ends a bout by each result
  (player KO, CPU KO, double KO, player points win, CPU points win, draw), **then** the end text lines equal the R9 table
  for that result. **Given** `health.enabled` false, **then** the bars, clock and end text are hidden. **Given** New Game
  after an ended bout, **then** both bars are full, the clock reads `3:00`, no end text shows and the fight keys work.
- AC-F2-7. (P) The five playtest items below.

## Balance values
All tunable numbers live in data/balance/fight-feel.json, not in this spec or in code.
Pointer: data/balance/fight-feel.json → `health`: `enabled`, `max`, `neutralStat`, `headDamage` (`jab`, `cross`, `hook`,
`uppercut`), `powerPerPoint`, `chinPerPoint`, `bodyHealthShare`, `wearShare`, `wearMaxLossShare`; `scoring`: `jabWeight`,
`powerWeight`, `bodyWeight`, `counterBonus` (F4), `evenMargin`, `winnerPoints`, `loserPoints`, `knockdownDeduct` and
`roundFloorPoints` (F10/F16; parsed only); `boutEnd`: `roundSeconds`. Read-only references: data/balance/fighters.json
(`stats.power`, `stats.chin`, `statMax`), data/balance/player-moves.json (`tickRate`), fight-feel.json `stamina`
(`tiredDamageMult`, `exhaustedDamageMult`, `enabled`).
Gap-fill done by this spec: `health.enabled`; the ranges, cross rules and key mapping in the `health` and `scoring`
`_comment`s; the new `boutEnd` block (`roundSeconds` 180, replacing `Main.RoundSeconds`); the fighters.json `_comment`
(power and chin are now live). One value change: `headDamage` 3/6/7/7 to **2/4/5/5**.
Why (hand estimate, QA confirms with AC-F2-5): the shipped CPU throws about one plan every 2.2 s (cooldown, think rolls,
the 18-tick tell, the plan), about 1.35 punches a plan, mostly jabs and One-Twos. Against a player who does nothing, the
draft values take about 5.3 health per plan, so a KO in about 40 s; 2/4/5/5 takes about 3.5, so about 60 s. A held guard
blocks every head punch, so only the CPU's body jabs (15 percent of plans) get through and a guarding player is never
KO'd in 3 minutes. A player who lands a One-Two every couple of seconds can still KO the CPU well inside the round.
Stat effect at the shipped values (factor product = powerFactor x chinFactor):
| Attacker → defender | powerFactor | chinFactor | Product | Fresh jab / cross / hook (head) |
|---|---|---|---|---|
| Anvil (power 9) → Ghost (chin 3) | 1.24 | 1.10 | 1.364 | 2.7 / 5.5 / 6.8 |
| Ghost (power 4) → Anvil (chin 8) | 0.94 | 0.85 | 0.799 | 1.6 / 3.2 / 4.0 |
| Anvil → Anvil | 1.24 | 0.85 | 1.054 | 2.1 / 4.2 / 5.3 |
| Ghost → Ghost | 0.94 | 1.10 | 1.034 | 2.1 / 4.1 / 5.2 |
Tired x0.85, Exhausted x0.65; a body punch x0.4. Wear: at most 100 health can be lost in one round, so maxHealth falls by
at most 15 (the 25 cap is not reached in F2).

## Boxing notes
Lasting notes: docs/boxing/bout-structure.md (scoring, knockdowns, fatigue). Every real-boxing claim below is for
boxing-consultant checked (Q10 of the architecture marks F2 for a realism review; reviewed 2026-12-21, all wording below
is the consultant's).
- Rounds in the ABC unified rules (professional rules) last 3 minutes [S21]; the M1 single round of 180 s matches that length.
- Bouts are scored with the ten-point must system [S21]; a 10-9 card covers a round that goes from close to clearly
  one-sided, 10-8 is for an extremely one-sided round or a knockdown, and a 10-10 round is very rare [S22].
- Blocked or deflected punches are not counted when scoring [S15][S27]; a scoring blow must connect cleanly on the target
  area with the knuckle part of the glove [S20]. No allowed source names a slipped punch, but it never reaches the target, so
  it cannot meet that clean-contact test; the game gives it no points and no damage.
- Laboratory leg fatigue lowered punch force by about 4 percent overall and by about 7 to 8 percent for the cross and lead
  hook [S24], and lowered force for every punch type in another study [S23]. Neither study used a real bout or measured hand
  speed.
- A KO on the last tick beats the decision: a knocked-down boxer cannot be saved by the bell [S21][S22].
- Winners landed a higher share of their punches; volume did not separate winners from losers [S25].

GAMEPLAY ABSTRACTION: one health bar per boxer that landed punches drain, and a KO the moment it is empty, instead of a
count, a referee or doctor stoppage or a boxer unable to defend himself [S21][S22] — one readable bar, no referee figure;
the knockdown and count come in F16.
GAMEPLAY ABSTRACTION: damage = a fixed amount per punch kind scaled by a power stat and a chin stat instead of any measured
force-to-injury relation (no allowed source gives one; [S12] measures head accelerations, not a damage scale) — readable,
testable roster differences (client Q4).
GAMEPLAY ABSTRACTION: body punches take `bodyHealthShare` of the head damage from health instead of any measured effect —
the body is a long-term target in the game (F11), not a fast way to the KO.
GAMEPLAY ABSTRACTION: wear lowers max health by a small capped share of each loss instead of the unmeasured loss of a
boxer's resilience (no allowed source gives accumulating wear) — gives later rounds an arc; invisible in F2.
GAMEPLAY ABSTRACTION: Tired and Exhausted damage x`tiredDamageMult` and x`exhaustedDamageMult` (x0.85 and x0.65 shipped)
instead of a measured force loss of about 4 to 8 percent [S23][S24] — the player must feel stamina.
GAMEPLAY ABSTRACTION: one scorer adds fixed points per landed punch (a cross, hook or uppercut counts double a jab or a body
punch) instead of three judges who credit direct clean punches without a per-type value and also weigh the effect of the
blows [S21][S15][S27][S20] — readable and testable; the weights are game values, not a rule.
GAMEPLAY ABSTRACTION: "chin" is a roster stat that scales the damage a boxer takes from each landed punch instead of any
measured trait of a boxer's ability to absorb a punch (no allowed source gives one; [S12] measures dummy head
accelerations only) — readable, testable roster differences. HUD and roster text show "Chin" as a label with a number only,
with no wording such as "jaw strength" or a real-boxing explanation.
GAMEPLAY ABSTRACTION: a Blocked punch deals no health damage instead of any force transmitted through a guard (no allowed
source measures it) — readable defence; the blocked-hit stamina cost (F1) is the price of blocking [S15][S27].
GAMEPLAY ABSTRACTION: a landed punch changes no fighter state in F2 instead of the measured head acceleration of a struck
boxer [S12][S13] — keeps the F2 slice small; stagger and wobble come with F5 and F8.
GAMEPLAY ABSTRACTION: an M1 bout is one round decided on that round's card instead of a multi-round bout [S21] — short
sessions; F10 brings 3 rounds.
GAMEPLAY ABSTRACTION: both boxers at 0 health on the same tick is an instant draw ("double KO") instead of a count that runs
while either boxer is down and ends in a technical draw only if both stay down to ten, with a boxer who rises first winning
[S28][S29] (US state rules, not the national ABC rules; the ABC Unified Rules text does not cover the case [S21]) — no
count or referee in F2 (F16 adds the knockdown count).
GAMEPLAY ABSTRACTION: every boxer has the same `health.max`; only power and chin differ — keeps the roster stats the only
difference (symmetry).

### Boxing review result (2026-12-21)
All seven claims were checked and have an allowed source or a GAMEPLAY ABSTRACTION line above (new registry entries S27 to
S29 in docs/boxing/sources.md). Caveat: the newer ABC Unified Rules PDF and the World Boxing PDFs could not be read, so
"current edition" is not confirmed; nothing here depends on a rule known to have changed. S28 and S29 are US state rules.

## Out of scope
- Several rounds, per-round cards, corner and any health recovery (F10, F17); the worn max shown on the HUD (F10).
- Knockdown, count, get-up, the mercy rule, a fall or KO pose (F16, F8); any referee figure or stoppage.
- Counters, `counter.damageMult`, `scoring.counterBonus`, whiff penalties (F4).
- Body-damage effects on stamina, regen, walk speed or guard (F11); eye swelling (F19); composure and heart (F20).
- Damage visuals and sound: wobble, heartbeat, hit-stop, shake, crowd, bell (F5, F8, F9); bar styling, fonts, numbers on
  the bars, `sensory.hudMode` (M2).
- Live score display, judges' cards, a scorecard screen, a rematch key (Q3), saving results.
- CPU behaviour that reads health or the clock (F21); any change to the brain.
- Changing roster stats; speed, defense and reach stats (reach is F3).
- Any new key, settings or difficulty; any external asset (bars are rectangles, texts are labels).

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a fight: above each stamina bar there is a full health bar (YOU top-left, CPU top-right), and a clock at the top centre counts down from 3:00.
2. Land jabs, then crosses and hooks on the CPU: its health bar shrinks a little with each jab and more with each power punch; a punch it blocks or slips does not move the bar. Pick Anvil against Ghost, then Ghost against Anvil: Anvil's punches take clearly bigger bites.
3. Stand still with your hands down and let the CPU hit you: your bar shrinks; then hold guard (S) for a while and it barely moves (only body jabs get through). After mashing until you are EXHAUSTED, your punches take visibly smaller bites than when FRESH.
4. Empty the CPU's bar: the fight stops at once, nobody moves any more, and the screen shows "KO - YOU WIN" with the round time; Escape returns to the menu, and New Game starts with both bars full and the clock at 3:00.
5. Play a round to the end without a KO (or just guard): at 0:00 the fight stops and the screen shows "YOU WIN ON POINTS", "CPU WINS ON POINTS" or "DRAW" with a 10-9 or 10-10 card and both boxers' punch points, and the side that landed more clean punches is the winner.

## QUESTIONS
For the client (the Producer relays them at G2; each has a recommendation):
- Q1. Round length for the M1 single round: **180 s** (the roadmap's "3-minute round timer", today's clock, the real round
  length) or 90 s (the length you chose for the 3-round bout of M3)? Recommendation: 180 s now; slice F10 switches to
  3 x 90 s. It is one data value (`boutEnd.roundSeconds`) either way.
- Q2. How the KO looks in F2: **the fight freezes and the big text appears** (no fall), or should the KO'd boxer also
  topple over with a simple code-made tilt? Recommendation: freeze and text only; the real fall and count belong to the
  knockdown slice F16 and the damage visuals of F8.
- Q3. After the bout ends, **Escape back to the menu only** (as today), or also a rematch key (Enter: a new bout with the
  same boxers)? Recommendation: Escape only in F2 to stay inside the slice size; a rematch key can be a small follow-up.
