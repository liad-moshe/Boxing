# Spec: Head and body punches, chosen by the player

Status: APPROVED by the client at G2 (2026-12-04)   Issue: #24   Boxing review: work/24/boxing-review.md, docs/boxing/body-punches.md

G2 decisions (client, 2026-12-04): (1) the body target is chosen by **holding L** while pressing J or K (not held = head); (2) extra E1 is **not built**, so the Contact text stays unchanged (`Contact: Jab` / `Contact: Cross`). E2, E3 and E4 stay unbuilt as listed below. The amendments to docs/specs/punch-contact.md and docs/specs/player-controls.md listed below have been applied.

Builds on docs/specs/punch-contact.md (APPROVED, #21) and docs/specs/player-controls.md (#10/#12). Must land before follow-up #22 (X3 guard opening, X1 impact puff), which reads the struck part this spec exposes.

## Goal
The player decides, for every jab and cross, whether it goes to the head or to the body. The glove travels to that target on the opponent, and the opponent's existing hit reaction follows the chosen target instead of the boxers' heights. Today a punch has a fixed height, so with equal heights every landed punch hits the chest and the head is never hit (PR #23 playtest). This makes the outcome of a punch the player's own readable choice (vision pillar 1), with nothing but code-built visuals (pillar 2).

**Heads-up on realism (boxing review):** both straights really do go to the body [S1][S3], so the choice is faithful. But the game shows a body punch by **angling the arm and glove down**, with no knee bend. Real technique is the opposite: the boxer bends the knees so the shoulders come level with the target and keeps the arm square, avoiding a downward path [S1][S3]. A boxing-aware player will notice the arm angle. The faithful fix is extra E2 (the attacker dips for a body punch), listed below and left out of this task on purpose to keep footwork and posture untouched (it would be a fourth system).

## Player story
As a player, I want to throw my jab and my cross either to the opponent's head or to its body, and see the glove land where I aimed and the opponent react to that kind of hit, so that I control the punch and can read what happened.

## Controls
| Action | Key | Notes |
|---|---|---|
| fight_body (new) | L (physical key), **held** | Hold L while pressing J or K to aim that punch at the body. Not held = head (the default). L alone does nothing: no move, no walk, no guard. One key, physical keycode, defined in project.godot `[input]` like the other fight_* actions. |
| fight_jab | J | Unchanged: jab with the lead hand. Its target is read on the tick it starts. |
| fight_cross | K | Unchanged: cross with the rear hand. Its target is read on the tick it starts. |

Every other key is unchanged (A / D, S, Q / E, Escape). There are no gamepad bindings today and none are added.

**Why hold L (mnemonic: L = "low"):** one extra key, the existing J / K keep their meaning (and now go to the head, which fixes the reported problem with no new learning), the body choice is made by the same hand on the neighbouring key (index on J, middle on K, ring finger rests on L), and a body shot can be mixed into a combo at any moment (jab to the head, then hold L for a cross to the body) without remembering a mode.

**Alternatives rejected:**
- *Toggle key (press L to switch Head/Body, stays until pressed again):* the player must remember a mode and press twice to throw one body shot inside head combos; the indicator would carry the whole burden.
- *Four punch keys (two for head, two for body, e.g. U / I or N / M):* more keys to learn; the client already rejected a 4-key punch layout in #12.
- *Space as the modifier:* the fight forbids Space (player-controls AC22, checked by the smoke `Smoke.CheckInputMap`), and Godot's built-in `ui_accept` uses it.
- *W as the modifier:* the left hand already walks, guards and slips, and W reads as "up", the opposite of body.
- *Guard (S) or walk keys (A / D) as the modifier:* guard held ignores punches by rule; A / D walk.

**No clash with docs/kb/input-map.md:** L is not bound to any action today and is listed as free in player-controls.md ("W, L, U, I, O, Space stay free"). kb-keeper adds the fight_body row (handler `FightController._PhysicsProcess`, held, IsActionPressed).

### On-screen feedback (code only)
- A small HUD label `AimLabel` (default font, same white text with black outline style as the existing labels, smaller than the Contact text), centred at the bottom just above the controls hint. Text: `Target: HEAD` while L is not held, `Target: BODY` while L is held. The BODY text uses a different colour (warm yellow, a code constant) so the switch reads at a glance. It updates on the same physics tick L changes. It shows what the **next** punch would aim at (live L state), not the punch in flight.
- The controls hint gains one entry: `A / D  move    J  jab    K  cross    L  body (hold)    S  guard (hold)    Q / E  slip left / right    Esc  menu`.
- The Contact text is unchanged (`Contact: Jab` / `Contact: Cross`); naming the target in it is offered as extra E1.

## What exists today (baseline for the developer)
- `FighterInput` carries the fight keys for one tick; `PlayerFighter` decides state, phase and `Contact` (root-gap rule), and `PunchWillLand`.
- `PunchContact.Plan` (src/Core) starts from the glove's resting height and asks `BodySurface.Strike` which part (Head, Neck, Torso) overlaps that height; the glove then travels straight forward in its own lane at that height (`Pose`: wrist offset is forward travel only). With equal heights this is always the Torso. The plan's `Part` is passed by `FightController.LandedPunchLook` into `ContactImpact` and on to `OpponentController` / `HitReaction.Register`, where Head and Neck use head share 1 and Torso uses `reaction.bodyHitHeadShare`.
- A punch that will not land is posed as before #21 (fixed `visual.punchExtendH` forward, no arm solve).

## Design (where the choice plugs in)
Three systems, as #21: (1) Core rules and geometry, (2) the player's animator pose input, (3) the fight controller (input, HUD, plan call). `HitReaction`, `OpponentController`, the camera and footwork are not changed.

1. **Target value (Core).** A new enum `PunchTarget { Head, Body }` (name is the developer's call). `FighterInput` gains `BodyHeld` (level, like `GuardHeld`) as an **optional parameter defaulting to false**, so every existing `FighterInput` construction (tests, smoke, a future opponent) compiles unchanged and means Head. `PlayerFighter` gains a read-only `Target` (`PunchTarget?`): on the tick a Jab or Cross starts (from Idle, from the one-two cancel, or from a slip-recovery cancel) it latches `BodyHeld ? Body : Head` from that tick's input, keeps it for every tick of that punch, and is null whenever the state is not Jab or Cross. `Target` changes no rule: state, phase, timing, X, `Contact` and `PunchWillLand` are identical whatever `BodyHeld` is.
2. **Struck part from the target (Core).** For the player's punches the struck part is no longer picked by geometry: Head target -> `StruckPart.Head`; Body target -> `StruckPart.Torso`. `Neck` is never produced by a player punch any more (it stays in the enum and in `HitReaction` so shared code and its tests still work). `BodySurface` gains a read-only helper giving a part's posed height span (low, high) and the aim height for a target (below); `Strike` may stay for tests but `Plan` no longer uses it to choose the part.
3. **Aim height (Core).** The glove centre aims at a height on the struck boxer's posed surface (bounce and running reaction included, re-read every tick as today): Head = chin + `aim.headHeightShare` x head span; Body = torso bottom + `aim.bodyHeightShare` x torso span. **Legal height:** the torso part's bottom is the bottom of the drawn waistband, but the real legal limit is the top of the hip line, not the trunks' waistband [S16][S15][S1]; so the Body glove must stay clear above that bottom: its lowest point (centre minus `fighters.json` `body.gloveRadiusH` x the attacker's H, squash included) is at or above the torso part's bottom on every tick, in the fallback and under a running reaction. Numbers (checked against `fighters.json`: torso span 0.3 H of the struck boxer, glove radius 0.075 H of the attacker): the worst pair is Ghost's glove (r = 0.149 m) on Anvil's torso (span 0.513 m); at share 0.4 its lowest point is about 5.7 cm above the torso bottom, at 0.45 (shipped) about 8.2 cm, at 0.3 only about 0.5 cm, which is why the body share's range starts at 0.4. `PunchContact.Plan` takes the target, adds a **vertical** wrist offset to the glove's path (the glove moves from its rest point toward the aim height while it travels forward; the lateral lane is unchanged), and solves the forward reach exactly as today: the same four reach tiers in the same order and with the same caps (shoulder drive and cross turn, elbow straightening, lean up to `contact.leanInMaxDeg`, stretch up to `contact.maxArmStretch`), the same touch and penetration tolerances, the depth now read from the **target part** at the glove centre's final height. The vertical offset scales with the existing pose blend, like travel, lean and stretch (no new timing). **Fallback:** if at the preferred aim height the plan would be capped (cannot touch), the aim height slides toward the attacker's resting glove height, staying inside the target part's posed height span, to the first height where it touches (for the Body target the slide only goes **upward**, because the resting glove is higher than the body aim, and never below the preferred aim height; nobody may add a downward slide toward the belt line [S16]); if it still cannot touch anywhere in the span, the glove stops at the caps short of the surface (never inside it), with the shortfall bounded by `aim.maxShortfallM` (AC7). The plan's `Part` is always the target part, also when capped.
4. **Missed punch (adapter + Core helper).** A punch with `PunchWillLand` false is posed as today (forward `visual.punchExtendH`, no arm solve), plus a vertical glove offset toward the aim height it would have used (computed against the opponent's current pose), clamped to plus or minus `aim.missMaxOffsetH` x the attacker's H, scaled by the blend (it only moves from the rest height toward the aim, so a body miss never ends below the legal-height aim either). So a body jab out of range visibly goes low and a head jab visibly goes high. No reaction, no squash, no Contact text, as today.
5. **Adapter.** `FightController._PhysicsProcess` reads `fight_body` with `IsActionPressed` into `BodyHeld`, passes `Fighter.Target` to the plan (and to the miss pose), raises `ImpactLanded` with the plan's part exactly as today, and updates `AimLabel`. `FighterAnimator` applies the vertical offset of the plan (already via the solved wrist) or of the miss pose. With `HitReactionSwitch.Enabled` false everything is posed exactly as today (no plan, no vertical aim), so the smoke's on/off comparisons keep working; `Target` is still latched in Core.

### Exposed for #22 (X3 guard opening, X1 impact puff)
- `PlayerFighter.Target`: the chosen target from startup tick 1 of the punch (X3 must start opening the guard before the contact tick).
- `PunchPlan.Part` every tick of a landing punch, and `ContactImpact.Part` on the contact tick: `Head` or `Torso`, always equal to the target.
- The glove's planned end point (centre and front) on the struck part is already computable from the plan (`PunchContact.GloveCentre` / `GloveFront`); X1 will place its puff there.

## Behaviour
### A. Choosing
- Not holding L when J or K starts a punch -> Head. Holding L on that tick -> Body. Pressing L and J on the same tick counts as held (the level is read in the same tick as the press).
- Pressing or releasing L during a punch does not change that punch. The next punch reads L again on its own start tick, so a one-two can be head-head, head-body, body-head or body-body.
- L held while guarding, slipping or walking does nothing; punches stay ignored while guarding as today.
- The target does not depend on stance; the lead glove (jab) or rear glove (cross) of that stance travels, as today.

### B. The glove goes to the target
- Landing punch: the glove centre ends at the aim height on the chosen part (or the slid height of the fallback), its front point on that part's surface within `contact.touchToleranceM`, never inside any part of the struck boxer by more than `contact.penetrationToleranceM`, on every tick, exactly the #21 contract with the target replacing the geometric choice. The glove squash, the arm solve with built limb lengths and the tier order are unchanged.
- Equal heights: a head punch hits the head and a body punch hits the torso (the reported bug is fixed). Tall against short and short against tall: the same; the glove reaches up or down to the chosen part.
- The opponent's raised guard gloves and tucked arms are still not part of the surface (known limitation of #21, now also for body punches passing the elbows); follow-up #22 X3 addresses it.

### C. The opponent reacts to the target (what changes and what stays)
- **Changes:** the struck part given to the reaction is the player's target (Head -> Head, Body -> Torso) instead of the part found at the glove's fixed height.
- **Stays:** everything else in punch-contact.md section B: a Head hit uses head share 1 (head tips back and turns away), a Body hit uses `reaction.bodyHitHeadShare` for the head channels; torso lean and rock back are the same for both; jab and cross peaks, envelopes, stacking (a head hit and a body hit in one combo stack per channel with their own head shares), the cap, the one-tick latency, feet, legs and root never moving. No value in `reaction.*` changes.

### D. Not changed (hard rule)
Fight rules, timings, reach (the same for head and body), the Contact decision and text, cancels, walk speed, bounds, damage (none exists; nothing is added), the opponent (no AI, no attack, no input; it needs no target value because it never punches; a future opponent attack gets Head by the `BodyHeld` default until its own spec says otherwise), `HitReaction`, `OpponentController`, the camera (its push-in listens to `ContactLanded(kind)` only, so it is identical for head and body), footwork, every data file other than the new `aim` block.

## Acceptance criteria
AC1 to AC10 are xUnit tests in `tests/Core.Tests` using the shipped `hit-reaction.json`, `player-moves.json` and `fighters.json` (Core). AC11 to AC16 are Godot smoke-scene checks (headless, scripted input as in `SmokeFight`, setting `fight_body` with `Input.ActionPress` / `ActionRelease`) or the playtest (adapter). "Every pair" means both roster fighters as attacker and as struck boxer, same-fighter pairs included; "both stances" means the attacker in Orthodox and in Southpaw.

**Data (Core)**
- AC1. **Given** the shipped `data/balance/hit-reaction.json`, **when** parsed, **then** it yields the `aim` keys `headHeightShare`, `bodyHeightShare`, `heightToleranceM`, `minHeadBodyGapM`, `maxShortfallM`, `missMaxOffsetH` with the shipped values and all existing keys unchanged; **and given** a copy with one of them missing, a share not strictly between 0 and 1, or a non-positive tolerance, gap, shortfall or miss offset, **when** parsed, **then** it throws and the message names the bad key.

**Choosing the target (Core)**
- AC2. **Given** an Idle `PlayerFighter`, **when** Jab (separately Cross) is pressed with `BodyHeld` false, **then** `Target` is Head on every tick of the punch; **with** `BodyHeld` true on the press tick only, **then** `Target` is Body on every tick; **when** `BodyHeld` flips on any later tick of the punch, **then** `Target` does not change; **and** `Target` is null on every tick whose state is not Jab or Cross (Idle, GuardRaising, Guarding, both slips).
- AC3. **Given** a Jab with Target Head cancelled from its Recovery into a Cross with `BodyHeld` true on the cancel tick, **then** the Cross has Target Body (and the reverse: Body jab, Head cross); **and given** a slip whose Recovery is cancelled into a Jab or Cross, **then** that punch latches `BodyHeld` of the cancel tick.
- AC4. **Given** any scripted input sequence (walk in, jab, cross, one-two, slip cancels, guard, a miss, L held and released at random ticks), **when** it is run once with `BodyHeld` as scripted and once with `BodyHeld` always false, **then** `X`, `State`, `Phase`, `PhaseFrame`, `Contact`, `PunchWillLand`, `IsBlocking` and `IsEvading` are identical on every tick (the target changes no rule); **and** a `FighterInput` built without `BodyHeld` gives Head.

**The glove goes to the target (Core, shipped data, profiles rebuilt from the roster)**
- AC5. **Given** every pair, each punch, both stances, both targets and every root gap from `movement.minSeparationM` to that punch's `reachM` in steps of 0.01 m (static struck boxer, no reaction), **when** the plan is made, **then** its `Part` is Head for the Head target and Torso for the Body target, never Neck and never the other part, in every case (this includes equal heights, the reported bug).
- AC6. **Given** the same sweep, **when** the pose at full blend is read, **then** the glove centre's height lies inside the target part's height span; it is within `aim.heightToleranceM` of the preferred aim height (`aim.headHeightShare` / `aim.bodyHeightShare` of the span) whenever the plan at that height is not capped; it differs from it only in the fallback, and then only toward the attacker's resting glove height; **and** for each pair, punch, stance and gap the Head-target glove centre is higher than the Body-target glove centre by at least `aim.minHeadBodyGapM`; **and (legal height)** for the Body target, at every tick of the punch (startup to recovery, squash included), in the fallback and with a surface displaced by a running reaction (up to `reaction.maxHeadDisplacementM`), the glove's lowest point (centre height minus `body.gloveRadiusH` x the attacker's H) is at or above the posed torso part's bottom, for every pair, punch, stance and gap; the test prints the smallest such margin per pair (recorded in the PR); **and** the shipped `aim.bodyHeightShare` is within 0.4 to 0.6 (pinned by a test, as the lean cap is) and no Body-target fallback glove centre is ever lower than the preferred body aim height.
- AC7. **Given** the same sweep, **when** the plan is evaluated at every tick of the punch, **then** the punch-contact.md AC4 contract holds for both targets: at the contact tick the glove front is within `contact.touchToleranceM` of the target part's surface, at no tick inside any part by more than `contact.penetrationToleranceM`, reach tiers used in order, lean at most `contact.leanInMaxDeg`, stretch at most `contact.maxArmStretch`; **and for the Body target the glove's lowest point stays at or above the torso part's bottom at every tick (AC6 legal height), also at the lean and stretch caps and under the displaced surface**; **except** where the plan is capped, which is allowed only when the attacker is shorter than the struck boxer and the target is Head, and then the glove front is short of the surface by at most `aim.maxShortfallM` and never inside it. The test prints the worst shortfall per pair (recorded in the PR).
- AC8. **Given** a landing punch with either target, **when** the vertical glove offset, travel, lean and stretch are sampled every tick, **then** each follows the existing pose blend times its full value (punch-contact AC6: never above its full value, monotonic in startup, full in active, per-tick change at most the blend's per-tick change times the full value + 1e-9); **and** the punch-contact AC5 limb-length and elbow checks and AC7 (a surface displaced by a running reaction, up to `reaction.maxHeadDisplacementM`) hold for both targets.
- AC9. **Given** a punch with `PunchWillLand` false (gap above its reach) for each target, **when** its miss pose is computed, **then** the forward travel is today's `visual.punchExtendH` x H, the vertical offset at full blend equals (aim height minus resting glove centre height) clamped to plus or minus `aim.missMaxOffsetH` x the attacker's H, scaled by the blend each tick, and a Body-target miss glove centre is never lower than the Body aim height; with the shipped roster the Head-target miss glove ends higher than the Body-target one for every pair.

**Reaction follows the target (Core)**
- AC10. **Given** a landed Jab (separately Cross) with Target Head, **when** the impact is built and the reaction stepped, **then** the impact's part is Head and the peaks are exactly punch-contact AC8's; **with** Target Body, **then** the part is Torso and the peaks are exactly punch-contact AC17's (head channels times `reaction.bodyHitHeadShare`, torso pitch and rock back unscaled); **and** this holds for every pair including the same fighter against itself (equal heights give a Head reaction for a head punch); **and given** a head jab then a body cross stacking (and the reverse), **then** punch-contact AC10's stacking rule holds with each punch's own head share.

**Adapter (smoke or playtest)**
- AC11. **Given** the project is built, **when** project.godot `[input]` is inspected, **then** it has `fight_body` bound to physical L, one key event, not on Escape, Enter, keypad Enter, an arrow key or Space; every other fight and menu action is unchanged; and no other action uses L.
- AC12. **Given** the fight scene, **when** L is not held, **then** `AimLabel` reads `Target: HEAD`; **when** L is pressed (and held), **then** on that physics tick it reads `Target: BODY` in its other colour; **when** released, **then** `Target: HEAD` again; **and** the controls hint is exactly the text in Controls; **and** holding L for 2 seconds alone starts no move and leaves X unchanged.
- AC13. **Given** each roster fighter as the opponent, the player in both stances, at the jab's `reachM` and at `movement.minSeparationM` + 0.1 m, **when** a jab and, in a second run, a cross land with L not held, **then** at the contact tick the punching glove node's front is within `contact.touchToleranceM` + 1 cm of the opponent's head surface and its centre is inside the head's height span, and the opponent's `ImpactLanded` part is Head; **when** the same runs hold L, **then** the same for the torso and the part is Torso; **and** the opponent's head pitch peak on the body hit is `reaction.bodyHitHeadShare` times the head hit's within 1e-4 while torso pitch and rock back are equal. (Where AC7 allows a capped head punch, the touch check uses `aim.maxShortfallM` + 1 cm.)
- AC14. **Given** the same scripted fight run once with L never held and once with L held for every punch, **when** compared tick by tick, **then** `PlayerFighter` X, State, Phase, Contact, the Contact label, the camera pose (within 1e-6) and the opponent root position are identical; only the player's arm and glove and the opponent's reaction size differ.
- AC15. **Given** a missed jab and a missed cross (gap above reach) with and without L, **then** no reaction, no squash and no Contact text appear, and the glove ends visibly higher for the head target than for the body target; **and given** `HitReactionSwitch.Enabled` false, **then** every node transform of both boxers equals the run with L never held within 1e-6 (the aim is part of the switchable look).
- AC16. **Given** a one-two with the jab to the head and the cross to the body (L pressed between them) and the reverse, **when** run in both stances, **then** the jab's glove ends on the head and the cross's on the torso (and the reverse), each punch's `ImpactLanded` part matches its own target, and the reaction stacks (punch-contact AC18 still holds for the head-head case).

## Balance values
New numbers live in `data/balance/hit-reaction.json`, new block `aim` (the file's existing parser and loading are reused; no new file).
Pointer: `data/balance/hit-reaction.json` ->
- `aim.headHeightShare`, `aim.bodyHeightShare`: where the glove centre aims on the head and on the torso, as shares of each part's height span. Tuning ranges: `headHeightShare` 0.3 to 0.6; `bodyHeightShare` **0.4 to 0.6** (boxing review: keeps the body glove clear above the legal limit, see Design 3 and AC6; shipped 0.45).
- `aim.missMaxOffsetH`: cap of the up or down glove move of a missed punch, fraction of the attacker's H.
- `aim.heightToleranceM`, `aim.minHeadBodyGapM`, `aim.maxShortfallM`: test thresholds and the ceiling for the short-attacker head case (AC6, AC7).
Read-only references (unchanged): `hit-reaction.json` -> `contact.*`, `reaction.*` (including `reaction.bodyHitHeadShare`); `player-moves.json` -> `moves.jab|cross.reachM`, `movement.minSeparationM`, `visual.punchExtendH`; `fighters.json` -> `body.*`, `look.*`, `ring.*`.
Tuning order if AC7 fails with the shipped values: (1) `aim.headHeightShare` inside 0.3 to 0.6 and `aim.bodyHeightShare` inside 0.4 to 0.6 (never below 0.4: AC6 legal height); (2) `contact.leanInMaxDeg` up to 20 (its documented ceiling). `contact.maxArmStretch` stays 0.15 and `aim.maxShortfallM` is not raised: if AC7 still fails, the developer stops and reports the worst cases (BLOCKED, back to the designer) instead of tuning past these ranges.

## Boxing notes
Reviewed by boxing-consultant (work/24/boxing-review.md; lasting note docs/boxing/body-punches.md). The sources are coach-education manuals and Association of Boxing Commissions (ABC) rules; the review found no source for some points, which are said so below.
- **Both straights go to both targets.** Real boxers throw a jab to the body (to pull the hands down and open the head) and a straight rear hand to the body (taught as a counter); head and body punches are mixed in combinations. "Every straight can go high or low" and a mixed one-two are faithful [S1][S2][S3].
- **Delivery.** The taught method is a level change: bend the knees so the shoulders come level with the target, arm extended square to the target, avoiding a downward path. Angling the arm down alone is what the manuals tell coaches to avoid ("against the taught technique"; the sources do not use the word fault) [S1][S3]. The target (head or body) is picked before the punch [S1].
- **Body area and legal height.** Solar plexus and liver area are named for body hooks; no allowed source names an area for body straights [S2]. The legal bottom in the professional (ABC) rules is the top of the hip line, hip bone to hip bone, and the trunks' waistband or the navel does not set it; a punch landing completely below is illegal [S16]. Amateur material puts it at a line through the navel and the hip-bone edge, and bans kidney blows and blows to the back [S1][S3]; the ABC scoring zone ends at the navel and hip bones [S15]. That is why this spec keeps the body aim clear above the torso bottom (Design 3, AC6, AC7) and aims at front targets only.
- **Range and timing.** No allowed source gives a different reach or timing for a body punch. Qualitatively it needs the knee bend first and leaves the boxer exposed, so it is withdrawn quickly [S1]; the timing studies do not split head and body [S4][S5][S6][S7]. Same reach and timing is an accepted abstraction (below).
- **Visible reaction to a body straight: not sourced.** Only the tactical effect is sourced: body work makes the opponent lower the hands, then the attacker goes to the head [S1][S2]. Head acceleration and speed studies give magnitudes, not direction [S12][S13]. This spec makes no claim that folding forward, stepping back or a head snap direction is real, and does not call the existing reaction more or less real.
- **Guard.** Elbows are tucked to cover the ribs; the elbow block is the taught defence against body jabs and rear-hand body straights; blows that land on the arms count as defended and generally do not score. How often a straight meets the arms is not sourced, so the text says "can" [S1][S3][S2][S15]. Input for #22 X3: the opening should show the elbows and forearms moving, not only the gloves.
- Jab is the lead hand and cross the rear hand in either stance [S10].

GAMEPLAY ABSTRACTION: the target is a two-way choice latched on one key at punch start instead of the several target heights a boxer picks, set up with feints and mixed through combinations [S1][S2] — readable, low-friction controls.
GAMEPLAY ABSTRACTION: a body punch angles the arm and glove down with no knee bend or level change instead of dropping the shoulders by bending the knees and keeping the arm square to the target [S1][S3] — keeps footwork and posture untouched in M1; the level change is extra E2.
GAMEPLAY ABSTRACTION: head and body punches share reach, timing, cancels and the Contact rule instead of the extra set-up and exposure of a body punch (knee bend first, quick withdrawal) [S1] — no allowed source gives different numbers, and damage and stamina do not exist yet.
GAMEPLAY ABSTRACTION: a body hit reuses the existing reaction (same torso lean and rock back, head moving only by `reaction.bodyHitHeadShare`) instead of a body-specific response (not sourced here; the sourced effect is that the opponent lowers the hands) [S1][S2] — keeps the #21 reaction and its tests; a body-specific reaction is extra E3 and needs its own source search first.
GAMEPLAY ABSTRACTION: the glove keeps its lateral lane (only height changes) and the struck boxer's guard gloves and arms are not part of the hit surface, so a body punch can pass the opponent's elbows instead of often meeting an elbow block [S1][S3][S15][S2] — the M1 opponent has no defence; #22 X3 follows.
GAMEPLAY ABSTRACTION: a shorter boxer at the far end of its reach may stop a few centimetres short (at most `aim.maxShortfallM`) of a much taller boxer's head and the hit still counts instead of needing a clean punch with the knuckle part of the glove, with the boxer closing the distance by stepping in [S15][S9] — the reach rule is root-to-root and longer than the shorter fighter's built arm (see punch-contact.md), and the game has no punch step. Real tactics also attack the body of a taller opponent first and then the head [S2], so this weakest case is where a real boxer would change target.
Removes from punch-contact.md: "the attacker's glove height is fixed per move, so the struck part is picked by geometry instead of the attacker choosing head or body".

## Amendments to docs/specs/punch-contact.md (APPLIED after G2, 2026-12-04)
1. Header: add "Amended by #24 (docs/specs/head-body-punches.md): the struck part is the player's chosen target, not the glove's height."
2. Controls: "None added or changed" -> "None in #21; #24 adds fight_body (L, hold) for the target."
3. Section A, "Struck surface": replace the geometric choice (greatest front depth at the glove's fixed height; the Ghost-hits-head / Anvil-hits-chest examples) with: the struck part is the target part (Head or Torso), the glove centre aims at the `aim` height on it, with the fallback of head-body-punches.md Design 3; the depth is the target part's.
4. Section A, "Which punches" and section B "A punch that does not land": a missed punch is today's pose plus the clamped vertical aim offset (head-body-punches.md Design 4).
5. Section B, "Trigger": the struck part comes from the target; Neck is no longer produced by the player.
6. AC3: replaced by head-body-punches AC5 and AC6 (keep only the profile-versus-mesh 1 cm check).
7. AC4: run for both targets with the vertical aim, with the capped exception of head-body-punches AC7.
8. AC15: a missed punch with the switch on differs from the switch-off run by the vertical aim offset only; with the switch off it is unchanged.
9. AC17: drop the last sentence (Ghost jabs Anvil -> Head, Anvil jabs Ghost -> Torso); replace with head-body-punches AC10.
10. Boxing notes: remove the "glove height fixed per move" GAMEPLAY ABSTRACTION line.
11. Out of scope: "input or key change" -> "input or key change (see #24 for the target key)".
12. Playtest item 1: remove "the taller one gets hit on the face, the shorter one on the chest".

## Amendments to docs/specs/player-controls.md (APPLIED after G2, 2026-12-04)
1. Controls table and AC22: add `fight_body` (L, physical, held); the `[input]` section gains exactly that action; the smoke `Smoke.CheckInputMap` expected list gains it.
2. Controls hint text: the new text in Controls above.
3. Fight model: `FighterInput` gains optional `BodyHeld` (default false); `PlayerFighter` gains `Target`.
4. Out of scope: "body shots" and "new InputMap actions" are no longer out of scope (body jab and body cross only; hooks and uppercuts stay out).

## Optional extras (for G2)
None is built unless the client accepts it.
| # | Idea | Cost / benefit | Decision |
|---|---|---|---|
| E1 | Contact text names the target: `Contact: Jab (Head)` / `Contact: Cross (Body)`. | Small: ContactBanner text and its tests change. Benefit: confirms what landed. Client question 2. | DECLINED by the client at G2 (not built; the Contact text is unchanged) |
| E2 | The attacker dips (knees bend, shoulders drop) for a body punch, arm kept square. | Touches footwork and posture (a fourth system). Benefit: **the realism upgrade**: it is the taught delivery, whereas this task's angled-down arm is the opposite [S1][S3]. | OPEN (default not built; recommended next task) |
| E3 | A body-specific reaction (opponent reacts differently on a body hit than on a head hit). | New reaction channel and data; changes #21 tests. Benefit: head and body hits read very differently. No source for the real reaction yet, so it cannot be justified as realistic; needs a source search first. | OPEN (default not built; later task) |
| E4 | Toggle instead of hold for L. | Trivial code; worse for mixing targets in combos (see Controls). | REJECTED (the client chose hold L at G2) |

## Out of scope
- Damage, health, stamina, scoring, accuracy, or any rule, timing, reach or Contact change; different reach or speed for body punches.
- Opponent AI, attacks, blocking, guard opening (#22 X3), the impact puff (#22 X1), any opponent input or target.
- Hooks, uppercuts, other targets (left / right side of the body, chin versus forehead), lateral aim.
- A level change or knee bend for body punches (E2), a body-specific reaction (E3), naming the target in the Contact text (E1).
- Camera, footwork, slip, guard and stance changes; gamepad bindings, rebinding, a mouse in the fight.
- Any external asset: no image, model, font or sound. Writing code or tests (this is a spec).

## QUESTIONS
For the client (through the Producer): both ANSWERED at G2 (2026-12-04).
1. (Control) Body punches by **holding L** while pressing J or K (not held = head, J and K unchanged). Alternatives: L as a toggle that stays until pressed again, or two extra punch keys for the body. ANSWER: hold L.
2. (E1) Should the Contact text also name the target ("Contact: Cross (Body)")? ANSWER: no. E1 is not built; the Contact text and its tests stay unchanged.
For boxing-consultant: done (work/24/boxing-review.md); both CHANGE items applied (body share range 0.4 to 0.6 plus legal-height checks in AC6 and AC7; playtest item 2 wording). Open source gaps, none blocking: visible body-hit reaction, head-versus-body timing, a real belt-line height as a share of body height.
For tech-artist: none (M1).
For the Producer (size): three systems (Core target and aim geometry with the `aim` parse; the player's animator miss offset; FightController input, HUD label and plan call) plus one project.godot action. `HitReaction`, `OpponentController`, camera and footwork are untouched. Estimate about 120 to 180 production lines and about 200 to 250 lines of tests, so the diff may approach the 400-line line; cut first E1 to E4 (already out), then the miss offset (Design 4, about 25 lines; misses would stay at chin height).
For the developer (no client answer needed): run the AC7 sweep before tuning and record the worst shortfall per pair; `FighterInput.BodyHeld` must be optional so no existing test changes; `Target` is latched in Core even when `HitReactionSwitch` is off.

## Playtest checklist
Five things the client checks by hand at G3.
1. Pick the same boxer for both sides (equal heights). Walk in with D and press J without touching L: the glove lands on the opponent's face and its head snaps back and turns a little. The label at the bottom reads "Target: HEAD".
2. Now hold L (the label turns to "Target: BODY" in a different colour) and press J, then K: each glove goes down to the opponent's chest or mid body (above the waistband) and lands there, never lower than the waistband; the opponent's body leans and rocks back while its head barely moves. Let go of L: the label is back to HEAD.
3. Throw a one-two mixing targets: J without L, then hold L and press K (and the other way round). The jab and the cross each go where you chose, the opponent's reaction builds up across the two hits, and "Contact: Jab" / "Contact: Cross" and the camera push-in appear exactly as before.
4. Pick boxers of different heights (Anvil against Ghost, then Ghost against Anvil): head punches still go to the head and body punches to the body in both match-ups, the arm stays a natural length, and the glove does not sink into the opponent. Also throw from too far away: the punch visibly goes high (no L) or low (L held), and the opponent does not react.
5. Repeat items 1 and 2 with the southpaw stance: the correct glove punches and the targets work the same. Hold L on its own for a few seconds: nothing moves. Guard (S), slips (Q, E) and walking behave as before.
