# Spec: Landed punches part the guard (X3) and flash on impact (X1)

Status: APPROVED (G2, client, 2026-12-06; build both X3 and X1)   Issue: #22   Builds on: docs/specs/punch-contact.md (#21, extras X1 and X3) and docs/specs/head-body-punches.md (#24)

G2 of #21 (client): build X3 (the struck boxer's guard opens on a hit) and X1 (a small impact puff), in this follow-up with its own spec and gates.

## Goal
When the player's punch is going to land, the opponent's raised guard parts just before the glove arrives, so the attacking glove goes between, over or under the gloves and never through them. On the contact tick a small flash made of code primitives marks where the glove landed. Both are animation only. The fight is unchanged, and the hit reads more clearly (vision pillar 1) with no external asset (pillar 2).

## Player story
As a player, I want my landed punch to go through an opening in the opponent's guard and to flash briefly where it hits, so that a clean hit looks clean and I can see it land at a glance.

## Controls
| Action | Key | Notes |
|---|---|---|
| (none) | - | No new action or key, and no key changes. Uses the existing jab (J), cross (K) and body (hold L). Nothing to check against docs/kb/input-map.md. |

## What exists today (baseline)
- `PlayerFighter` latches `Target` (Head or Body) and `PunchWillLand` on startup tick 1 of a jab or cross. A short head miss has `PunchInReach` true but `PunchWillLand` false. `Contact` is set on the first Active tick of a landing punch. `FightController` raises `ContactLanded(kind)` and, while `HitReactionSwitch` is on, `ImpactLanded(ContactImpact)` with the struck part on that tick.
- `OpponentController` runs before `FightController` (`ProcessPhysicsPriority = -1`), so anything it learns from the player's tick shows one tick later. The hit reaction already has this one tick of latency.
- The opponent never guards or punches. Its arms are posed by `FighterAnimator.PoseArm` at `pose.Guard = 0` (the idle guard, gloves at about 0.84 H, about 0.22 H in front of the root, close to the centre line). They ride the upper body when the reaction leans and rocks it. The struck surface (`StruckPose`, `BodySurface`) is head, neck and torso only. The arms are not part of it.
- Punch blend (`PoseBlend`): linear 1/startup to 1 through Startup, 1 through Active, linear back down through Recovery.

## Design (3 systems)
1. **Core logic and data (`src/Core`, no Godot; class names are the developer's call).**
   (a) `GuardOpen`: a per-struck-boxer state with two channels, `HeadOpen` and `BodyOpen` (each 0 to 1). It has `Open(kind, part)` and `Step(attackerInLandingPunch)`, and is described under Behaviour A.
   (b) A pure guard-open arm offset. Given one arm's rest geometry (`ArmRest`, the same as the attacker's), the two channel amounts, the tuning, the struck boxer's H and W and the arm's side, it returns the wrist target and elbow hint, then the solved elbow, wrist and glove centre (`TwoBoneArm.Solve`, built limb lengths, elbow nearest the hint) in the struck boxer's local frame.
   (c) `ImpactPuff`: the scale curve, the lifetime and the ray directions (Behaviour B).
   (d) Parsing and validation of the new `guardOpen` and `puff` blocks in `HitReactionTuning`.
2. **Opponent arm posing (`game/`).** `FighterAnimator.Apply` gets one more optional input, the guard-open amounts (with the tuning). `PoseArm` adds the Core offsets to the wrist target and elbow hint and runs the arm solve whenever an amount is above 0. With the amounts at 0 or absent, the output is exactly today's, and the early `Restore` check treats a non-zero amount like a reaction. `OpponentController` owns a `GuardOpen`. It calls `Open` when the fight controller reports a landing punch start, and `Step` once per physics tick, in every footwork branch (also with `FootworkSwitch.Enabled` false).
3. **Fight controller and effect node (`game/`).** `FightController` reports a landing punch start: on the tick a Jab or Cross starts (Startup, `PhaseFrame` 1, including the one-two and slip cancels) with `PunchWillLand` true, it reports the kind and `Target`. It also exposes whether the player is in a landing punch this tick (state Jab or Cross and `PunchWillLand`). On the tick it raises `ImpactLanded`, it spawns one `ImpactPuff` node at the punching glove's front point. The puff node builds its meshes and material in code, scales itself each physics tick from the Core curve, and frees itself.

A new global switch `ImpactExtrasSwitch.Enabled` (default true; like `HitReactionSwitch`) turns X1 and X3 off together. They also stay off whenever `HitReactionSwitch.Enabled` is false. The smoke uses it to compare runs.

**Size estimate (for the Producer).** About 330 to 380 production lines (Core about 200 including parsing, adapters about 150) plus about 250 to 300 test lines. The whole diff will probably pass about 400 lines, inside the 3 systems above. Cut order if needed: (1) drop the rays from the puff, keeping the sphere only (about 20 lines); (2) split X1 into its own PR after X3 (X1 is independent: Core curve, puff node, spawn call, AC10 to AC13).

## Behaviour

### A. X3: the struck guard parts (struck boxer = the opponent in M1)
- **Which punches:** only a landing punch, meaning a Jab or Cross whose `PunchWillLand` is true on startup tick 1. A far miss and a short head miss never open the guard and never extend an opening (head-body-punches.md "Exposed for #22"). Guard, slips and walking do nothing.
- **Both hands, both stances, both targets:** the opening is the same for the jab and the cross, for either attacking glove and either attacker stance. Both of the struck boxer's arms move, as mirror images of each other. The struck boxer's own stance changes nothing. Only the frame counts depend on the kind (`guardOpen.jab` or `guardOpen.cross`). The direction depends on the struck part:
  - **Head (and Neck) hit, the `guardOpen.head` pose:** each glove moves outward from the centre line by `outwardW` x W, drops by |`upH`| x H, and pulls back by `backH` x H. The elbow hint follows by `elbowOutwardShare` and `elbowUpShare`, so the forearms angle down and out. The attacking glove, which rises toward the face, passes over and between the lowered gloves.
  - **Body (Torso) hit, the `guardOpen.body` pose:** each glove rises by `upH` x H, moves outward by `outwardW` x W and back by `backH` x H. The elbows lift and flare away from the ribs (`elbowOutwardShare`, `elbowUpShare`). The attacking glove, which comes down to the mid body, passes under the gloves and between the elbows.
  - The shoulders do not move. The upper arm, forearm and glove are posed by the two-bone solve with built limb lengths. The opening is applied in the upper-body frame, so it rides the hit reaction's lean and rock back and the idle bounce.
- **Envelope (`GuardOpen`, Core, ticks):**
  - `Open(kind, part)` sets each channel's goal: for Head or Neck, `HeadOpen` goes to 1 and `BodyOpen` to 0; for Torso, the reverse. Each channel rises or falls from its **current** value to its goal over `attackFrames` of that kind with smoothstep. A new `Open` at any moment (rising, open, closing) restarts from the current values, so nothing jumps. A switch between targets in a combo cross-fades: the two channels move with the same smoothstep, so their sum stays 1 and the gloves move smoothly from low to high (or back) without passing through the resting guard.
  - Once the goal is reached, the channels hold while `Step` is told the attacker is in a landing punch. After that, they hold `holdFrames` more ticks, then both fall to exactly 0 over `returnFrames` with smoothstep. The frame counts are those of the last `Open`.
  - No amount is ever below 0 or above 1, and HeadOpen + BodyOpen never exceeds 1.
  - The pose offset is HeadOpen x head offsets + BodyOpen x body offsets.
- **Timing and the one-tick order lag:** the fight controller reports the start on the attacker's startup tick 1. The opponent calls `Open` and takes the first `Step` on its next physics tick, so the first visible opening is on the attacker's startup tick 2. It is fully open on attacker startup tick 1 + `attackFrames`, which the data rule puts at least 2 ticks before the last startup tick (where the glove reaches the surface). It stays open through the contact tick, the Active phase and the whole Recovery (the glove withdraws past open gloves), and closes only after the punch is over. The "in a landing punch" input also lags one tick. That is allowed.
- **Rapid hits:** a one-two (jab cancelled into cross) re-opens from "fully open", so the guard stays open across both hits with no closing and re-opening, and it changes direction only if the targets differ. A punch thrown while the guard is closing re-opens it from where it is. A lone hit opens once and closes once.
- **Not changed:** the struck surface, the plan, the head reach rule, `PunchWillLand`, `Contact`, the reaction, the camera, the opponent's root, legs, head and torso. The opening writes only the struck boxer's upper arms, forearms and gloves, so `StruckPose` and every plan are identical with or without it.
- **Player being struck:** the Core state and the arm offset take the struck boxer's side and its tuning only, and nothing in them is opponent-specific. In M1 only the opponent is wired, because the opponent never punches. A future opponent attack can reuse them for the player.

### B. X1: impact puff
- **When and where:** on the tick `ImpactLanded` is raised (the contact tick of a landing punch; never on a far miss or a short head miss), one puff node is added to the fight scene. It sits at the world position of the punching glove's front point (glove centre plus half its length along the forearm, from the posed glove of that tick). It stays at that world point. It does not follow the glove or the head.
- **Shape:** one low-poly sphere (radius `coreRadiusGloveShare` x the attacker's glove radius) and `rayCount` thin boxes (length `rayLengthGloveShare` x the glove radius, square side `rayThicknessGloveShare` x the glove radius). Each ray starts at the sphere's surface and points outward along the Core ray direction. The directions are unit vectors in the world X-Y plane (the side-on view plane) at angles (k + 0.5) x 360 / rayCount degrees from +X, so no ray points along the punch line.
- **Look:** one flat colour (`puff.color`), unshaded, casts no shadow, and is drawn without a depth test so the glove or head never hides it. No transparency, texture or asset. Built with `SphereMesh`, `BoxMesh` and a `StandardMaterial3D` created in code.
- **Light vs heavy, head vs body:** the cross puff is bigger and lasts longer (`puff.cross` against `puff.jab`, validated cross >= jab). Head and body hits get the same puff.
- **Curve (`ImpactPuff`, Core):** the whole node scales by s(n), where n = 1 on the contact tick. While n <= `growFrames`, s = smoothstep(n / growFrames). After that, s = 1 - smoothstep((n - growFrames) / fadeFrames), until it is exactly 0 at n = growFrames + fadeFrames. On the next tick the node frees itself (`QueueFree`). Each puff is independent. With the shipped data at most one exists at a time (AC12). A restart frees any puff with the fight scene.
- **Not changed:** the camera (the puff is not a camera target), timing, the Contact text, the glove squash, the reaction.

## Known limitations (decided here)
- **Short head miss (#24 Design 4b):** the guard does not open, so a shorter boxer's head punch that falls short can still visibly enter the raised guard. Making it stop on the guard would be a block look, which is defence and out of scope. Offered as extra X5.
- **Opening ticks:** on the attacker's startup ticks 1 to 1 + `attackFrames` the guard is still opening. At root gaps below about 1.04 m the two resting guards already overlap (punch-contact.md "What exists today"). Over those 2 to 5 ticks (0.03 to 0.08 s) the gloves may still overlap a little, bounded by AC6. From fully open to the end of the punch they do not.
- **Upper arms:** the check covers the gloves and forearms, the parts a raised guard puts in a straight punch's path. A body punch at close range may still graze the struck upper arm along the side of the torso (printed by AC6, not failed).
- **The resting guards** of both boxers overlapping at close range without any punch (no opening happens then) stays as it is, as in #21.

## Acceptance criteria
AC1 to AC7 and AC10 to AC12 are xUnit tests in `tests/Core.Tests` using the shipped `hit-reaction.json`, `player-moves.json` and `fighters.json`. Struck arm rest geometry is rebuilt from the roster, as `PunchContactTests.Rest` does, mirrored to the struck boxer's facing at the root gap. AC8, AC9 and AC13 to AC15 are Godot smoke checks (headless, scripted input as in `SmokeFight`, `fight_body` via `Input.ActionPress`) or the playtest. "Every pair", "both stances" and "landing gaps" mean the same as in head-body-punches.md.

**Data (Core)**
- AC1. **Given** the shipped `hit-reaction.json`, **when** parsed, **then** it yields every `guardOpen` and `puff` key with the shipped values, and every existing key is unchanged. **And given** a copy with any one of these faults:
  - a new key missing;
  - `outwardW` outside 0 to 0.5;
  - `head.upH` outside -0.2 to 0, or `body.upH` outside 0 to 0.15;
  - `backH` outside 0 to 0.1;
  - an elbow share outside 0 to 1.5;
  - a frame count that is not a whole number of at least 1 (`holdFrames` at least 0);
  - a non-positive `clearToleranceM` or `openingOverlapM`;
  - `coreRadiusGloveShare` not in (0, 1.5], `rayLengthGloveShare` outside 0 to 3, or `rayThicknessGloveShare` not in (0, 0.5];
  - `rayCount` not a whole number from 0 to 16;
  - a `puff.cross` size or frame count smaller than the jab's;
  - `color` not `#` plus 6 hex digits;

  **when** parsed, **then** it throws and the message names the bad key.

**Guard opening (Core)**
- AC2. **Envelope.** **Given** a closed `GuardOpen` and `Open(Jab, Head)` (separately Cross, and Torso), stepped with "in a landing punch" true for P ticks (P from 0 to 30) and then false, **then** all of the following hold:
  - the goal channel rises from 0 to 1 over `attackFrames` following smoothstep within 1e-9, while the other channel stays 0;
  - it stays 1 while the input is true and for `holdFrames` ticks after it turns false (counted from the later of the rise's end and the input's end);
  - it then falls to exactly 0 over `returnFrames` following smoothstep within 1e-9, and stays 0;
  - every per-tick change is at most 1.5 / frames + 1e-9;
  - no value is ever below 0 or above 1.
- AC3. **Rapid and mixed hits.** **Given** a second `Open` at every tick of a first opening's rise, hold and return, with the same part and with the other part, **then**:
  - no channel jumps: the per-tick change after the second `Open` is at most 1.5 / that kind's `attackFrames` + 1e-9;
  - each channel reaches its new goal exactly `attackFrames` ticks after the second `Open`;
  - HeadOpen + BodyOpen never exceeds 1 + 1e-9, and when the switch starts from fully open (1, 0) it stays 1 within 1e-9 throughout the cross-fade;
  - **and given** a one-two driven by `PlayerFighter` at every punch-contact AC18 spacing (jab then cross, the cross cancelled from jab recovery), with the one-tick lag, **then** the goal channel of the first target never drops below 1 between the jab's full open and the cross's contact tick when both targets are equal.
- AC4. **Timing against the moves.** **Given** `player-moves.json`, **then** 1 + `guardOpen.<kind>.attackFrames` <= `moves.<kind>.startupFrames` - 2 for jab and cross. **And given** a landing jab (separately a cross) driven tick by tick by `PlayerFighter`, with `Open` on startup tick 1 and the first `Step` one tick later, **then**:
  - the amount is 0 on startup tick 1;
  - it is above 0 from startup tick 2;
  - it is exactly 1 on every tick from startup tick 1 + `attackFrames` through the last Recovery tick;
  - it reaches 0 exactly `holdFrames` + `returnFrames` ticks after the first tick the lagged "in a landing punch" input is false.
  - **And** a far-miss punch and a short head miss (head-reach check answering no) produce no `Open`, and they do not extend an opening that is already running.
- AC5. **Arm offset.** **Given** each roster fighter as the struck boxer, both arms, and amounts (HeadOpen, BodyOpen) of (0, 0), (1, 0), (0, 1), (0.5, 0.5) and 20 random pairs with a sum of at most 1, **when** the arm is solved, **then**:
  - at (0, 0) the elbow, wrist and glove centre equal the rest arm exactly;
  - upper arm and forearm lengths equal the built lengths within 1e-6;
  - at (1, 0) and (0, 1) the solved wrist reaches the offset target within 1e-6 (the offsets stay inside the arm's reach for both roster fighters);
  - the left and right results are mirror images in Z within 1e-9;
  - the result does not depend on the struck boxer's stance, the punch kind, the attacking glove or the attacker's stance;
  - at (1, 0) the glove centre is lower than at rest and further from the centre line; at (0, 1) it is higher and further from the centre line, and the elbow is further from the centre line than at rest.
- AC6. **No glove-in-glove (the sweep).** **Given** the landing sweep of head-body-punches.md (every pair, jab and cross, both attacker stances, both targets, every landing gap, a static struck boxer with no reaction and no bounce), with the attacking glove posed every tick exactly as today (plan plus surface clearance) and the struck arms posed with the guard-open amount of that tick (AC4, with the lag), **when** the overlap is measured every tick from startup tick 1 to the last Recovery tick, **then**:
  - **Overlap definition:** the overlap is the punching glove sphere (centre = glove centre, radius = the attacker's `body.gloveRadiusH` x H) against each struck glove sphere (radius `body.gloveRadiusH` x the struck boxer's H) and each struck forearm capsule (elbow to wrist, radius the built forearm radius), measured as the sum of radii minus the distance, and 0 if negative.
  - From the tick the guard is fully open to the last Recovery tick, every overlap is at most `guardOpen.clearToleranceM`.
  - On the opening ticks before that, every overlap is at most (the same pair's overlap at that gap with both boxers in their resting guards and no punch) + `guardOpen.openingOverlapM`.
  - The test prints, per pair and target, the worst overlap in each window and the worst upper-arm overlap (information only, recorded in the PR).
  - If this fails with every value inside the JSON tuning ranges, the developer stops and reports the worst cases (BLOCKED, back to the designer) instead of tuning outside them.
- AC7. **No rule or surface change.** **Given** any guard-open amounts, **when** `PunchContact.Plan`, `HeadReachLimit` and `BodySurface` depths are evaluated for a struck pose, **then** they take no guard-open input and give the same results as before (the existing #21 and #24 sweeps pass untouched). **And** every existing test passes unchanged; `player-moves.json`, `fighters.json`, `footwork.json` and `camera.json` are unchanged.

**Guard opening (smoke or playtest)**
- AC8. **Given** each roster fighter as the opponent, the player in both stances, and a jab, a cross, and a one-two with the targets head-head, head-body and body-head, at `movement.minSeparationM` + `aim.minHeadWindowM` and at the landing limit (head-body-punches.md AC13), **when** every physics tick from the punch's start to the end of its recovery is read from the nodes (reaction and idle bounce running), **then**:
  - from the opponent's fully open tick to the end of the punch, the distance between the player's punching glove node centre and each opponent glove node centre is at least the sum of their built radii minus `guardOpen.clearToleranceM` - 1 cm;
  - the opponent's upper arm and forearm lengths equal the built lengths x 1 within 1e-4 on every tick;
  - the opponent's arm nodes return to their no-hit pose within 1e-4 once `holdFrames` + `returnFrames` ticks have passed after the last punch ended and the reaction is over.
- AC9. **Given** the same scripted fight run with `ImpactExtrasSwitch.Enabled` true and false, **when** compared tick by tick, **then** these are identical: `PlayerFighter` X, State, Phase, PhaseFrame, Contact, `PunchWillLand`, the Contact label, `FightController.LastPlan`, the head reach limit, the opponent's `Struck` pose and `LastReaction`, the camera pose (within 1e-6), and every opponent node except the upper arms, forearms and gloves (within 1e-6). Only those arm nodes and the puff node differ. **And** with the switch false, every node of both boxers equals the run before this feature within 1e-6; **and** a far miss and a short head miss (Anvil on Ghost, between the head reach limit and `reachM`, L not held) leave the opponent's arms exactly at their no-hit pose.

**Impact puff (Core)**
- AC10. **Given** `puff.jab` (separately `puff.cross`), **when** s(n) is read for n from 0 to growFrames + fadeFrames + 2, **then**:
  - s(0) = 0;
  - s rises by smoothstep to exactly 1 at n = growFrames, then falls by smoothstep to exactly 0 at n = growFrames + fadeFrames (within 1e-9);
  - s is never above 1 or below 0;
  - the lifetime (growFrames + fadeFrames) is reported, and the puff counts as done for every n above it;
  - every cross size and frame count is at least the jab's.
- AC11. **Given** `rayCount` N from 0 to 16, **when** the ray directions are built, **then** there are exactly N, each of unit length within 1e-9, with Z = 0 exactly, at angles (k + 0.5) x 360 / N degrees from +X within 1e-9, and none is within 360 / (2N) - 1e-9 degrees of the +X or -X axis.
- AC12. **Given** `player-moves.json`, **then**:
  - jab lifetime <= `jab.activeFrames` + `cross.startupFrames` (the earliest cross contact of a one-two, 11 ticks);
  - cross lifetime <= `cross.totalFrames` + `jab.startupFrames` - `cross.startupFrames` (the earliest jab contact after a cross, 24 ticks);
  - both are derived in the test, not typed in.

  So with the shipped data at most one puff exists at any tick.

**Impact puff (smoke or playtest)**
- AC13. **Given** a landing jab, then separately a landing cross, with each target, both stances and both opponents, **when** the contact tick is read, **then**:
  - exactly one node named `ImpactPuff` appears under the fight scene on that physics tick;
  - its position is within 1 cm of the player's punching glove node's front point on that tick;
  - its sphere radius and ray length at full size equal the `puff.<kind>` shares x the attacker's glove radius within 1e-4;
  - its scale on each later tick equals s(n) within 1e-4;
  - its world position never changes;
  - it is gone from the tree by n = lifetime + 1.
- AC14. **Given** a far miss, a short head miss, a guard and a slip (separately, any punch with `ImpactExtrasSwitch` or `HitReactionSwitch` off), **then** no `ImpactPuff` node ever appears; **and** across a full scripted fight the puff node count is never above 1 and is 0 at the end.
- AC15. **Given** a spawned puff, **then**:
  - its meshes are `SphereMesh` and `BoxMesh` created in code;
  - its material is a code-created `StandardMaterial3D` (unshaded, no depth test, no transparency, no shadow casting), with an albedo equal to `puff.color` within 1/255;
  - no mesh, material or texture has a non-empty `ResourcePath`;
  - the camera pose equals the run without the puff within 1e-6.

## Balance values
All tunable numbers live in `data/balance/hit-reaction.json` (two new blocks; the existing file and loader are reused). The current parser ignores unknown blocks, so the shipped file stays loadable before the parser change. The developer adds `guardOpen` and `puff` as required blocks of `HitReactionTuning`; no test builds that record directly.
Pointer: `data/balance/hit-reaction.json` ->
- `guardOpen.head.*` and `guardOpen.body.*`: `outwardW`, `upH`, `backH`, `elbowOutwardShare`, `elbowUpShare` (the open pose per struck part).
- `guardOpen.jab.*` and `guardOpen.cross.*`: `attackFrames`, `holdFrames`, `returnFrames`.
- `guardOpen.clearToleranceM`, `guardOpen.openingOverlapM`: test thresholds (AC6, AC8).
- `puff.jab.*` and `puff.cross.*`: `coreRadiusGloveShare`, `rayLengthGloveShare`, `growFrames`, `fadeFrames`.
- `puff.rayThicknessGloveShare`, `puff.rayCount`, `puff.color`.

The tuning ranges, the data rules (AC4, AC12) and the "report instead of tuning outside the ranges" rule are written in the JSON comments.

Read-only references: `player-moves.json` -> `moves.jab|cross.startupFrames|activeFrames|recoveryFrames`, `movement.minSeparationM`; `fighters.json` -> `body.gloveRadiusH`, `body.armRadiusW`, `look.*`, `ring.*`; `hit-reaction.json` -> `contact.*`, `aim.*`, `reaction.*` (unchanged).

## Boxing notes
- A punch that meets a raised glove is blocked and does not score, and contact on the arms is treated as defence and generally does not score. A scoring punch is a clean hit with the knuckle part of the glove on the head or body [S15]. So a landed glove passing through a raised glove has no real counterpart, and opening the guard is the more faithful look (boxing review of #21).
- Elbows are tucked to cover the ribs, and the elbow block is the taught defence against body punches [S1][S3]. So the body opening, which moves the elbows away from the ribs, shows "the body cover is gone". No allowed source says guards open this way when a punch lands, or that the gloves rise when the body is hit; those two points are game choices (see the abstraction lines). Boxing review of task 22: no allowed source describes a struck guard opening, so X3 is a readability abstraction and must not be described as how real guards react.

GAMEPLAY ABSTRACTION: the struck boxer's guard opens in advance because the game has already decided the punch lands, instead of the punch landing because the defender's guard was beaten or drawn out of place (no allowed source describes a guard opening in response to a landing punch; a punch that meets a raised glove is a block and does not score [S15]) — the M1 opponent has no defence and the Contact rule (root gap) decides the hit, so the look has to follow the rule.
GAMEPLAY ABSTRACTION: one fixed opening per target (both gloves down and apart for a head hit; elbows out and up and gloves up for a body hit), the same for jab and cross and for either hand, instead of the way real guards are lowered by body work or covered by tucked elbows [S1][S2][S3] — readable, small code. The glove-up direction for a body hit has no source and runs against the sourced hands-down tendency [S1][S2]; it keeps the gloves out of the attacking glove's path.
GAMEPLAY ABSTRACTION: the guard stays open until the punch is over and then closes on a fixed timing, instead of a defender choosing when to bring the guard back (not modelled) — the withdrawing glove must not pass through a closing guard.
GAMEPLAY ABSTRACTION: a short flat-coloured flash of primitives marks the contact point, instead of the plain contact that real boxing shows, with no visible flash and a contact lasting only about 0.02 to 0.05 s [S7][S14] — readability at 60 ticks per second. The flash itself makes no claim about real boxing.
GAMEPLAY ABSTRACTION: both guard gloves and elbows move as mirror images and the jab and cross open the guard the same way, instead of any lane-specific response (no allowed source gives one; the manuals treat the lead and rear straights together [S1][S3]) — one pose per target keeps the code and the sweep small.

## Boxing review
Reviewed by boxing-consultant (work/22/boxing-review.md): no real-boxing source for the opening; pose directions are accepted as abstractions. The wording above applies its replacements. Source S17 (voluntary guard drops, not caused by punches) is a negative finding.

## Out of scope
- Any code or tests (this is a spec).
- Blocking, parrying or any defence mechanic; the opponent guarding, punching or stepping; the player being struck (Core is reusable, not wired). Making a short head miss stop on the raised guard (extra X5).
- Any change to fight rules, timing, reach, the Contact decision, the head reach, damage, input or keys; the hit surface (the arms stay outside it); the reaction; the camera; footwork; the HUD and Contact text.
- Sound; any external asset (image, model, font, sound, texture); transparency, shaders, particles (`GPUParticles3D`/`CPUParticles3D`) or any look decision beyond flat primitives (M2+ tech-artist); hit-stop (X2, rejected).
- The resting-guard overlap at close range when no punch is thrown; upper-arm contact on close body punches (printed only).

## QUESTIONS
For the client (through the Producer):
1. (X5, optional) A shorter boxer's head punch that falls short (Anvil on Ghost at a middle distance) still pushes into the opponent's raised gloves, because the guard opens only for punches that land. Should a later task make such a punch stop on the gloves (a "blocked" look)? It is defence-flavoured, so it is not in this task. Default: not built, no action needed now.

For boxing-consultant: done (see Boxing review).
For tech-artist: none (M1; flat primitives only).
For the developer (no client answer needed):
- `OpponentController` must pass the guard-open amounts in every branch, including the footwork-off branch and the "reaction just ended" restore branch, and must reset the state on restart.
- The puff position comes from the posed glove node on the contact tick (after `Apply`), or from the same Core pose the animator used.
- Name the puff node `ImpactPuff` and add it under the fight scene root (not under a boxer) so the smoke can find it.
- AC6 reuses the `PunchContactTests` sweep helpers; the forearm radius must match `FighterBuilder`.

## Playtest checklist
Five things the client checks by hand at G3.
1. Pick the same boxer for both sides. Walk in close (D) and jab to the head (J, L not held). Just before your glove lands, the opponent's gloves drop a little and move apart. Your glove goes over and between them to the face, never inside a glove. After the punch they come back up to guard smoothly. Try the cross (K) too.
2. Hold L and throw a body jab, then a body cross. Just before each lands, the opponent's elbows lift and swing out from the ribs and the gloves rise a little. Your glove lands on the body without passing through a glove or forearm. The guard then closes smoothly.
3. On every landed punch a small pale flash with short rays pops at the point of contact and disappears in a blink. The cross flash is a bit bigger and lasts a little longer than the jab's. Head and body flashes look the same. No flash appears when you punch from too far away, or when Anvil's head jab falls short of Ghost's face.
4. Throw a one-two (J then K about a quarter second later), once head-head and once head then body (hold L for the K). The opponent's guard stays open between the two hits with no close-and-reopen flicker. When the targets differ, the gloves move smoothly from low to high. After the last hit the guard closes once. Each landed punch gets its own flash.
5. Nothing else changed. The "Contact" text, the camera push-in, punch timing and the opponent's feet behave as before. Try the other stance and the other boxer. Guard (S) and slips (Q, E) are unchanged, and a punch from too far away leaves the opponent's guard untouched.
