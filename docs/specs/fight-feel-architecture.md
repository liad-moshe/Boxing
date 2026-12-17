# Spec: Fight-feel architecture (camera states, range and ropes, momentum, fatigue and rounds)

Status: APPROVED (G2, client, 2026-12-17)   Issue: #46

G2 decisions (client, 2026-12-17): the client approved this spec and accepted the recommendation on every question.
Q1 option A (side-on base; Pocket side-on; Chase a bounded three-quarter angle, yaw <= 30 deg; low angle and cutaways only
while paused; one data flag turns all layers off). Q2 accept: declined extras X1 (gap zoom, as the Pocket state) and X3
(shake, pocket-only) of #16 are re-opened. Q3 rounds of 3 x 90 s. Q4 stats go live (reach, power, chin, stamina; speed and
defense stay display-only). Q5 add milestone M3 "Full Bout" to docs/roadmap.md (the Producer edits it) and assign slices F10
to F21 to it. Q6 accept both rule changes (longer Recovery on missed power punches, jab exempt; hit-stop pauses the round
clock). Q7 symmetric surge with `surge.enabled` as a switch, built in F15 and judged at the F15 playtest (G3).

This is an architecture spec. It is built in the follow-up slices listed in "Phased slicing" at the end. Each slice
gets its own task, its own G2 on the part it builds (an amendment to this spec, or a short slice spec that points
here) and its own playtest. Nothing here is built by task #46. Tunables: `data/balance/fight-feel.json` (DRAFT, no
code reads it yet). Inspired by the reference clip described by the client; no scene, character or result of it is used.

## Goal
Turn the single-round sparring loop into a bout that breathes: distance is a resource, the ropes are dangerous,
landed shots swing momentum, fatigue and damage pile up across rounds, and the camera tightens and loosens with the
fight while the side-on base keeps distance and timing readable (pillar 1).

## Player story
As a player, I want the fight to tighten when we trade in the pocket, punish my wild misses, let me tie up or pivot
off the ropes, and wear both boxers down over the rounds, so that I win by reading the opponent and managing my
body, not by mashing.

## What exists today (baseline)
- One 1-D fight line along X seen side-on; floor 6 m x 6 m, no ropes or posts built. Walk bounds: player `movement.minX`
  (-2.8), CPU the mirror (+2.8); `movement.minSeparationM` 0.75. Reach: jab 1.10, cross 1.25, hooks 0.85/0.96,
  uppercuts 0.84/0.95 (player-moves.json), the same for both boxers.
- `Bout.Tick` (player, gap, brain, CPU, outcomes Landed/Blocked/Slipped), `AiBrain` (Wait, Approach, Stalk, Tell,
  Attack, Recover, Defend), hit reactions, contact look, footwork.
- `FightCameraRig`: IntroHold, IntroZoom, Follow, with the contact punch-in. Shake (X3) and gap zoom (X1) were declined
  at the #16 G2.
- `RoundClock` (one 180 s round, `Main.RoundSeconds`). No stamina, health, damage, KO, decision or second round.
- Fighter stats (power, speed, stamina, defense, reach, chin) are display-only.

## Architecture (one-way data flow)
1. **Rules (src/Core, deterministic, tick-based):** `Bout` grows new pure components, one per slice: Stamina, Health
   (+ wear), BodyDamage, EyeSwelling, Composure, Momentum/Surge, RangeBand, RopeState/Pivot, Clinch, Overcommit/Counter,
   Knockdown, BoutFlow (rounds, corner, decision), Scoring. Names are the developer's call. Surge is driven by a
   per-boxer Fury meter (T6), not by momentum.
2. **Snapshot + events:** after each tick the bout exposes a read-only `FightContext` (band, gap, pinned flags, clinch
   state, conditions, momentum, fury, flow phase, knockdown progress, exchange flag) and a list of `FightEvent`s (Landed,
   Blocked, Slipped, Whiff, Counter, ClinchStart/Break, PivotStart, SurgeTelegraph/Start/End/Cancel, KnockdownStart, Rise, Bell,
   RoundEnd, BoutEnd, SecondWind).
3. **Presentation (render time, never writes rules):** camera rig, audio cue player, sensory cues and HUD read only
   the snapshot and the events. **Rule:** a presentation slice must leave the bout's tick trace identical (AC2).
4. **The one exception: hit-stop.** It pauses the whole bout (both fighters, the brain, the round clock) for a few
   ticks. It lives in Core next to `BoutFlow`, and is rule-neutral by construction (AC31).

## Controls
New actions follow input-map.md rules (one physical key, defined in project.godot). F and R are free today.
| Action | Key | Notes |
|---|---|---|
| fight_clinch (tie up / release / push off) | F | Fresh press. Slice F14. Gap <= `clinch.entryGapM`; again to release. |
| fight_pivot (pivot off the ropes) | R | Fresh press. Slice F13. Only while Pinned; otherwise ignored. |
| Get up (during a knockdown count) | S (fight_guard) | Timed presses on the pulse. Slice F16. Fight is paused, so no clash with guard. |
| Skip the corner | Enter (menu_confirm) | Slice F17. Only after `corner.minSeconds`; not read while the fight is live. |
No other key changes. Controls stay fighter-relative (forward = toward the opponent), so no camera state changes what
a key does.

---

## Part 1 — Camera states and transitions (slices F6, F7, F18)

The base is today's side-on Follow, renamed **Mid**. Every other state is a bounded layer: Pocket stays side-on (it is
only closer); Chase is the only live state with yaw, at most `camera.chase.maxYawDeg`, at most `chase.maxSeconds`
long; KnockdownLow and Cutaways happen only while the bout is paused. With `camera.cinematicLayersEnabled` false the
rig is exactly today's rig.

### T1. Camera framing machine
Priority (high to low): Cutaway > KnockdownLow/Rise > Chase > Pocket > Mid. A higher-priority entry pre-empts the
minimum dwell; Mid, Pocket and Chase never change sooner than `camera.minDwellSeconds` after entering.
| From | To | Condition | Motion |
|---|---|---|---|
| IntroHold / IntroZoom | Mid | as today (camera.json `intro.*`) | as today |
| Mid | Pocket | band = Pocket for `pocket.enterDwellSeconds` in a row, dwell elapsed | blend `pocket.blendSeconds`, `pocket.easing` |
| Pocket | Mid | band != Pocket for `pocket.exitDwellSeconds` in a row, dwell elapsed | same blend |
| Mid / Pocket | Chase | `chase.enabled`, aspect >= `chase.minAspect`, cooldown over, dwell elapsed, and RetreatUnderFire: one boxer's net backward travel >= `chase.retreatMinM` within `chase.retreatWindowSeconds` while the other landed >= `chase.minLandsInWindow` punches in that window (or that boxer became Pinned, after F13) | blend `chase.enterBlendSeconds` |
| Chase | Pocket or Mid (by band) | RetreatUnderFire false for `chase.exitDwellSeconds`; or `chase.maxSeconds` reached; or aspect < `minAspect`; or a clinch starts | blend `chase.exitBlendSeconds`; starts `chase.cooldownSeconds` |
| any live state | Cutaway(ringside) | KnockdownStart | hard cut (bout paused) for `cutaway.knockdownRingsideSeconds` |
| Cutaway(ringside, knockdown) | KnockdownLow | shot ends | hard cut |
| KnockdownLow | Rise | the downed boxer is Rising (get-up done) | blend `knockdownLow.riseSeconds`, easeOutCubic, to Mid |
| KnockdownLow | Cutaway(boutEnd) | KO | hard cut |
| any live state | Cutaway(ringside) then Corner shots | Bell at round end | hard cuts, `corner.shots` order |
| Cutaway(bellReady) | IntroHold (round) | next round starts | hold `cutaway.roundStartHoldSeconds`, then today's zoom |

### Poses
| State | Pose | Both-in-frame |
|---|---|---|
| Mid | today's Follow (camera.json) incl. punch-in | today's rule 4a (midpoint fallback) |
| Pocket | side-on, `pocket.distanceM`, `heightM`, `lookHeightM`; same follow X and limits; punch-in x `exchange.punchInMult` in an exchange, still capped by `punchIn.maxM` | rule 4a at the pocket distance |
| Chase | orbit about the look target by yaw psi toward the pursuer's back (behind the player when he presses, behind the CPU when the player is driven back), `chase.distanceM`, `heightM`, `lookHeightM` | psi = the largest value <= `maxYawDeg` keeping both heads and roots `follow.edgeMarginM` inside the frame; if none > 0, exit to Mid |
| KnockdownLow | `knockdownLow.*`, centred on the downed boxer, yaw <= `maxYawDeg`; height rises with get-up progress p (0..1) up to `riseShare` of the way to Mid | downed boxer in frame; the other may leave (paused) |
| Cutaway | fixed shots built from primitives: ringside (low, behind a rope line toward the crowd silhouettes), corner (boxer on a stool, close), damageCheck (face close-up of the more damaged boxer), bellReady (wide) | not applicable (paused) |

Invariants: while the bout ticks there is no cut, camera speed <= `camera.liveMaxSpeedMps`, yaw rate <=
`liveMaxYawDegPerSecond`, no roll ever; the player always projects left of the CPU (screen order never flips); shake
(Part 3) is applied before the limits.

---

## Part 2 — Range, footwork, ropes and clinch (slices F3, F12, F13, F14)

### T2. Range band (per bout, from the gap)
| Band | Enter (moving nearer) | Leave to farther band | Meaning |
|---|---|---|---|
| Pocket | gap <= `rangeBands.pocketMaxM` | gap > pocketMaxM + `hysteresisM` | hooks and uppercuts land; exchanges happen here |
| Mid | gap <= `midMaxM` | gap > midMaxM + `hysteresisM` | straights land; the long range |
| Outside | otherwise | — | nothing lands; `stamina.restRegenMult` applies |

### Reach versus pressure (rules are symmetric; the stats make the difference)
Design intent, not boxing fact: the game wants a long-range way to play and a way inside for the shorter boxer. Style
labels (out-boxer, pressure fighter) are not sourced and never appear in player-facing text.
- **Live reach:** each punch's reach is scaled by the reach stat (`reach.*`). Ghost (7) out-reaches Anvil (5) by about 3%,
  the same order as the few centimetres of reach edge seen in heavyweight title-holders, an association only [S26]. The
  game never says reach wins fights.
- **Stopping jab:** a landed head jab on a boxer who walked forward in the last `stoppingJab.walkWindowFrames` ignores
  his walk for `staggerFrames` (he can still punch, guard, slip). Careless entries are punished. The sourced part is that
  a jab disrupts the opponent's action [S3][S19][S2]; the freeze is a game rule.
- **Slip-step:** after a Slipped outcome, a forward walk started within `slipStep.windowFrames` moves at
  `speedMult` x walk speed for `stepFrames`. Design intent: a clean slip gives the shorter boxer a way inside (a slip
  followed by a counter is sourced [S2][S19]; a slip that closes distance is not).
- **Body work** (Part 3) is a long-term target; the game makes it worthwhile for patient pressure play (game rule).

### T3. Rope state (per boxer) and pivot
| State | Enter | Leave | Effects |
|---|---|---|---|
| Free | default | — | none |
| RopeZone | distance to own walk bound <= `ropes.zoneM` | leaves the zone | backward walk already stops at the bound (today) |
| Pinned | RopeZone and gap <= `ropes.pinGapM` for `pinDwellFrames` | leaves zone, or gap > pinGapM + `rangeBands.hysteresisM` | blocked-hit stamina x `guardStaminaMult`; regen x `regenMult`; attacker's momentum gains x `attackerMomentumMult` (once F15 exists) |
| PivotStartup | R while Pinned, stamina >= `pivot.staminaCost`, cooldown over | after `pivot.startupFrames`; or a head punch lands (caught: cancelled, counts as Counter) | stands still |
| PivotMove | end of startup | after `pivot.moveFrames` | both boxers slide `pivot.shiftM` toward the centre (smoothstep), gap + `gapOpenM`; pivoter ends Free |

GAMEPLAY ABSTRACTION: the rope zone is the end of the 1-D fight line and stands for ropes and corners alike, instead of
a 2-D ring with distinct sides and corners — the fight is one line seen side-on.
GAMEPLAY ABSTRACTION: a pivot slides both boxers back toward the centre instead of a lateral turn along the ropes (a
real escape is a turn along the ropes, not a slide to the middle) — no depth axis, and the player keeps his side of the
screen.
GAMEPLAY ABSTRACTION: Pinned (more guard stamina drain, slower regen, fewer escape options) is a game rule. Sourced: the
referee is taught to move closer when boxers work near the ropes and the ropes are kept tight for safety [S22]; the
AIBA manual has a section on boxing on the ropes and in the corner [S3], not yet read. "Fewer escape angles and more
punishment on the ropes" and "a pivot is the taught escape" are therefore design intent, unverified until S3 is read
(needed before slice F13). Tips call Pinned a game state.

### T4. Clinch (one per bout at a time)
| State | Enter | Leave | Rules |
|---|---|---|---|
| None | default | — | — |
| Reaching | F: clincher free, gap <= `clinch.entryGapM`, stamina >= `staminaCost`, cooldown over | `reachFrames` elapse -> Clinched; a punch lands on the clincher -> None (stamina spent) | clincher cannot punch |
| Clinched | reach done | `maxHoldFrames`; clincher F; held boxer F after `minHoldFrames` (costs `pushOffCost`) | no punch starts for either (presses dropped, not buffered); no walking; gap = minSeparation; clincher regen x `clincherRegenMult`; momentum decays x `momentumDecayMult` |
| Breaking | any Clinched exit | after `breakFrames` | both slide to `breakGapM`; no punch until `breakLockFrames` after the break began; "BREAK" text |
| Cooldown | break done | `cooldownFrames` | no new clinch by that boxer; the clincher's clinches beyond `freePerRound` cost `overusePenaltyMomentum` |

Sourced: holding is among the three most common fouls and referees break clinches [S22]; elite amateurs clinch and drop
the guard more in round 2 than in round 1, read as pacing [S25], which supports clinching as a way to rest and the
`freePerRound` / overuse cost. NOT sourced (unverified until the referee manual S16 and the World Boxing rulebook S20
are read as text, needed before slice F14): that holding is a foul "when used to stop punching", that both boxers step
back on the break, and that no hitting is allowed on the break. These are game rules.
GAMEPLAY ABSTRACTION: the clinch break is a timer or either boxer's key, with a short punch lock, instead of a referee
command [S22] — no referee figure, a short readable reset.

---

## Part 3 — Combat loop, impact and momentum (slices F4, F5, F11, F15)

### T5. Overcommitment and counters (per boxer)
| State | Enter | Leave | Effect |
|---|---|---|---|
| Normal | default | — | — |
| WhiffRecovery | a power punch (cross, hook, uppercut) ends Active as a whiff (no Contact, short head miss or Slipped) | Recovery + `overcommit.extraRecoveryFrames[kind]` ends | upper body lurch `lurchDeg`; open to Counter |
| PowerStartup | Startup of a cross, hook or uppercut | Active | open to Counter (meeting him coming in) |
A punch that **lands** on a boxer in WhiffRecovery or PowerStartup is a **Counter**: damage x `counter.damageMult`,
reaction x `reactionMult` (still under the hit-reaction stack cap), banner "Counter!", momentum `counterBonus`. The jab
never whiff-extends: it stays the safe probe. Mashing power punches out of range creates a stream of counter
windows the CPU can take (F21) and burns `stamina.costs.whiffExtra`.
Sourced: coaches teach returning to a balanced stance after punching [S19] and landing a counter after a defence
[S2][S3][S19]; a jab landed before an incoming hook disrupts the attack [S3][S19]; winners threw fewer air punches [S25].
No source gives a vulnerability window. GAMEPLAY ABSTRACTION: a fixed extra Recovery and a damage bonus instead of the
unmeasured loss of balance [S19] — teaches patience without a new meter. The jab is exempt (it can be countered in real
boxing too, but exempting it keeps the safe probe).

### T6. Momentum, fury and surge
Momentum mu is one signed bout value (`momentum.*`, + favours the player) that moves on landed punches, counters,
defence and whiffs, swings harder for the underdog, and decays to 0. It drives the crowd, the AI and the pinned-attacker
bonus; it no longer drives surge.

**Fury and surge (reworked after the boxing review).** The first draft woke a dominant boxer when the opponent landed
on him. That teaches that landing clean is bad, the opposite of real judging, where clean punching is rewarded
[S15][S20][S21]. The surge is now a comeback burst driven by the **surging boxer's own state**, never by the opponent's
landing on a winner. GAMEPLAY ABSTRACTION: fury and surge are game meters, not boxing quantities.
Fury (per boxer, 0..`surge.furyMax`) grows when he is hurt or survives pressure (`surge.furyGain`: a head punch taken,
a power head punch, a Counter taken, each punch he guards or slips), is capped per round (`maxGainPerRound`), decays
over time (faster Outside), and does not grow while his health share is below `minHealthShare` (too hurt to rage; the
heart / second wind covers that case, F20).
| Surge state (per boxer) | Enter | Leave | Effect |
|---|---|---|---|
| Calm | default | — | fury builds and decays; no effect |
| Telegraph ("the beast stirs") | fury >= `furyTrigger`, health share >= `minHealthShare`, not yet this round (`perRound`), cooldown over | `telegraphFrames` elapse -> Surging; any opponent punch Lands on him -> Cancelled | he cannot start a punch (he can still guard and slip); visible and audible cue (Part 4), at least 24 ticks so it is readable |
| Cancelled | a punch lands on him in the Telegraph, or a power head punch during Surging | immediately -> Calm | fury = `cancelFuryShare` x max; the lander scores and is credited normally and gains `cancelBonusMomentum`; no cooldown |
| Surging | Telegraph elapsed | `durationSeconds`, or `endAfterWhiffs` whiffs | Startup - `startupSkipFrames` (never below 1); stamina costs x `staminaCostMult`; his damage is NOT raised; CPU: attack chance x `aiAttackChanceMult`, tell `aiTellFrames` (>= `aiTellFloorFrames`); each whiff + `whiffExtraRecoveryFrames` |
| SurgeCooldown | surge ends or is cancelled by whiffs | `cooldownSeconds` | fury = `postSurgeFuryShare` x max |
Design intent: the beast is woken by what has happened to the boxer himself (a flurry he survived, a hurt he took),
shows it before it acts, and can be countered. A composed player has three answers: land a clean punch in the telegraph
(it cancels the surge and scores), step Outside while the burst times out, or guard or slip the storm, let him whiff
twice and counter. A clean landing is never penalised: scoring, damage, momentum and Counter rules ignore the surge
state. Residual trade-off (Q7): a long unanswered flurry still raises the victim's fury, so sustained dominance
eventually meets a telegraphed comeback; fury caps, decay and the cancel reward keep that fair. `surge.enabled` false
removes the mechanic; `symmetric` false gives it to the CPU only.

### Pocket exchange and impact weight (presentation)
- **Exchange:** active while band = Pocket and both boxers started a punch within `exchange.windowFrames`.
- **Hit-stop** (`impact.hitStop`): ticks paused after a Landed punch: jab `jabFrames`, power `powerFrames`, counter
  `counterFrames`, + `pocketExtraFrames` in an exchange, capped at `maxFrames`; knockdown `knockdownFrames`. No new
  stop within `minGapFrames` of the last. Presses during a stop are delivered on the next tick.
- **Shake** (`impact.shake`): only in an exchange, only on a Landed power punch or Counter; translation in X/Y,
  deterministic, decaying; never distance, yaw or roll; <= `maxAmplitudeM`.
- **Punch-in:** today's curve x `exchange.punchInMult`, still capped by camera.json `punchIn.maxM`.
- **Audio cue names** (`impact.audioCues`): snap for head, thud for body, pad for blocked, whoosh for a power whiff,
  crack for a counter, crowd swell in an exchange. A miss in an exchange gets a whoosh and no hit-stop, so misses
  "whip past". Sounds are synthesised in code (F9).

### Body work versus head hunting
| Target | Immediate | Long-term |
|---|---|---|
| Head | health damage (`health.headDamage`), eye swelling (F19), hit-stop, knockdown risk | wear lowers max health (small, capped, optional) |
| Body | `bodyHealthShare` of health damage; `bodyDamage.perLand` | lower max stamina, regen and walk speed (small, healed in the corner, optional via `bodyDamage.enabled`); above `guardDropThreshold` a body punch on a held guard drops it for `guardDropFrames` (head open) |
The body-then-head plan is real coaching: body punches bring the hands down, then the boxer goes to the head [S1][S2].
That is the only sourced link. GAMEPLAY ABSTRACTION: the game makes the body a long-term target, with lost stamina,
regen and walk speed, instead of any measured effect of body punches (no allowed source says body punches drain stamina
or slow footwork) — gives pressure play a purpose. A damage threshold drops the guard for a fixed time instead of
repeated body work gradually lowering the hands [S1][S2] — readable cause and effect. Tips and HUD text call these game
effects, never facts.

---

## Part 4 — Fatigue, damage and rounds (slices F1, F2, F10, F16, F17, F19, F20)

### T7. Condition (per boxer, from stamina share)
| Condition | Enter | Leave | Effect |
|---|---|---|---|
| Fresh | share >= `tiredShare` + `conditionHysteresis` | — | none |
| Tired | share < `tiredShare` | share >= tiredShare + hysteresis; or < `exhaustedShare` | Startup + `tiredStartupExtraFrames`; damage x `tiredDamageMult` |
| Exhausted | share < `exhaustedShare` | share >= exhaustedShare + hysteresis | Startup + `exhaustedStartupExtraFrames`; damage x `exhaustedDamageMult` |
Punches can always be thrown (forgiving). Recovery windows: regen x `restRegenMult` Outside while not punching, x
`clinch.clincherRegenMult` while clinching; so smart spacing is how you breathe.
Sourced: lab fatigue lowered punch force, by about 4 percent overall and 7 to 8 percent for the cross and lead hook
[S24], and for every punch type in another study [S23]; punch speed was not measured in either, so the game does not
claim that tired boxers punch slower. In real elite bouts punch volume stayed about constant over three rounds while
rated fatigue and guard-drop time rose [S25], which supports "punches always allowed" and guard droop as the cue.
GAMEPLAY ABSTRACTION: Tired x`tiredDamageMult` and Exhausted x`exhaustedDamageMult` damage, plus extra Startup frames,
are exaggerated penalties instead of a few percent of force [S23][S24] — the player must feel stamina. Extra Startup is a
game choice with no boxing claim behind it.

### Damage layers
| Layer | Grows from | Recovers | Effect |
|---|---|---|---|
| Health | landed punches (`health.*`, power vs chin stats) | corner: `corner.healthRecoverShare` of missing, up to worn max | 0 -> KO (F2) / knockdown (from F16) |
| Wear (max health) | `health.wearShare` of every loss, never more than `wearMaxLossShare` of the base max; `wearShare` 0 = off | never in the bout | late rounds are a little more dangerous (small, capped, optional) |
| Body damage | body punches (optional: `bodyDamage.enabled`) | corner: `bodyRecoverShare` (half) | stamina, regen, walk speed (small), guard drop |
| Eye swelling (per eye) | head punches from the hand facing that eye | corner: `eyeDamage.cornerReduce` | swollen side (below) |
| Composure | defence, counters, rest (+); hits, whiff streaks (-) | rest | low: whiffs + `lowExtraRecoveryFrames` |
GAMEPLAY ABSTRACTION: wear, body damage and swelling accumulate as set meters instead of the unmeasured loss of a
boxer's resilience — gives rounds an arc. Wear and body damage are softened so a player who is already losing is not
ground down: both are small, capped or healed in the corner, and can be switched off in data.

**Eye swelling (F19).** GAMEPLAY ABSTRACTION: swelling shortens the other side's tells and dims the screen edge instead of
any measured vision loss — gives damage a visible, readable cost. No allowed source describes swelling cutting vision;
real referees weigh a physician's view on a cut, and judges must not be swayed by swelling alone [S22], so swelling
never changes round scores. Swelling >= `obstructThreshold` marks that side swollen. Player swollen: CPU plans
opening with the swollen-side hand get a shorter tell (up to `maxTellReductionFrames`, never below `tellFloorFrames`),
and a code-generated edge vignette (<= `vignetteMaxStrength`) darkens the screen edges but never the central band
(`centralBandShare`) where both boxers are framed, so readability survives. CPU swollen: its guard and slip chances
against swollen-side punches x `aiBlindDefenceMult`, so targeting the swollen side pays. Tips call it a game effect, not
what a real boxer sees.

**Heart / second wind (F20).** Once per bout: health share <= `heart.lowHealthShare` and composure >= `minComposure`,
then landing a Counter (a slip-counter counts) restores stamina and a little health and swings momentum. Only
composed defence earns a comeback; mashing lowers composure and never triggers it.

### T8. Knockdown (from F16; until then health 0 is a KO)
| State | Enter | Leave | Rules |
|---|---|---|---|
| Standing | default | health 0 -> Down | — |
| Down | health 0 (hit-stop `knockdownFrames`, momentum `knockdownSwing`) | immediately -> Counting; with `mercyRuleEnabled`, the `maxPerRound`-th knockdown in a round -> KO | bout paused; the other boxer walks to his end |
| Counting | — | get-up done -> Rising; count reaches `countTo` -> KO | one number every `countIntervalSeconds`; player: pulse every `pulseIntervalSeconds`, S within `windowSeconds` of a peak +1, any other press -`missPenalty` (floor 0), needs `hitsNeeded` + min(`maxExtraHits`, `extraHitsPerKnockdown` per earlier knockdown **in this round**); CPU: one seeded roll (`cpuRiseBase`, chin, `perKnockdownPenalty` per earlier knockdown in this round) |
| Rising | get-up done | count >= `earliestResumeCount` -> Standing | health = `healthOnRiseShare` x max; camera rises with progress |
| KO | count out or round limit | — | BoutEnd |
Pressing S every tick loses progress (misses outnumber hits), so mashing never gets you up; rhythm does.
Forgiving by default: the extra get-up cost resets every round and is capped, so the first knockdown of every round costs
exactly `hitsNeeded`; wear and body damage never make the get-up harder.
Sourced: the standing boxer goes to the farthest neutral corner and the count stops if he leaves it [S22]; a mandatory
eight count follows every knockdown [S21]; a boxer who rises before ten is checked before the bout continues [S22]; the
bell does not save a knocked-down boxer [S21][S22] (the game pauses the clock for the same result). The ABC unified
rules have no three-knockdown rule and no standing eight count [S21].
GAMEPLAY ABSTRACTION: three knockdowns in a round end the bout instead of the ABC rule, which has no such limit [S21] —
a mercy rule for short sessions. It is a game rule; "varies by commission" is unsourced and not claimed.
GAMEPLAY ABSTRACTION: a rhythm get-up on S and a count of `countIntervalSeconds` per number instead of a referee's count
and condition check [S22]; the real seconds per count was not found in a readable source, so the game does not call its
count shortened — an earned rise and short sessions.

### T9. Bout flow
| Phase | Enter | Leave | Notes |
|---|---|---|---|
| RoundIntro | bout start / bell after corner | camera intro done or `roundStartHoldSeconds` | clock runs from round start as today (camera never blocks input) |
| Live | — | clock 0 -> RoundEnd; KO -> BoutEnd | `rounds.durationSeconds` |
| HitStop (sub-phase of Live) | Landed punch per `impact.hitStop` | frames elapse | clock and bout not ticked |
| KnockdownCount | Down | Rising or KO | clock paused |
| RoundEnd | bell | ringside cutaway ends | scores the round (`scoring.*`) |
| Corner | after RoundEnd, not the last round | `corner.durationSeconds`, or Enter after `minSeconds` | all recovery applied at entry, skip or not; one advice line (from the round's stats, e.g. "Work the body" if body landings were low); damage check shot |
| Decision | last RoundEnd | — | points; equal = draw |
| BoutEnd | KO or Decision | Escape / rematch key (existing menu flow) | |
Sourced: the chief second runs the corner and is the only person in it who can stop the bout [S22]; rest is 1 minute [S21].
GAMEPLAY ABSTRACTION: recovery shares (health, stamina, body, swelling) and one advice line are set game rules instead of
what real seconds do or may use, which was not found in a readable source — a readable between-round reset. Rounds of
`rounds.durationSeconds` (90 s) with a ~10 s corner replace 3-minute rounds with 1-minute rests [S21] — short sessions
(pillar 3). Round counts per level were not found in a readable source; `rounds.count` is a game value, not a rule. The
bell does not end a knockdown count (clock paused during the count) [S21][S22].
GAMEPLAY ABSTRACTION: health 0 is a knockdown or KO, with no referee or doctor stoppage, although real bouts also end
when a boxer cannot protect himself, when a bout is one-sided or on physician advice [S22] — one readable bar, no referee
figure (pillar 1).
Scoring: ten-point must system, three judges [S21]; 10-9 for a close to clear round, 10-10 very rare [S22]; one knockdown
makes a round 10-8, two 10-7, more than two 10-6, never lower [S22]. The game takes a flat `knockdownDeduct` from the
loser's 9, floor `roundFloorPoints`, and gives 10-10 only on exactly equal totals (`evenMargin` 0). GAMEPLAY ABSTRACTION:
one scorer counting weighted landed punches instead of three judges weighing clean punching, defence and tactics [S15][S20];
accuracy, not volume, separated winners from losers [S25], so a hit-share element would be closer (optional, not required).

### Round-to-round escalation (`rounds.escalation`, one entry per round)
| Round | Intent | Levers |
|---|---|---|
| Early | test distance and timing | CPU attack chance x0.85, body plans x0.7; full corner recovery |
| Middle | pressure shifts, body/head mix | body plans x1.5; corner recovery shrinks |
| Late | exhaustion, damage stakes, all-out | attack chance x1.2; wear and swelling carry over; crowd intensity up |
GAMEPLAY ABSTRACTION: later rounds raise CPU aggression and carry damage instead of the measured near-constant punch volume
[S25] — a clear arc in a 3-round game. Real fatigue does build over rounds [S25].

### Sensory cues over UI (F8, F9, F19; M2 look decided with tech-artist)
| Driver | Visual (code-generated) | Audio cue | Camera |
|---|---|---|---|
| Missing stamina | guard droop (`sensory.guardDroopMaxShare`), calmer bounce, shoulders heave | `breathing`, rate up to `breathMaxRateHz` | — |
| Low health | slower head recovery, wobble on rise | `heartbeat` below `heartbeatBelowHealthShare` | — |
| Body damage | hunched torso lean | — | — |
| Eye swelling | brow/eye mesh scaled up to `swellingMaxScale`, darker tint (shader) | — | damageCheck cutaway; vignette |
| Fury (rising) | faint rim tint that grows with fury (shader) | quiet low rumble | — |
| Surge telegraph / surge | hunched shoulders and a rim flash for the whole telegraph, then a steady rim tint while surging | `surge` roar then drum | — |
| Momentum | — | `exchangeCrowd` scaled by mu and `crowdIntensity` | — |
| Exchange / counter | squash, lurch, reaction | snap / thud / crack / whoosh | hit-stop, shake, punch-in |
| Round / count | — | `bell`, `count` | cutaways, low angle |
HUD: `sensory.hudMode` (bars or minimal); every state above must be readable with the HUD hidden.

---

## Acceptance criteria
Core xUnit tests unless marked (S) smoke or (P) playtest. Each slice owns the ACs listed for it in "Phased slicing".
dt = 1/60 for camera tests; seeded bouts use `randomSeed`.

**Data and safety**
- AC1. **Given** fight-feel.json, **when** a slice's parser reads its block, **then** every key of that block is read
  with the shipped values, **and** a copy with a missing or out-of-range key throws naming the key.
- AC2. **Given** a presentation slice (F5 shake/audio part, F6, F7, F8, F9, F18) is complete, **when** a seeded 3-minute
  scripted bout runs with the feature on and off, **then** the bout trace (positions, states, outcomes, health,
  stamina) is identical tick for tick.
- AC3. **Given** `camera.cinematicLayersEnabled` false, **when** any bout script runs, **then** every camera pose equals
  the shipped rig's pose within 1e-12 (golden trace).

**Camera (Part 1)**
- AC4. **Given** Mid, **when** the band is Pocket for less than `pocket.enterDwellSeconds`, **then** the state stays Mid;
  **when** it stays Pocket that long and `minDwellSeconds` has passed, **then** the rig enters Pocket and reaches the
  pocket pose within 1e-9 at `blendSeconds`, with no yaw.
- AC5. **Given** a gap oscillating across the pocket boundary at 0.5 to 10 Hz for 20 s, **when** the framing state is
  logged, **then** no Mid/Pocket/Chase stretch is shorter than `minDwellSeconds` and there are at most
  20 / `minDwellSeconds` state changes.
- AC6. **Given** any scripted live bout, **when** each frame on which the bout ticked is compared with the previous,
  **then** the camera moved at most `liveMaxSpeedMps` x dt, turned at most `liveMaxYawDegPerSecond` x dt, and never
  rolled; hard cuts happen only on frames where the bout did not tick.
- AC7. **Given** Mid, Pocket or Chase at 16:9 and 21:9 with the gap at most `midMaxM`, **when** projected, **then** both
  heads and both roots are at least `follow.edgeMarginM` inside the frame; at 4:3 Pocket uses rule 4a.
- AC8. **Given** a script where the CPU walks back at least `chase.retreatMinM` within `retreatWindowSeconds` while the
  player lands `minLandsInWindow` punches, **when** the rig runs at 16:9, **then** it enters Chase behind the player,
  |yaw| <= `maxYawDeg`, leaves within `maxSeconds` + `exitBlendSeconds`, and does not re-enter before `cooldownSeconds`.
- AC9. **Given** aspect < `chase.minAspect`, **then** Chase is never entered; **given** the aspect drops during Chase,
  **then** it blends out (no cut).
- AC10. **Given** any live state, **when** both heads are projected, **then** the player's is left of the CPU's.
- AC11. **Given** a knockdown, **then** a ringside shot lasts `cutaway.knockdownRingsideSeconds`, then KnockdownLow at
  `knockdownLow.heightM` with the downed boxer in frame; the camera height never decreases while get-up progress rises,
  and after Rising the rig is back in Mid within `riseSeconds`.

**Range, ropes, clinch (Part 2)**
- AC12. **Given** a table of gaps (walking in and out across both boundaries), **then** the band follows T2 exactly,
  including the `hysteresisM` lag only when moving to a farther band.
- AC13. **Given** Ghost and Anvil, **then** each punch's effective reach = base x (1 + clamped stat share); a gap exists
  where Ghost's jab lands and Anvil's misses; the AI engage-gap and head-reach checks still pass for every pairing.
- AC14. **Given** B walked forward within `stoppingJab.walkWindowFrames`, **when** A's head jab lands, **then** B's walk
  input is ignored for `staggerFrames` and his punch, guard and slip still work; not when B stood or walked back.
- AC15. **Given** A's slip evaded a punch, **when** A walks forward within `slipStep.windowFrames`, **then** A moves at
  walk speed x `speedMult` for `stepFrames`, never closer than `minSeparationM`.
- AC16. **Given** a boxer within `ropes.zoneM` of his bound with the gap <= `pinGapM` for `pinDwellFrames`, **then** he is
  Pinned and the three pinned multipliers apply; **when** he leaves the zone or the gap exceeds pinGapM + hysteresis,
  **then** they stop on that tick.
- AC17. **Given** a Pinned boxer with enough stamina, **when** R is pressed and nothing lands during startup, **then**
  both boxers move `pivot.shiftM` toward the centre over `moveFrames`, the gap grows by `gapOpenM`, the pivoter is Free;
  R when not Pinned does nothing and costs nothing.
- AC18. **Given** a pivot in startup, **when** a head punch lands on the pivoter, **then** the pivot is cancelled, the
  stamina stays spent and the hit is a Counter.
- AC19. **Given** F pressed with the gap <= `clinch.entryGapM`, **when** no punch lands during `reachFrames`, **then**
  both are Clinched; while Clinched no punch press starts or is buffered, nobody walks, the gap is `minSeparationM`.
- AC20. **Given** Clinched, **when** `maxHoldFrames` pass, or the clincher presses F, or the held boxer presses F after
  `minHoldFrames`, **then** both reach `breakGapM` over `breakFrames` and no punch starts before `breakLockFrames`; the
  third clinch by one boxer in a round costs `overusePenaltyMomentum`.

**Combat loop (Part 3)**
- AC21. **Given** a cross, hook or uppercut that whiffs, **then** its Recovery is longer by `extraRecoveryFrames[kind]`;
  a jab, a landed or a blocked punch is unchanged.
- AC22. **Given** B in WhiffRecovery or PowerStartup, **when** A's punch lands, **then** it is a Counter (damage x
  `damageMult`, a Counter event, banner "Counter!"); otherwise it is not.
- AC23. **Given** 10 seeds of a 90 s bout against the shipped CPU, **when** a masher script (a random punch every 6 ticks
  in range, no defence) and a fundamentals script (jab, guard, slip-counter, no power punch out of range) each play,
  **then** the fundamentals script has the better damage ratio (dealt / taken) in at least 8 of 10 seeds and the masher
  is countered at least 3 times as often.
- AC24. **Given** a sequence of events, **then** mu moves by the `momentum.*` amounts (x `underdogMult` for the
  underdog), decays by `decayPerSecond` toward 0 without crossing it, and stays within +-`limit`.
- AC25. **Given** B's fury, **when** B takes head punches, power punches or Counters, or guards or slips a punch, **then**
  fury rises by the `furyGain` amounts, never past `maxGainPerRound` in a round or `furyMax`, decays by
  `furyDecayPerSecond` (x `restDecayMult` Outside) toward 0, and does not rise while B's health share is below
  `minHealthShare`. **Given** fury >= `furyTrigger`, health share >= `minHealthShare`, no surge yet this round and
  cooldown over, **then** B enters Telegraph for exactly `telegraphFrames` (>= 24), cannot start a punch in it but can
  guard and slip, and a SurgeTelegraph event with the cue name is emitted on its first tick; **then** Surging follows for
  `durationSeconds`. Not when any condition fails; and no surge ever starts on the same tick as an opponent's landing.
- AC26. **Given** B Surging, **then** his Startup is shorter by `startupSkipFrames` (>= 1 tick), his costs x
  `staminaCostMult`, his damage multiplier is unchanged, a CPU's tell >= `aiTellFloorFrames`; **when** he whiffs
  `endAfterWhiffs` times, **then** the surge ends and each of those whiffs had `whiffExtraRecoveryFrames` more Recovery.
- AC47. (Fair landing) **Given** B in Telegraph or Surging, **when** A's punch lands on B during the Telegraph (or a power
  head punch lands during Surging), **then** the surge is Cancelled, B's fury is `cancelFuryShare` x max, and A's landed
  punch scores, deals damage and moves momentum exactly as it would against a Calm B (plus `cancelBonusMomentum`).
  **Given** the same seeded bout run with `surge.enabled` false, **then** A's score, damage dealt and momentum from each
  of those landings are identical; in no case does a landing by A lower A's score, damage, momentum or stamina because B
  is, or is about to be, Surging.
- AC27. **Given** body damage d, **then** max stamina, regen and walk speed equal their bases x (1 - loss x d / max);
  **given** `bodyDamage.enabled` false, **then** those three stay at base (the guard drop below still works);
  **given** d >= `guardDropThreshold`, **when** a body punch lands on a held guard, **then** the guard is down for
  `guardDropFrames` and a head punch in that time is Landed.
- AC28. **Given** a Landed head punch, **then** health falls by `health.headDamage[kind]` with the power, chin, condition and
  counter multipliers, and max health by `wearShare` of that loss; a body punch takes `bodyHealthShare` of it;
  **given** any run of losses, **then** max health never falls below (1 - `wearMaxLossShare`) x base max; **given**
  `wearShare` 0, **then** max health never changes.
- AC29. **Given** the band is Pocket and both boxers started a punch within `exchange.windowFrames`, **then** the
  exchange flag is set; it clears on the first tick either condition fails.
- AC30. **Given** each event kind, **then** exactly one FightEvent with the matching `impact.audioCues` name is emitted on
  that tick (head snap, body thud, block pad, power whoosh, counter crack).
- AC31. **Given** a seeded bout with hit-stop on, **when** the hit-stop ticks are removed from its trace, **then** it
  equals the same bout with hit-stop off; no stop exceeds `maxFrames` (knockdown excepted); two stops are at least
  `minGapFrames` apart; a press during a stop starts on the next tick.
- AC32. **Given** shake, **then** it is nonzero only in an exchange after a Landed power punch or Counter, its amplitude
  never exceeds `maxAmplitudeM`, it changes no distance, yaw or roll, and is below 1 mm after 5 x `decaySeconds`;
  `shake.enabled` false gives zero.

**Fatigue, damage, rounds (Part 4)**
- AC33. **Given** each action, **then** stamina falls by its `stamina.costs` value at the action's start; regen starts
  `regenDelayFrames` after the last cost with the guard multiplier (and the rest multiplier once F3 exists, the pinned
  one once F13 exists); the condition follows T7 with
  hysteresis; at 0 stamina a punch still starts, with the Exhausted extra Startup.
- AC34. **Given** a stat (stamina, power, chin), **then** its effect uses (stat - `neutralStat`) x its per-point value;
  with both stats at neutral, both boxers are identical.
- AC35. **Given** player eye swelling >= `obstructThreshold` on one side, **then** CPU tells of plans opening with the
  swollen-side hand are shorter by swelling-scaled frames, never below `tellFloorFrames`; the vignette function returns 0
  inside `centralBandShare` and at most `vignetteMaxStrength` anywhere; round scores are the same with and without
  swelling. **Given** the CPU's eye swollen, **then** its guard and slip chances against swollen-side punches are x
  `aiBlindDefenceMult`.
- AC36. **Given** composure events, **then** composure moves by the `composure.*` amounts, clamped, and below `lowShare`
  each whiff adds `lowExtraRecoveryFrames`.
- AC37. **Given** health share <= `heart.lowHealthShare`, composure >= `minComposure`, heart unused, **when** the boxer
  lands a Counter, **then** stamina, health (not above current max) and mu move by the `heart.*` amounts once; never a
  second time in the bout, never otherwise.
- AC38. **Given** health 0 (from F16), **then** the boxer is Down, the bout and clock pause, the count advances every
  `countIntervalSeconds`; a player S press within `windowSeconds` of a pulse peak adds 1, any other press subtracts
  `missPenalty`; reaching the needed presses before `countTo` gives Rising, resuming no earlier than
  `earliestResumeCount` with `healthOnRiseShare` x max health; otherwise KO.
- AC39. **Given** a player who presses S every tick (or every 3 ticks) during the count, **then** he never gets up.
- AC40. (game rule, not an ABC rule) **Given** `mercyRuleEnabled` and the `maxPerRound`-th knockdown in one round, **then**
  KO at once; **given** `mercyRuleEnabled` false, **then** no knockdown count of any size ends the bout except a count
  reaching `countTo`; **given** the CPU down, **then** its rise is one seeded roll with the `knockdown` chance formula
  (same seed, same result).
- AC41. **Given** a bout, **then** it runs `rounds.count` rounds of `durationSeconds`, each round end scores per
  `scoring.*`, a Corner follows every round but the last, and the last ends in a Decision (or a draw) unless a KO came first.
  **Given** a round with exactly equal totals, **then** it scores 10-10 (`evenMargin` 0); **given** totals differing by 1 or
  more, **then** it is 10-9 for the higher; **given** n knockdowns suffered, **then** the loser's round is
  max(`roundFloorPoints`, `loserPoints` - n x `knockdownDeduct`), so one knockdown gives 10-8 and never below 10-6.
- AC42. **Given** a Corner, **then** recovery (health, stamina by `betweenRoundsStaminaShare`, body, eyes) is applied once at
  entry and is identical whether Enter is pressed after `minSeconds` or not; fight keys do nothing; it ends by
  `durationSeconds`.
- AC43. **Given** round n, **then** the AI uses `escalation.aiAttackChanceMult[n]` and `aiBodyPlanWeightMult[n]`; the
  arrays' length must equal `rounds.count` (else parse fails).
- AC44. **Given** each sensory cue function, **then** it returns 0 for a fresh boxer, never decreases as its driver
  worsens, and never exceeds its cap; guard droop never takes the guard below `visual.guardGloveRaiseH`'s minimum.
- AC45. (Forgiving, every round) **Given** a player who only holds guard and walks back, **when** 10 seeds run a full
  bout against the shipped CPU with escalation, wear, body damage and corner recovery all on, **then** the player is
  never knocked down in any round 1 to `rounds.count`, and is never KO'd by the mercy rule.
- AC46. (Forgiving get-up) **Given** a player's first knockdown in any round n (including after knockdowns in earlier
  rounds), **then** the needed presses are exactly `hitsNeeded`; **given** later knockdowns in the same round, the extra
  cost is `extraHitsPerKnockdown` per earlier knockdown in that round, never above `maxExtraHits`; the CPU's
  `perKnockdownPenalty` likewise counts only this round.
- AC48. (Optional long-term damage) **Given** `health.wearShare` 0 and `bodyDamage.enabled` false, **when** a full
  seeded bout runs, **then** max health, max stamina, regen and walk speed are at base at every tick, and every other
  AC still passes.

## Balance values
All numbers: `data/balance/fight-feel.json` (DRAFT) → blocks `rangeBands`, `reach`, `stoppingJab`, `slipStep`, `ropes`,
`pivot`, `clinch`, `overcommit`, `counter`, `momentum`, `surge` (fury, telegraph), `exchange`, `impact` (`hitStop`, `shake`,
`audioCues`), `stamina`, `health` (`wearShare`, `wearMaxLossShare`), `bodyDamage` (`enabled`), `eyeDamage`, `composure`,
`heart`, `knockdown` (`maxExtraHits`, `mercyRuleEnabled`), `rounds`
(`escalation`), `corner`, `scoring`, `camera` (`pocket`, `chase`, `knockdownLow`, `cutaway`), `sensory`. Each block's
`_comment` documents its keys, ranges and owning slice. Read-only references: camera.json (`intro.end*`, `follow.*`,
`punchIn.*`), player-moves.json (`movement.*`, reach, frames), ai-opponent.json (`stalk.attackChance`,
`attack.tellFrames`, `defence.*`), fighters.json (stats), hit-reaction.json (`reaction.stackCapShare`).

## Boxing notes
Reviewed by boxing-consultant (work/46/boxing-review.md; lasting note docs/boxing/bout-structure.md; sources S21 to S26).
- Body punches bring the opponent's hands down, then the boxer switches to the head [S1][S2]. Nothing else about body
  work is sourced (stamina or footwork loss is a game effect).
- The jab finds and keeps the range and disrupts the opponent's action [S3][S19][S2]; no allowed source says it stops
  an opponent coming in.
- A defence is followed by a counter, e.g. a slip then a punch [S2][S19][S3]. Covering up is the last resort against a
  flurry [S1].
- Step back just out of reach and return once the punch falls short [S2][S3][S19].
- Rounds: 3-minute rounds, 1-minute rest, ten-point must system with three judges [S21]; a knockdown makes a round
  10-8 / 10-7 / 10-6 at most, 10-10 very rare [S22]; a mandatory eight count follows every knockdown, no standing eight
  count and no three-knockdown rule in the ABC unified rules [S21]; the bell does not save a knocked-down boxer [S21][S22].
- Fatigue lowers punch force a few percent in labs [S23][S24]; real punch volume stays about constant while guard-drop
  rises [S25]; accuracy, not volume, separated winners [S25]. Reach edge in heavyweight champions is an association [S26].
- Holding is a foul and referees break clinches [S22]; elite amateurs clinch more as a bout goes on [S25].

GAMEPLAY ABSTRACTION: a stopping jab freezes the walk for a few ticks instead of a real boxer's choice to keep coming
[S3][S19][S2] — a readable cost for careless entries.
GAMEPLAY ABSTRACTION: no punch can be thrown in a clinch and the break is a timer or key instead of a referee command or
managed holding [S22] — keeps the clinch a short, readable reset.
GAMEPLAY ABSTRACTION: three knockdowns in a round end the bout instead of the ABC rule that has no such limit [S21] — a
mercy rule for short sessions.
GAMEPLAY ABSTRACTION: knockdowns use a get-up rhythm and a count of `countIntervalSeconds` per number instead of a
referee's count and fitness check [S22] — short sessions and an earned rise.
GAMEPLAY ABSTRACTION: momentum, fury, surge, composure and heart are game meters, not measured boxing quantities (judges
score punches, not momentum [S15][S20]) — they make swings readable.
GAMEPLAY ABSTRACTION: rounds of 90 s with about 10 s skippable corners instead of 3-minute rounds with 1-minute rests
[S21] — short sessions.
GAMEPLAY ABSTRACTION: round scoring counts weighted landed punches from one scorer instead of three judges weighing
clean punching, defence and tactics [S21][S20][S15] — readable and testable.
GAMEPLAY ABSTRACTION: exaggerated Tired and Exhausted penalties instead of a few percent of force loss [S23][S24] — the
player must feel stamina.
GAMEPLAY ABSTRACTION: wear, body damage and eye swelling accumulate as set meters instead of the unmeasured loss of a
boxer's resilience, with stamina, footwork and tell effects that are game rules — gives rounds an arc.
GAMEPLAY ABSTRACTION: no referee or doctor stoppage [S22] — one readable bar, no referee figure.

**Source gaps (unverified until text copies of the rulebooks are supplied).** The holding and break procedure, the current
edition of the ABC unified rules (S21 and S22 are not confirmed current), the World Boxing amateur rules (round counts,
standing count, what seconds may do) and the ropes section of the AIBA manual S3 are unverified. A text copy is needed
before slice F13 (ropes), F14 (clinch) and F17 (corner). Until then these are game rules and tips must say so.

### Claims reviewed (boxing-consultant; verdicts applied)
1. Clinch break procedure (F14): holding a foul and breaks sourced [S22]; step-back and no-hit-on-break unverified, labelled.
2. Body drain of stamina and footwork (F11): not sourced, now a labelled game effect; hands-down link kept [S1][S2].
3. Swollen eye and vision, corner swelling care (F19, F17): not sourced, now labelled game effects.
4. Ropes: fewer escape angles, pivot as taught escape (F13): softened to design intent; S3 section to be read.
5. Knockdown procedure (F16): neutral corner, eight count sourced [S21][S22]; three-knockdown rule relabelled as a game rule.
6. Round structure (F10): 3-minute rounds, 1-minute rests sourced [S21]; round counts not stated as a rule.
7. Missed power punches and counters (F4): supported [S19][S2][S3][S25]; the extra Recovery is an abstraction.
8. Reach and style contrast (F3, F12): reach [S26] association only; style labels and slip-step closing are design intent.
9. Fatigue (F1): force loss only [S23][S24]; speed claim dropped; penalties labelled exaggerated.
10. Ten-point scoring and knockdown deductions (F10): supported [S21][S22]; floor added; `evenMargin` set to 0.
11. Corner work (F17): chief second and 1-minute rest sourced [S22][S21]; the rest are game rules.

## Out of scope
- Any code, scene or test in task #46. Building any slice without its own task and G2.
- A 2-D ring (depth axis), circling, lateral footwork, switching sides; a modelled referee figure or voice; judges' cards
  shown in detail; doctor stoppages and cuts/bleeding; fouls and point deductions other than knockdowns.
- Free, replay or first-person cameras; full over-the-shoulder angles (beyond `chase.maxYawDeg`) unless the client
  picks Q1-B.
- Difficulty levels, career, settings menu, rebinding, gamepad, save data (unchanged roadmap skips).
- Any external asset: crowd, corner, stool, swelling and audio are primitives, shaders and synthesised sound.

## Resolved questions
All seven were answered by the client at G2 (2026-12-17), each as recommended.
- Q1 (camera vs the "Camera: side-on" decision, 2026-11-21): **option A.** Side-on stays the base; Pocket is side-on
  (just closer); Chase is a bounded three-quarter angle (yaw <= 30 deg, <= 2.5 s, screen sides never swap, off on narrow
  windows); low angle and cutaways only while the fight is paused; one data flag turns all layers off. (B, a true
  over-the-shoulder chase, and C, no Chase, were not chosen.)
- Q2 (reverses #16 G2 declines): **accept.** Pocket revives declined extra X1 (gap zoom) as a discrete state with
  hysteresis; impact shake revives declined X3 as a pocket-only, <= 3 cm, no-roll shake.
- Q3 (round format): **3 rounds of 90 s** (about 5 min with corners, pillar 3).
- Q4 (stats become live): **yes.** Reach, power, chin and stamina change play with small per-point effects; speed and
  defense stay display-only for now.
- Q5 (milestones): **add M3 "Full Bout"** to docs/roadmap.md for slices F10 to F21 (the Producer edits the roadmap).
- Q6 (rule changes to shipped moves): **accept both.** Missed power punches get longer Recovery (jab exempt); hit-stop
  pauses the round clock.
- Q7 (the surge "waking the beast"): **symmetric (both boxers) with `surge.enabled` as a switch**, built in slice F15 and
  judged at the F15 playtest (G3). If it still feels like landing is punished, ship F15 with `enabled` false or CPU-only
  (`symmetric` false).

Follow-ups for other roles (unchanged):
For the Producer: existing specs need amendments when their slice lands: dynamic-fight-camera.md (yaw allowed in
Chase only; X1/X3), ai-opponent.md (AI uses counters, clinch, pivot, escalation), player-controls.md (F, R),
punch-variety-and-pace.md (whiff Recovery). The roadmap M1 skip-list still lists hooks, uppercuts and body shots,
which are shipped.
For boxing-consultant: the 11 claims were reviewed (verdicts applied above); before slices F13, F14 and F17, re-check
holding/break, ropes and corner against text copies of S16, S3 and S20 (see Source gaps).
For tech-artist (M2+): pocket and chase framing, crowd/corner primitives, vignette and swelling shaders, rim tint,
synthesised audio.

## Playtest checklist
Five things the client checks by hand at each slice's G3 (each slice keeps the items that apply to it).
1. Walk in until you trade hooks: the camera eases closer (never snaps), stays side-on, and backing out returns it after a moment, with no flicker if you hover at the edge.
2. Miss a few big hooks on purpose: the CPU punishes you with "Counter!" hits, while patient jabs and slip-counters work much better than mashing.
3. Get driven to the end of the ring: you feel trapped (guard drains faster), and either F (clinch, then "BREAK") or R (pivot) gets you back to the middle.
4. Over three rounds your boxer visibly tires (guard drops, heavier breathing) and swelling shows at the corner check; the corner restores some of it and Enter skips it.
5. Get knocked down: the camera drops low, the count runs, pressing S on the pulse gets you up (mashing does not), and the camera rises with you.

## Phased slicing
Ordered. Each slice is one task: about 400 lines of diff, at most 3 systems, and it owns the ACs listed. "Types" follow
docs/process/routing.md. "BC" = boxing-consultant needed, "TA" = tech-artist needed (M2+ only).
Milestones (Q5, client G2 2026-12-17): F1 to F4 are M1, F5 to F9 are M2, and the 12 slices F10 to F21 are all assigned to the
new **M3 "Full Bout"** (the Producer adds M3 to docs/roadmap.md). Slices F5 (shake) and F6 (Pocket) re-open the declined
#16 extras X3 and X1 with the client's G2 approval (Q2).
| # | Slice | Type | Parts | Depends on | Milestone | TA | BC | Systems (max 3) | ACs |
|---|---|---|---|---|---|---|---|---|---|
| F1 | Stamina core and condition | New combat mechanic | 4 | — | M1 (roadmap item) | no | yes (9) | Core stamina; Bout/fighter costs; HUD bar | AC1, AC33, AC34 |
| F2 | Health, wear, KO and points decision (one round) | New combat mechanic | 3, 4 | F1 | M1 (roadmap item) | no | yes (10) | Core health; Bout end + scoring; HUD/end text | AC1, AC28, AC34, AC41 (single round) |
| F3 | Range bands and live reach | New combat mechanic | 2 | — | M1 | no | yes (8) | Core band; reach from stats; AI engage check | AC1, AC12, AC13 |
| F4 | Overcommit and counters | New combat mechanic | 3 | F2 | M1 | no | yes (7) | Core whiff/counter; fighter Recovery; banner | AC1, AC21, AC22, AC23 |
| F5 | Impact: hit-stop, exchange, shake (re-opens declined #16 extra X3, client G2 2026-12-17), cue events | New combat mechanic | 3 | F3, F4 | M2 | yes | no | Core hit-stop + events; camera shake; adapter | AC2, AC29, AC30, AC31, AC32 |
| F6 | Camera framing: context input, Mid/Pocket (Pocket re-opens declined #16 extra X1 gap zoom, client G2 2026-12-17) | Visual feature | 1 | F3 | M2 | yes | no | camera rig; camera tuning; adapter | AC2, AC3, AC4, AC5, AC6, AC7 |
| F7 | Chase camera layer (after Q1) | Visual feature | 1 | F6 | M2 | yes | no | camera rig; retreat tracker; tests | AC6, AC7, AC8, AC9, AC10 |
| F8 | Fatigue and damage sensory visuals | Visual feature | 4 | F1, F2 | M2 | yes | no | cue functions; animator/footwork; shader | AC2, AC44 |
| F9 | Synthesised audio cues | Visual feature | 3, 4 | F5 | M2 | yes | no | audio synth; cue player; crowd bed | AC2, AC30 (S/P) |
| F10 | Multiple rounds, per-round scoring, escalation | New combat mechanic | 4 | F2 | M3 Full Bout | no | yes (6, 10) | BoutFlow; scoring; AI escalation | AC41, AC43 |
| F11 | Body work effects and guard drop (small, optional) | New combat mechanic | 3 | F1, F2 | M3 Full Bout (body shots are on the M1 skip-list though #24 shipped targeting) | no | yes (2; done, labelled game effect) | Core body damage; fighter speed/guard; tests | AC27, AC48 |
| F12 | Stopping jab and slip-step | New combat mechanic | 2 | F3 | M3 Full Bout | no | yes (8) | fighter walk; Bout events; tests | AC14, AC15 |
| F13 | Ropes, pinned, pivot-out (R) | New combat mechanic | 2 | F1, F3 | M3 Full Bout | no | yes (4; needs S3 text copy first) | Core rope state; pivot move; input | AC16, AC17, AC18 |
| F14 | Clinch (F) | New combat mechanic | 2 | F1, F3 | M3 Full Bout | if visual | yes (1; needs S16/S20 text copy first) | Core clinch; Bout/fighter lock; pose | AC19, AC20 |
| F15 | Momentum, fury and telegraphed surge (after Q7) | New combat mechanic | 3 | F2, F4 | M3 Full Bout | no | no | Core momentum; fury and surge; AI hooks | AC24, AC25, AC26, AC47 |
| F16 | Knockdown, count, get-up (forgiving every round) | New combat mechanic | 4 | F2, F10 | M3 Full Bout | if visual | yes (5; done, mercy rule is a game rule) | Core knockdown; BoutFlow pause; get-up input/pose | AC38, AC39, AC40, AC45, AC46 |
| F17 | Corner between rounds | New combat mechanic | 4 | F10 | M3 Full Bout | yes | yes (11; World Boxing text copy first) | Corner recovery; corner scene primitives; advice line | AC42 |
| F18 | Knockdown and cutaway cameras | Visual feature | 1 | F6, F16, F17 | M3 Full Bout | yes | no | camera rig; cutaway shots; tests | AC6, AC11 |
| F19 | Eye swelling and partial vision | New combat mechanic | 4 | F2, F17 | M3 Full Bout | yes | yes (3) | Core swelling; AI tell/defence; vignette | AC35 |
| F20 | Composure and heart (second wind) | New combat mechanic | 3, 4 | F4, F15 | M3 Full Bout | no | no | Core composure; heart; cue event | AC36, AC37 |
| F21 | AI tactics: counters, clinch, pivot, surge use | New combat mechanic | 2, 3 | F4, F13, F14, F15 | M3 Full Bout | no | yes (4, 7; done, F13/F14 text re-check) | AiBrain; ai-opponent.json; tests | AC23, AC45 (re-run) |
Each mechanic slice ships with a minimal CPU use of its mechanic only where an AC needs it; richer CPU behaviour is F21.
