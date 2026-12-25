# Spec: Stamina core and condition (slice F1)

Status: APPROVED   Issue: #48

Slice F1 of docs/specs/fight-feel-architecture.md (APPROVED at G2, 2026-12-17; Part 4 "T7 Condition", AC1, AC33, AC34, Q4).
This is the short slice spec that the architecture asks for: it carves F1 out, adds nothing to the design and points back
to the architecture for everything it does not repeat. Where the two differ, this file wins for slice F1 only. Tunables:
the `stamina` block of `data/balance/fight-feel.json` (gap-filled for this slice: `enabled` and the ranges, see Balance
values).

## Goal
Give every boxer a stamina meter that actions spend and rest refills, with a Fresh / Tired / Exhausted condition that
makes a spent boxer's punches start noticeably later, and show both meters on the HUD. Mashing now has a visible price and
patient play pays, which is pillar 1 ("manages stamina beats spams punches"); no punch is ever refused (forgiving).

## Player story
As a player, I want my punches, slips and blocks to spend stamina that comes back when I rest, and to see mine and the
CPU's on the screen, so that I learn to pace myself and to read when the CPU is spent, instead of throwing punches
non-stop.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none) | - | No new key and no input change (docs/kb/input-map.md is untouched). Stamina is spent by the existing fight keys and never blocks one. |

## Scope of this slice
Built here (the three systems of the slicing table: Core stamina; Bout/fighter costs; HUD bar):
1. **Core stamina** per boxer: max from the stamina stat (Q4), spend, regen with delay and guard multiplier, the
   Fresh / Tired / Exhausted condition with hysteresis, extra Startup frames and a carried damage multiplier.
2. **Bout and fighter hooks:** costs spent on the tick an action starts (and on a Blocked outcome), extra Startup for
   punches, both boxers (the CPU is a second fighter under the same rules).
3. **HUD:** one stamina bar and one condition word per boxer, made of plain primitives (no art decision, M2 restyles).

Only what exists today is touched. These are **later slices, not built here**: Pinned and its regen and guard multipliers
(F13), pivot and clinch costs and regen (F13, F14), the Outside-band rest regen (F3, `restRegenMult`), the whiff cost
`costs.whiffExtra` (F4), surge cost multiplier (F15), body-damage effects on max stamina and regen (F11), the heart
restore (F20), the corner restore (F10, F17). Health and the use of the damage multiplier are F2. Only the stamina
**stat** goes live in F1 (Q4); power and chin go live in F2, reach in F3; speed and defense stay display-only.

## Rules

### R1. Max stamina and start
Each boxer's `max` = `baseMax` x (1 + (stamina stat - `neutralStat`) x `perStatPointShare`), from his own entry in
data/balance/fighters.json (the player's pick and the opponent's pick, the same boxer twice is allowed; no picks means the
first roster entry for both, as today). A new bout (New Game, ring reload) starts both boxers at full stamina, Fresh, with
no regen delay pending. `share` = stamina / max, 0..1.

### R2. Costs, spent when the action starts
A cost is subtracted on the tick the action **starts** (the tick the fighter enters its Startup), never when the key is
pressed, never when a buffered press is dropped.
| Action | Data key | Notes |
|---|---|---|
| Jab, cross | `costs.jab`, `costs.cross` | also when the punch starts by cancelling a Recovery or from a slip's counter window or from guard |
| Lead hook, rear hook | `costs.hook` | one cost for both hooks |
| Lead uppercut, rear uppercut | `costs.uppercut` | one cost for both uppercuts |
| Slip left, slip right | `costs.slip` | spent at the slip's start, whether or not it later evades |
| A punch blocked by the boxer's held guard | `costs.blockedHit` | paid by the DEFENDER on the tick of the Blocked outcome (the contact tick), once per blocked punch |
- Not spent in F1 (no cost exists in the data, none is invented): raising or holding the guard, walking, being hit
  (Landed), being slipped past (Slipped). The guard's price is `guardRegenMult` (R3) plus `blockedHit`. `costs.whiffExtra`
  is parsed and validated here but first spent by slice F4.
- Stamina never goes below 0. If a cost is larger than what is left, stamina becomes 0 and the action still starts (R5).
- Every cost, even one that is clamped, restarts the regen delay (R3).

### R3. Regen
- A tick `t` regens only if `t` - (the last cost tick) >= `regenDelayFrames`. Before the first ever cost the delay is
  treated as over.
- Regen per tick = `regenPerSecond` x multiplier / tickRate (player-moves.json `tickRate`, 60). The multiplier is
  `guardRegenMult` while the boxer's state at the end of that tick is GuardRaising or Guarding, otherwise 1. Stamina never
  rises above `max`.
- Not built here: `restRegenMult` (Outside band, F3), the Pinned regen multiplier (F13) and the clincher multiplier
  (F14). F1 parses `restRegenMult` and gives it no effect.
- Order inside one tick: costs of that tick, then regen, then the condition update (R4).

### R4. Condition (T7) with hysteresis
`share` is compared after the costs and regen of the tick. The condition after tick t is the one used by every action
that starts on tick t+1.
| From | To | When |
|---|---|---|
| Fresh | Tired | share < `tiredShare` (and not already below `exhaustedShare`) |
| Fresh | Exhausted | share < `exhaustedShare` (a big drop in one tick) |
| Tired | Fresh | share >= `tiredShare` + `conditionHysteresis` |
| Tired | Exhausted | share < `exhaustedShare` |
| Exhausted | Tired | share >= `exhaustedShare` + `conditionHysteresis` and share < `tiredShare` + `conditionHysteresis` |
| Exhausted | Fresh | share >= `tiredShare` + `conditionHysteresis` (a big rise in one tick) |
Between the two thresholds of a pair the condition keeps whatever it was (that is the hysteresis, so it never flickers).
At a boundary the comparison is exact as written, within 1e-9.

### R5. What the condition does (and what it never does)
- **Punches may always be thrown.** No stamina value, not even 0, delays, drops or blocks a press. A press that is legal
  at full stamina is legal at 0 on the same tick.
- **Extra Startup:** a punch that starts while the boxer is Tired has `tiredStartupExtraFrames` more Startup ticks,
  Exhausted `exhaustedStartupExtraFrames` (Fresh: none). Active and Recovery are unchanged. It applies to every punch kind
  and to chained and flow punches (net Startup = base + extra - flow skip). It never applies to slips or guard (a spent
  boxer can still defend). The condition used is the one on the start tick, **before** that punch's own cost, and it is
  latched for that punch (a change of condition mid-punch changes nothing).
  The size is a feel choice (playtest fix 1, PR #49): the shipped values must be large enough that a player sees and
  feels the later punch, about +50 ms when Tired and +100 ms when Exhausted (3 and 6 ticks at 60 ticks per second), so a
  Fresh jab (5 ticks) becomes 8 and 11 ticks and the slowest punch (rear hook or rear uppercut, 8 ticks) 11 and 14 ticks.
  The press itself is never delayed: the punch starts on the press tick and only its Startup is longer.
  GAMEPLAY ABSTRACTION: a visibly longer wind-up when spent instead of any measured change of hand speed [S23][S24] — the
  player must feel stamina; it is a game penalty, not a boxing claim.
- **Damage multiplier, carried only:** each punch records the damage multiplier of the condition it started in
  (`tiredDamageMult`, `exhaustedDamageMult`, 1 for Fresh). F1 applies it to nothing (there is no damage until slice F2); it
  is read by F2.
- The condition changes no reach, no walk speed, no Active or Recovery length, no cancel list and no combo rule.
- The CPU brain does not read stamina in F1 (richer CPU use is F21): it decides exactly as today, and its punches obey
  R2 to R5 like the player's.

### R6. HUD
- Two bars, each a dark back rectangle with a fill rectangle whose width is `share` of the bar, plus a word: the player's
  in the top-left corner tagged YOU, the CPU's in the top-right corner tagged CPU. Both stay inside the outer thirds of
  the window width (the middle third is where Contact, Combo and Hit text appear) and leave room above or below for the
  health bar of F2.
- Two thin marks on each bar sit at `tiredShare` and `exhaustedShare` so the player can see the thresholds.
- The word beside the bar is FRESH, TIRED or EXHAUSTED, and the fill colour differs for Fresh against Tired and
  Exhausted (plain solid colours picked in code; the word is the main cue so the bar stays readable without colour).
- Read-only: the HUD reads the bout's stamina and condition after the tick and writes nothing back. `enabled` false hides
  both bars. No sound, no animation, no number text, no change to boxer visuals (sensory cues are F8).
- `sensory.hudMode`, `hudFlashSeconds` and every other `sensory.*` key are not read in F1 (bars are always shown).

## Acceptance criteria
Architecture AC numbers are reused (AC1, AC33, AC34); AC33 is split into sub-criteria. New ones are AC-F1-x. "Core" is an
xUnit test in tests/Core.Tests; "S" is the headless smoke scene; "P" is the playtest. Tests read expected numbers from the
parsed data file (never literals), so a tuning change of 20 percent keeps them green. dt is one tick; seeded bouts use
`randomSeed`.

**Data**
- AC1. (Core) **Given** the shipped fight-feel.json, **when** the stamina parser reads its block, **then** every key of the
  block (including `enabled` and all seven `costs` keys) is read with the shipped value, **and** a copy with any key missing,
  of the wrong type, out of the range listed in the block's `_comment`, or breaking a cross-key rule (exhaustedShare +
  conditionHysteresis > tiredShare, tiredShare + conditionHysteresis > 1, exhaustedStartupExtraFrames < tiredStartupExtraFrames,
  exhaustedDamageMult > tiredDamageMult, a stat in 1..statMax giving max below 0.5 x baseMax) throws an error whose message
  names the key (for example `stamina.costs.slip`).

**Costs, regen, condition**
- AC33.1. (Core) **Given** a full-stamina boxer, **when** he starts a jab, cross, lead hook, rear hook, lead uppercut, rear
  uppercut, slip left or slip right, **then** on that tick his stamina falls by exactly the mapped `costs` value
  (jab, cross, hook, uppercut, slip) and on no other tick because of that action. **Given** a press that waits in the input
  buffer, **then** the cost is paid on the tick it starts, not on the press tick; **given** a press that is dropped (lower
  same-tick priority, buffer expiry, chain cap), **then** nothing is paid. **Given** a punch or slip started by cancelling
  another action, **then** its own cost is paid on the cancel tick. Raising or holding the guard, walking and being
  Landed or Slipped cost nothing.
- AC33.2. (Core) **Given** the defender's guard Guarding when a head punch reaches him (outcome Blocked), **then** the
  defender pays `costs.blockedHit` on the contact tick, once; **given** outcomes Landed or Slipped, or GuardRaising, **then**
  he pays nothing for the outcome; **given** a blocked punch by the player and one by the CPU, **then** each boxer is
  charged only his own stamina.
- AC33.3. (Core) **Given** stamina below max and the last cost on tick c, **then** ticks c+1 to c+`regenDelayFrames`-1 add
  nothing, tick c+`regenDelayFrames` and every later tick add `regenPerSecond` / tickRate, a new cost on any tick restarts
  the delay, stamina never exceeds max, and in F1 a boxer at an Outside-band gap regens at the same rate as at any other
  gap; slice F3 wires `restRegenMult` for Outside (range-bands-reach.md R3), so from F3 on the equal rate holds only with
  `restRegenMult` 1.
- AC33.4. (Core) **Given** regen is running, **when** the boxer's state at the end of the tick is GuardRaising or
  Guarding, **then** that tick's regen is x `guardRegenMult`; in any other state (Idle, a punch, a slip) it is x 1.
- AC33.5. (Core) **Given** stamina 0 (set by test hook or by play), **when** any press that would start at full stamina is
  made on the same tick and state, **then** it starts on that same tick (same state, same Startup apart from the extra
  frames of R5), stamina stays exactly 0 after the cost, and no stamina value is ever below 0 or above max.
- AC33.6. (Core) **Given** neutral stats (max = baseMax), T = `tiredShare`, E = `exhaustedShare`, H = `conditionHysteresis`,
  and a stamina script that sets the share on successive ticks to 1, T-0.001, T+H-0.001, T+H, T+H-0.001, T-0.001,
  E-0.001, E+H-0.001, E+H, T+H-0.001, **then** the condition after each tick is Fresh, Tired, Tired, Fresh, Fresh, Tired,
  Exhausted, Exhausted, Tired, Tired. **Given** a single-tick drop from Fresh to a share below E, **then** the next
  condition is Exhausted (not Tired); **given** a single-tick rise from Exhausted to share 1, **then** it is Fresh.
- AC33.7. (Core) **Given** a boxer whose condition on the start tick is Fresh, Tired or Exhausted, **when** he starts each
  punch kind (from Idle, from guard, by cancel, as a flow punch), **then** its Startup lasts (base Startup - flow skip) ticks plus 0, `tiredStartupExtraFrames` or
  `exhaustedStartupExtraFrames`, its Active and Recovery lengths equal the move data, its first Active tick (and
  so the Contact tick and the combo name) is later by exactly the extra frames, and a slip started in the same condition has
  the unchanged Startup. **Given** the condition changes while a punch is in progress, **then** that punch keeps the Startup
  it started with. **Given** a punch whose own cost pushes the share below a threshold, **then** that punch is still timed
  with the condition from before its cost.
- AC33.8. (Core) **Given** a punch that started in Fresh, Tired or Exhausted, **then** the punch reports damage multiplier 1,
  `tiredDamageMult` or `exhaustedDamageMult` for its whole duration, and F1 changes no damage, outcome or reaction anywhere
  (there is none yet).

**Stat live (Q4)**
- AC34. (Core) **Given** a stamina stat s from 1 to `statMax`, **then** max = `baseMax` x (1 + (s - `neutralStat`) x
  `perStatPointShare`), and a new bout starts at max. **Given** both boxers at the neutral stat with the same scripted input,
  **then** both have the same max and the same stamina and condition trace tick for tick. **Given** the roster's Anvil and
  Ghost (same stamina stat today), **then** their max values are equal; **given** a test roster with stamina 3 and 8, **then**
  the 8 has the larger max and both regain the same amount per second. The power and chin parts of AC34 belong to slice F2 and speed and defense are not read.

**The CPU**
- AC-F1-1. (Core) **Given** the CPU driven by `CpuInputOverride` with the same input script as a player with the same stamina
  stat, **then** the CPU's stamina and condition trace equals the player's tick for tick. **Given** the shipped brain, **when**
  the CPU throws a plan, slips or holds its guard against a blocked punch, **then** it pays the same costs by the same
  rules (R2). **Given** a CPU in Exhausted, **when** the brain presses a punch, **then** the punch still starts on that tick
  and has the Exhausted extra Startup. **Given** the brain, **then** it takes no stamina input (its view type has no
  stamina field), so it decides exactly as before.

**Safety and feel**
- AC-F1-2. (Core) **Given** `stamina.enabled` false, **when** a seeded 3-minute scripted bout runs, **then** every tick's
  positions, states, phases and outcomes equal the pre-F1 build's (the existing Bout, player-fighter and AI tests pass
  unchanged, and the stamina snapshot reports no meter). **Given** `enabled` true and a script in which neither boxer ever
  starts an action and no punch reaches anyone, **then** stamina stays at max, the condition stays Fresh and the trace equals
  the disabled run.
- AC-F1-3. (Core) **Given** a punch started in Tired or Exhausted, **when** its pose amounts (PoseBlend and the footwork
  inputs) are read on every tick of the longer Startup, **then** none leaves the range it has for the same punch at normal
  Startup, and no amount changes between two ticks by more than the largest per-tick change of the same punch at normal
  Startup (the wind-up is spread over the longer Startup, no snap, no overshoot).
- AC-F1-4. (Core, pillar 1) **Given** a script that presses the jab on every tick for 20 s (a masher, with the shipped
  named-or-wait rules, no defence), **then** the player reaches Tired within 8 s and Exhausted within 12 s. **Given** a
  script of one jab every 90 ticks for 60 s, and a second script of a jab and a cross every 180 ticks for 60 s, **then**
  the boxer is back at full stamina before every press and never leaves Fresh. (The numbers are a
  tuning-tolerant band, not a rule; if a legal 20 percent tuning breaks the band, move the band, not the design.)
- AC-F1-5. (Core) **Given** the same seed and the same player input, **when** two fresh bouts run 10800 ticks, **then** the
  stamina and condition of both boxers are equal on every tick, and the existing Core per-tick time budget test still
  passes with stamina on.
- AC-F1-6. (S) **Given** the ring scene (AI on, `enabled` true), **then** a YOU bar and a CPU bar exist, the YOU one left of the
  CPU one, each wholly inside the outer thirds of the window width at 16:9 and at 4:3, the two marks sit at `tiredShare` and
  `exhaustedShare` of the bar width (+-1 px), and the bars do not overlap each other. **When** a scripted fight spends
  stamina, **then** each fill's width equals share x bar width (+-1 px) and each word equals the Core condition's name on
  every sampled frame. **Given** `enabled` false, **then** both bars are hidden. **Given** New Game after a fight, **then**
  both bars start full and FRESH.
- AC-F1-7. (P) The five playtest items below.

## Balance values
All tunable numbers live in data/balance/fight-feel.json, not in this spec or in code.
Pointer: data/balance/fight-feel.json → `stamina`: `enabled`, `baseMax`, `neutralStat`, `perStatPointShare`, `costs`
(`jab`, `cross`, `hook`, `uppercut`, `slip`, `blockedHit`, `whiffExtra`), `regenPerSecond`, `regenDelayFrames`,
`restRegenMult`, `guardRegenMult`, `tiredShare`, `exhaustedShare`, `conditionHysteresis`, `tiredStartupExtraFrames`,
`exhaustedStartupExtraFrames`, `tiredDamageMult`, `exhaustedDamageMult`. Read-only references:
data/balance/fighters.json (`stats.stamina`, `statMax`), data/balance/player-moves.json (`tickRate`, move frames, combo
flow skip).
Gap-fill done by this spec in the block (values and the labelled abstraction text untouched): the `enabled` switch and the
ranges and key mapping in `_comment`. The shipped numbers were checked against the intent (a masher tires in a few seconds,
a patient boxer never does) and need no change, except the two Startup values below.

Playtest fix 1 (client playtest of PR #49, issue #48): `tiredStartupExtraFrames` 1 to 3 and `exhaustedStartupExtraFrames` 2
to 6 (the parser's allowed ranges are unchanged: 0 to 4 and tired to 6). The old +17 ms and +33 ms were too small to notice.
Effect per punch at 60 ticks per second (1 tick = 16.7 ms), Fresh Startup / Tired / Exhausted:
| Punch | Startup in ticks | Startup in ms | Tired | Exhausted |
|---|---|---|---|---|
| Jab | 5 / 8 / 11 | 83 / 133 / 183 | +50 ms, +60% | +100 ms, +120% |
| Cross, lead hook, lead uppercut | 7 / 10 / 13 | 117 / 167 / 217 | +50 ms, +43% | +100 ms, +86% |
| Rear hook, rear uppercut (slowest) | 8 / 11 / 14 | 133 / 183 / 233 | +50 ms, +38% | +100 ms, +75% |
A flow punch still loses `flowSkipFrames` (1 tick) from its Startup. Active and Recovery do not change, so the whole jab
goes from 14 to 17 and 20 ticks and the whole rear hook from 24 to 27 and 30. Both values are data, the tests read them
from the file, and 6 is the parser's ceiling for `exhaustedStartupExtraFrames`.
Pillar-1 band check (AC-F1-4, hand estimate, QA confirms by running it): the masher's jab cycle grows from about 30 ticks
(Fresh) to about 36 (Tired) and 42 (Exhausted), so it spends stamina a little slower once spent, but it still reaches Tired
in about 4 s and Exhausted in about 6 s, inside the 8 s and 12 s limits. The two paced scripts stay Fresh, so their
Startup never grows and they are unaffected.

## Boxing notes
Reviewed in the architecture's claim 9; lasting note: docs/boxing/bout-structure.md. This slice adds no new claim.
- Lab fatigue (a rowing task [S23], a leg circuit [S24], not a bout) lowered punch force, by about 4 percent overall and 7 to 8
  percent for the cross and the lead hook [S24], and for every punch type in another study [S23]. Fist speed was not measured in
  either [S23][S24]; [S23] also reports a longer time to reach given force levels after fatigue, which is force build-up after a
  rowing task, not hand speed. So nothing in the game, the HUD text, the tips or the playtest wording says a tired boxer punches
  slower.
- In real elite amateur bouts, punch volume stayed about the same over three rounds while rated fatigue rose every round, and
  guard-drop time rose from round 1 to round 2 (the authors say this may be pacing) [S25]. That supports "a punch can always
  be thrown" and the later guard droop cue (F8).
GAMEPLAY ABSTRACTION: `tiredDamageMult` and `exhaustedDamageMult` (applied from F2) are exaggerated versions of the measured
force loss of a few percent [S23][S24] — the player must feel stamina.
GAMEPLAY ABSTRACTION: Tired and Exhausted add Startup frames, but no allowed source measured any fatigue effect on punch speed
[S23][S24] — a game-only penalty so a spent boxer is visibly slower to start; it is not a boxing claim.
GAMEPLAY ABSTRACTION: a stamina meter with fixed costs per action (heavier punches cost more, slips cost too, by design) and a
regen per second instead of the unmeasured energy a real boxer spends [S23][S24][S25] — a readable pacing resource (pillar 1).
GAMEPLAY ABSTRACTION: a button-masher throws about a punch per second or more and tires in seconds, while real elite amateurs
threw about 20 to 21 punches a minute [S17][S18] — costs are scaled to the game's pace, not to real output.
GAMEPLAY ABSTRACTION: the guard recovers stamina at `guardRegenMult` of the normal rate and a blocked punch costs
`costs.blockedHit` instead of any measured energy cost of guarding (no allowed source found; [S25] only shows guard-drop time
rising with rated fatigue) — makes holding the guard a trade-off instead of free safety.
GAMEPLAY ABSTRACTION: the stamina stat gives `perStatPointShare` more or less max stamina per point instead of any measured
endurance — makes the roster stat count (Q4).
GAMEPLAY ABSTRACTION: both boxers share one set of costs, regen and thresholds; only the stat changes max stamina (symmetry).

## Out of scope
- Everything outside F1: health, wear, KO, points (F2); range bands and the Outside rest regen (F3); overcommit, counters and
  the whiff cost (F4); impact, camera, shake and audio (F5 to F9); rounds, corner recovery (F10, F17); body damage (F11);
  pinned, pivot and clinch (F13, F14); fury and surge cost multiplier (F15); knockdown (F16); swelling (F19); composure and
  heart (F20); CPU tactics that read stamina (F21).
- The damage multiplier is carried by each punch but applied to nothing (no damage exists before F2).
- Any visual or audio cue of fatigue (guard droop, breathing, calmer bounce): sensory slice F8, with the tech-artist in M2.
- Health bar, `sensory.hudMode` 'minimal', flash timing, bar styling, numbers on the bars, fonts: M2.
- Costs for guard raise or hold, walking, standing still, being hit; any new key; settings or difficulty; saving.
- Changing fighters.json stats (both roster boxers have stamina 6) or the Character Select screen text.
- Any external asset (the bars are rectangles and a label).

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a fight: a YOU bar (top-left) and a CPU bar (top-right) are both full and say FRESH; two small marks on each bar show where TIRED and EXHAUSTED begin.
2. Tap the jab key (J) as fast as you can for about 6 seconds: every punch nibbles your bar, the word turns TIRED and then EXHAUSTED, your punches take clearly longer to land than at the beginning (when EXHAUSTED the jab takes about twice as long to reach the target; watch the glove wind up more slowly), but every key press still throws a punch at once.
3. Stop and stand still: after about half a second the bar starts to refill and the word returns to FRESH after a few seconds; do the same while holding guard (S) and it refills noticeably slower.
4. Play patiently (one jab or one-two, then wait a moment): your bar always comes back to full before your next punch and you never see TIRED; slipping (Q or E) and blocking CPU punches with guard each take a small bite out of the bar.
5. Watch the CPU bar: it drops when the CPU punches, slips or blocks and refills when it backs off, and its word changes too; go back to the menu and start New Game and both bars are full again.
