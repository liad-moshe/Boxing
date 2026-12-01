# Spec: Dynamic fight camera

Status: APPROVED (G2, client, 2026-12-01)   Issue: #16

G2 decisions: the client approved this spec and accepted optional extra X2 (contact punch-in), which is now part of the core spec below. The round clock does NOT wait for the intro (QUESTION 1 resolved as proposed) and `follow.playerShare` stays at its shipped 0.65 (QUESTION 2 resolved as proposed). Extras X1, X3, X4, X5 and X6 are declined.

## Goal
The fight camera stops being a fixed picture. At the start of a match it shows the whole ring, then dollies in quickly to a closer framing to signal "the fight is on". During the fight it follows the human player left and right while still keeping the opponent and part of the ring in view, and it gives a short small push-in each time one of the player's punches lands. This is presentation only: no fight rule, timing, reach, walk speed or balance number changes.

## Player story
As a player, I want the camera to open on the whole ring, punch in when the fight starts, track my boxer as I move and nudge in when my punch lands, so that the fight feels more exciting and less static while I can still read the distance to my opponent.

## Controls
None added or changed. No new action, no re-bound key; docs/kb/input-map.md is unaffected. The fight keys (A / D, J, K, S, Q, E, Esc) behave exactly as today. The player can move and punch from the first tick, including during the intro (the intro does not block input or pause the round clock).

## What exists today (baseline for the developer)
- `game/scripts/Main.cs` builds one `Camera3D` ("Camera", Fov 50, vertical FOV) at (0, 1.6, 7) looking at (0, 0.8, 0), never moved. Those values are recorded in `data/balance/camera.json` -> `baseline`.
- The floor is a 6 m x 6 m box (no ropes or posts yet), centred on the origin.
- Player root X moves in [`movement.minX`, opponent X - `movement.minSeparationM`] (data/balance/player-moves.json). With the shipped roster that is -2.8 to +0.75 m. The opponent root X is fixed at `ring.opponentX` (+1.5 m) in fighters.json (it only bounces in place). The camera rule below takes the opponent's X as an input anyway, so a future moving opponent works unchanged.
- Everything the camera sees is the fight plane (world Z = 0), where both boxers stand.

## Design (3 pieces)
1. **Pure logic, `src/Core`** (unit-tested, no Godot): a camera rig type (name is the developer's call, e.g. `FightCameraRig`) plus a parsed tuning type for `data/balance/camera.json`, plus a small pinhole projection helper used by the tests to answer "is this world point inside the frame". The rig has a `RegisterContact(ContactKind)` entry (the existing `ContactKind` from `PlayerFighter`; `None` is ignored) for the punch-in.
2. **Data:** `data/balance/camera.json` (new, shipped values already written).
3. **Godot adapter, `game/`:** `Main.cs` (or a small `FightCamera` node) builds the `Camera3D`, feeds the rig each rendered frame with `delta`, the player's root X, the opponent's root X and the viewport aspect (width / height), and applies the returned pose. `Main.cs` also builds the floor from `ring.halfWidthM` and `ring.halfDepthM`. The fight runs on the physics tick and the camera on render time, so the adapter calls `RegisterContact` in the physics tick that `Fighter.Contact` is not `None` (same tick as the on-screen "Contact:" text) and the rig applies it on its next `Tick`; it must not be lost or applied twice if physics and render frames do not line up.

### Camera geometry
The camera is always side-on: it sits on +Z at `distance` from the fight plane, at `height`, looks straight along -Z at the point (X, `lookHeight`, 0). Its X equals its look-at X (the view direction never yaws), and there is never any roll. The vertical FOV is `fovDeg` (Godot default), so the visible width at the fight plane is 2 x tan(fovDeg / 2) x distance x aspect. The rig's output (a pose value) is: X, height, lookHeight, distance, fovDeg and the current phase.

### Camera states
The rig is a three-phase machine driven by elapsed time (sum of capped frame deltas):

| State | Entered | Pose | Leaves when |
|---|---|---|---|
| **IntroHold** (intro, zoomed out) | rig created or `Reset()` | `intro.start*` pose (distance, height, lookHeight, fov), X = 0 (ring centre). The whole ring is in frame. The player's moves do not move the camera. | elapsed >= `intro.holdSeconds` |
| **IntroZoom** (intro, zoom-in) | end of hold | Progress u = (elapsed - hold) / `intro.zoomSeconds`, eased by `intro.easing` into e (0..1). distance, height, lookHeight and fov each = start + (end - start) x e. X = followed X x e (see Follow). | u reaches 1 |
| **Follow** | end of zoom | The `intro.end*` pose, X = followed X. Never returns to the intro unless `Reset()` is called. | `Reset()` only |

At the boundaries the pose is continuous (no pop): at the end of the hold e is 0, at the end of the zoom e is exactly 1.

### Follow rule (followed X)
Each frame, with the capped delta dt (`follow.maxFrameDeltaSeconds`):
1. **Raw target** T = `follow.playerShare` x playerX + (1 - `follow.playerShare`) x opponentX. The camera leads toward the opponent on purpose: it follows the player but the opponent and the middle of the ring stay in frame.
2. **Smooth:** S moves toward T by the factor 1 - exp(-dt / `follow.smoothSeconds`) of the remaining distance. S starts equal to T on the rig's first frame (no initial lag or jump). Because the factor is exponential, the result is the same for one 1/30 s step or two 1/60 s steps.
3. **Intro blend:** the camera X before limits is S x e (e = 0 in IntroHold, 1 in Follow).
4. **Limits, applied last so they hold on every frame:**
   - (a) *Both boxers in frame:* if gap + 2 x `follow.edgeMarginM` <= visible width at the fight plane (this uses the current distance, fov and aspect), then X is limited so both the player root and the opponent root are at least `follow.edgeMarginM` inside the left and right frame edges. If it is not feasible (a very narrow window), skip this limit; the camera then uses the plain value from step 3.
   - (b) *Horizontal clamp:* |X| <= `follow.maxCameraOffsetM`. This wins over (a) in a conflict: the camera never leaves the ring area.

With the shipped numbers the clamp (b) and limit (a) do not trigger at 16:9 in normal play; they are guard rails (AC10, AC11).

### Contact punch-in (accepted extra X2)
A short, small push-in when the player's jab or cross lands. It is a distance overlay on the Follow pose, not a shake: only the camera's distance to the fight plane changes.
- **Trigger:** `RegisterContact(kind)` with kind Jab or Cross. Magnitude m = `punchIn.jabM` or `punchIn.crossM`. `None` does nothing. Contacts registered during IntroHold or IntroZoom are ignored (the pose then is exactly the intro pose); they take effect only in Follow.
- **Amount a(t):** the current push-in in metres, 0 when idle. On a contact the new peak is P = min(a + m, `punchIn.maxM`), where a is the amount at that moment. a then ramps linearly from its value at the contact to P over `punchIn.attackSeconds`, and afterwards falls as P x (1 - u)^2 with u = (time since the ramp ended) / `punchIn.returnSeconds` (clamped 0..1), reaching exactly 0 at u = 1. A contact during the ramp or the fall restarts from the current a: a never jumps, and a one-two stacks but never exceeds `punchIn.maxM`.
- **Effect:** effective distance = phase distance - a. X, height, lookHeight, fov, yaw and roll are untouched, so the view stays side-on and nothing moves sideways or vertically. The Follow limits (a) and (b) use the effective distance, so both boxers stay in frame; `punchIn.maxM` is validated to be at most 0.1 x `intro.endDistanceM`, so the zoomed-in framing stays within the "ring does not fit" and both-in-frame rules.
- **Reset:** `Reset()` or a new rig clears a to 0. It uses the same capped frame delta as the follow rule.
GAMEPLAY ABSTRACTION: the camera nudges in on a landed jab or cross instead of staying still — punches feel heavier; it is a fixed small dolly, not shake, and changes no fight rule.

### What the shipped numbers do (for the client's mental picture)
Start framing is about 9.5 m back and 3 m up looking down on the ring: all four corners of the floor are in frame. The end framing is about 4.4 m back and 1.55 m up, much closer than today's 7 m: the boxers are roughly 1.6x bigger on screen, and the near edge of the floor is cut off by the bottom of the frame, so the ring no longer fits. The zoom takes under a second after a short hold, with a fast start and a soft landing. While walking, the camera follows about two thirds of the player's movement, so the boxer still drifts a little on screen, but the opponent stays in view. A landed jab nudges the camera in by about 12 cm and a landed cross by about 20 cm for a fraction of a second (at most 30 cm if they stack), then it eases back.

## Edge cases
- **Boxer at the ring edge (player at `movement.minX`, or at minimum separation):** the camera X is clamped by `follow.maxCameraOffsetM`; with 16:9 it never needs to, and the left and right of the frame then show the floor edge and the empty background, as today. No walls or extra scenery are added.
- **Player and opponent far apart on a narrow window (4:3 or narrower):** limit (a) pulls the camera toward the player/opponent middle so both stay in frame while feasible; if infeasible, no limit (a) and the camera uses its normal value (a glove-side boxer may touch the frame edge).
- **Human idle (no keys):** target does not change; the camera settles at T within about 10 x `follow.smoothSeconds` and then does not drift.
- **Human knocked down or KO:** M1 has no knockdown or KO animation and the opponent has no attacks. The camera uses only the root X values and has no special state; whatever the player root does, the camera follows it by the same rule. A dedicated KO camera is out of scope (see Optional extras).
- **Player moves during the intro:** allowed. During IntroHold the camera ignores the player (X stays 0); during IntroZoom the camera slides toward the follow position by e, so there is no jump when the zoom ends.
- **Restart of match:** a new fight (Escape to menu then New Game, which reloads the ring scene) creates a new rig, so the intro plays again. If the rig lives across restarts, `Reset()` returns it to IntroHold, elapsed 0, and the first frame after it re-seeds the smoothed value from the target (equal to a new rig).
- **Frame hitch or paused game:** dt <= 0 changes nothing; dt > `follow.maxFrameDeltaSeconds` is treated as that cap.
- **Window resize:** the aspect is read each frame; nothing is cached.
- **Round clock and fight rules during the intro:** unchanged. The 3-minute clock runs from the first frame as today (client decision at G2: nothing waits for the intro).
- **Contact during the intro:** ignored by the punch-in (the starting gap is also beyond punching reach, so it should not happen). **Rapid punches:** the push-in stacks up to `punchIn.maxM`; it never jumps. **Contact while the player is at the ring edge or at the minimum separation:** the punch-in only changes distance, so the clamp and both-in-frame limits still apply. **Restart:** clears any push-in.

## Acceptance criteria
Core ones (AC1 to AC13 and AC18 to AC23) are xUnit tests in `tests/Core.Tests` using the shipped `camera.json` text, a fixed fight-plane setup (player/opponent roots from fighters.json and player-moves.json) and the pinhole helper. "Frame" means the viewport at a stated aspect; the helper projects a world point for a camera at (X, height, distance) looking at (X, lookHeight, 0) with vertical FOV `fovDeg`, and the point is in frame when its horizontal and vertical offsets are inside tan(fov/2) (horizontal scaled by aspect). Tests run at 16:9, 4:3 and 21:9 where stated. dt = 1/60 unless stated. AC14 to AC17 and AC24 are Godot smoke-scene checks (headless, scripted input as in `SmokeFight`) or the playtest.

**Data**
- AC1. **Given** the shipped `data/balance/camera.json`, **when** parsed, **then** it yields every key in Balance values with the shipped numbers; **and given** a copy with a missing key, `intro.zoomSeconds` <= 0 or > 1.5, a negative `holdSeconds`, an `easing` that is not `easeOutCubic`, `smoothstep` or `linear`, `intro.endDistanceM` not smaller than both `intro.startDistanceM` and `baseline.distanceM`, a non-positive distance, height or fov, `follow.playerShare` outside the open range 0 to 1, a non-positive `smoothSeconds` or `maxFrameDeltaSeconds`, a negative `edgeMarginM`, or `follow.maxCameraOffsetM` above `ring.halfWidthM`, **when** parsed, **then** it throws and the message names the bad key.
- AC2. **Given** the change is complete, **when** `data/balance/player-moves.json`, `data/balance/fighters.json`, `data/balance/footwork.json` and all existing tests are checked, **then** none changed and every existing test passes untouched (no gameplay or balance change).

**Intro**
- AC3. **Given** a fresh rig, **when** tick 0 is read and again at every tick until `intro.holdSeconds` has elapsed, with the player at any X in its range, **then** the pose equals the `intro.start*` values exactly, X is 0, the phase is IntroHold, and all four floor corners (+-`ring.halfWidthM`, 0, +-`ring.halfDepthM`) are in frame at 16:9, 4:3 and 21:9.
- AC4. **Given** a rig run past hold + `intro.zoomSeconds`, **when** the final pose is read, **then** distance, height, lookHeight and fov equal the `intro.end*` values within 1e-9, the phase is Follow, and the end distance is smaller than `baseline.distanceM` (closer than today).
- AC5. **Given** the final pose with camera X at any value inside +-`follow.maxCameraOffsetM` (sampled at least every 0.25 m), **when** the four floor corners are projected at 16:9, 4:3 and 21:9, **then** at least one corner is outside the frame (the whole ring never fits in the zoomed-in framing).
- AC6. **Given** a rig run through the zoom, **when** distance is sampled each tick, **then** it never increases, never goes below the end distance, reaches the end distance on the first tick at or after hold + `intro.zoomSeconds`, and at the midpoint of the zoom equals start + (end - start) x ease(0.5) for the configured `intro.easing` within 1e-9 (easeOutCubic gives 0.875; smoothstep 0.5; linear 0.5).
- AC7. **Given** a rig run through the whole intro, **when** each tick is compared with the previous one, **then** the change of distance, height, lookHeight and fov per tick never exceeds the largest slope of the configured easing (3 for easeOutCubic, 1.5 for smoothstep, 1 for linear) x |end - start| x dt / `intro.zoomSeconds` + 1e-9, i.e. no pop at the phase boundaries.

**Follow**
- AC8. **Given** a rig in Follow with the player standing still at X p (opponent at o) for 10 x `follow.smoothSeconds`, **when** the camera X is read, **then** it equals `follow.playerShare` x p + (1 - `follow.playerShare`) x o within 1e-3 and changes by less than 1e-6 per tick afterwards; **and given** p swept over the player's range, **then** a smaller p gives a smaller camera X (the camera follows the player left and right).
- AC9. **Given** a rig in Follow that has settled, **when** the player X jumps by 1 m and `follow.smoothSeconds` of ticks pass, **then** the camera has covered 1 - exp(-1) of its eventual move (within 1e-6) and never overshoots it; **and** running the same second as 60 ticks of 1/60 s or 30 ticks of 1/30 s ends at the same X within 1e-6.
- AC10. **Given** any player or opponent X, including extremes (-50 and +50) and any phase, **when** every tick is checked, **then** |camera X| never exceeds `follow.maxCameraOffsetM`.
- AC11. **Given** a scripted run in Follow (player walks from `ring.playerX` to `movement.minX`, then to the minimum-separation point, opponent at `ring.opponentX`, per-tick steps at `movement.walkSpeedMps`), **when** every tick is checked at 16:9 and 21:9, **then** both root X values are at least `follow.edgeMarginM` inside both frame edges; **and** at 4:3 the same holds on every tick where gap + 2 x `follow.edgeMarginM` <= visible width at the fight plane.
- AC12. **Given** the same run in the Follow phase (not during the zoom, where the eased blend also moves X), **when** the camera X is compared per tick, **then** it never moves faster than the player's walk speed (the camera is a slower follower) and the view direction is unchanged: the pose carries no yaw and no roll, and the look-at X equals the camera X.

**Restart and robustness**
- AC13. **Given** a rig that has run into Follow with the player far from `ring.playerX`, **when** `Reset()` is called (or a new rig is created) and the next tick is read, **then** the pose equals a fresh rig's tick 0 and the phase is IntroHold; **and given** dt = 0 or negative, **then** the pose does not change; **and given** dt = 5 s once, **then** the result equals one tick of `follow.maxFrameDeltaSeconds`.

**Contact punch-in (accepted extra X2; Core tests, shipped `camera.json`, rig in Follow and settled, dt = 1/60 unless stated; "base distance" = the contact-free distance, `intro.endDistanceM` in Follow)**
- AC18. **Given** the shipped `camera.json`, **when** parsed, **then** it yields every `punchIn.*` key with the shipped numbers; **and given** a copy with a missing `punchIn` key, a negative `jabM` or `crossM`, a `maxM` smaller than `jabM` or `crossM` or above 0.1 x `intro.endDistanceM`, or a non-positive `attackSeconds` or `returnSeconds`, **when** parsed, **then** it throws and the message names the bad key.
- AC19. **Given** a settled rig, **when** `RegisterContact(Jab)` then ticks follow, **then** the effective distance equals base distance - `punchIn.jabM` within 1e-9 once `punchIn.attackSeconds` has elapsed, rising linearly in between from 0; **then** it returns toward the base distance following peak x (1 - u)^2 (checked at u = 0.5, within 1e-9), never increases the effective distance during the return, and equals the base distance exactly once `attackSeconds` + `returnSeconds` have elapsed; **and** the same with `RegisterContact(Cross)` and `punchIn.crossM`; **and** `RegisterContact(None)` changes nothing; **and** two runs of the same second at 60 and at 30 ticks per second differ by less than 1e-3 m at their end (the ramp and fall are time based).
- AC20. **Given** a settled rig, **when** a Jab then a Cross are registered within `punchIn.attackSeconds`, and separately when ten contacts are registered one tick apart, **then** the push-in amount (base distance minus effective distance) is at most `punchIn.maxM` on every tick, in the first case the Cross sets the peak to min(a + `crossM`, `maxM`) where a is the amount at the moment the Cross is registered (so a Cross landing mid-ramp, when a is below `jabM`, peaks below `jabM` + `crossM`, and the peak reaches min(`jabM` + `crossM`, `maxM`) only when the Cross is registered at or after the end of the Jab's ramp while a still equals `jabM`), and the amount never drops from one tick to the next by more than the fall rate allows (no jump on a new contact: the tick after a contact is >= the tick before it).
- AC21. **Given** any contact sequence, **when** all ticks are checked, **then** X, height, lookHeight, fov, yaw and roll equal those of a rig with no contacts and the same player/opponent/dt script (within 1e-12): only distance differs; **and when** `attackSeconds` + `returnSeconds` have passed since the last contact, **then** the whole pose equals the contact-free pose exactly.
- AC22. **Given** the scripted walk of AC11 with a Cross registered at every tick where the player is within `moves.cross.reachM` of the opponent, plus a synthetic worst case (Jab and Cross stacked to `punchIn.maxM` while the boxers are at the widest gap, player at `movement.minX`), **when** every tick is checked at 16:9 and 21:9, **then** both roots stay at least `follow.edgeMarginM` inside the frame edges, |camera X| <= `follow.maxCameraOffsetM`, at least one floor corner is outside the frame at 16:9, 4:3 and 21:9, and the effective distance is always >= `intro.endDistanceM` - `punchIn.maxM`.
- AC23. **Given** contacts registered during IntroHold and IntroZoom, **when** the intro runs, **then** the poses are identical to a run without contacts (AC3 to AC7 still hold exactly), and no push-in appears when Follow begins; **and given** a push-in active in Follow, **when** `Reset()` is called, **then** the next pose equals a fresh rig's tick 0.

**Godot adapter (smoke or playtest)**
- AC14. **Given** the ring just loaded, **when** the first frame is rendered, **then** exactly one `Camera3D` is current, its Z equals `intro.startDistanceM`, its Fov equals `intro.startFovDeg`, and `Camera3D.IsPositionInFrustum` is true for all four floor corners and for both boxers' `Head`.
- AC15. **Given** the fight has run `intro.holdSeconds` + `intro.zoomSeconds` + 0.1 s with no input, **when** the camera is read, **then** its Z is within 1 mm of `intro.endDistanceM`, `IsPositionInFrustum` is false for at least one floor corner and true for both boxers' `Head`, and its forward vector has X of 0 (side-on).
- AC16. **Given** the fight is in Follow, **when** the scripted player holds D for 1 s then A for 2 s (both stances), **then** the camera X increases during the first and decreases during the second, `Head` of both boxers is inside the frustum on every frame, and the camera stays within +-`follow.maxCameraOffsetM`.
- AC17. **Given** the same input script with the new camera and with the camera frozen at the baseline framing, **when** root X per tick, state timings, `Contact` results and walk speed are compared, **then** they are identical (the camera changes no gameplay); **and** the floor mesh size equals 2 x `ring.halfWidthM` by 2 x `ring.halfDepthM`.
- AC24. **Given** the fight is in Follow and the scripted player walks into jab reach and throws a jab (then, in a second run, a cross) until the existing "Contact:" result shows, **when** the camera Z is sampled every frame, **then** it decreases by about `punchIn.jabM` (cross: `punchIn.crossM`), within 2 cm, within `punchIn.attackSeconds` + 0.05 s of the Contact tick, returns to its pre-contact Z within `punchIn.attackSeconds` + `punchIn.returnSeconds` + 0.1 s, the camera X never jumps during it, both boxers' `Head` stay inside the frustum on every frame, and root X, state timings and `Contact` results equal a run with the punch-in disabled (same as AC17).

## Balance values
All numbers live in `data/balance/camera.json` (new; shipped values already written). Specs and code never hard-code them.
Pointer: `data/balance/camera.json` -> `baseline.distanceM`, `baseline.heightM`, `baseline.lookHeightM`, `baseline.fovDeg` (read-only reference); `ring.halfWidthM`, `ring.halfDepthM`; `intro.holdSeconds`, `intro.zoomSeconds`, `intro.easing`, `intro.startDistanceM`, `intro.endDistanceM`, `intro.startHeightM`, `intro.endHeightM`, `intro.startLookHeightM`, `intro.endLookHeightM`, `intro.startFovDeg`, `intro.endFovDeg`; `follow.playerShare`, `follow.smoothSeconds`, `follow.maxCameraOffsetM`, `follow.edgeMarginM`, `follow.maxFrameDeltaSeconds`; `punchIn.jabM`, `punchIn.crossM`, `punchIn.maxM`, `punchIn.attackSeconds`, `punchIn.returnSeconds`.
Read-only references to existing data: `data/balance/player-moves.json` -> `movement.minX`, `movement.minSeparationM`, `movement.walkSpeedMps`; `data/balance/fighters.json` -> `ring.playerX`, `ring.opponentX`. Parsing and validation in Core; the adapter only reads the file, which must be in the exported build.

## Boxing notes
None. This is camera presentation; it makes no claim about real boxing. (The side-on camera itself is a client decision in docs/vision.md.)
GAMEPLAY ABSTRACTION: the camera follows a weighted point between the two boxers (mostly the player) instead of a fixed ring-side view or a lock on the player alone — the client wants the player followed while the opponent and ring stay in view.
GAMEPLAY ABSTRACTION: the zoom is a dolly in a straight line with constant FOV instead of a lens zoom — keeps perspective consistent with today's side-on look.

## Optional extras (decided at G2, 2026-12-01)
Only X2 is accepted and is part of the core spec (see "Contact punch-in" and AC18 to AC24). The others are declined and are NOT built; they stay here as a record.
| # | Idea | Cost / benefit (one line) | Decision |
|---|---|---|---|
| X1 | Gap-based zoom: closer when the boxers are close, wider when apart. | Cost: a second moving variable that fights the fixed "ring does not fit" rule; benefit: dramatic clinch-range framing. | DECLINED |
| X2 | Contact punch-in: a landed jab or cross pushes the camera in briefly, then eases back (not a shake). | Cost: one small tuning block plus Core logic and tests; benefit: punches feel weightier with no new assets. | ACCEPTED (now core) |
| X3 | Screen shake on contact. | Cost: motion-sickness risk and tuning time; benefit: impact feel. | DECLINED |
| X4 | Skip the intro early on the first fight key press. | Cost: reads input into the camera and needs a control note; benefit: faster restarts. | DECLINED |
| X5 | Round-end pull-back when time runs out or on a KO. | Cost: needs a round-end event the ring does not expose yet; benefit: a clean closing shot. | DECLINED |
| X6 | A "FIGHT!" label or flash at the end of the zoom. | Cost: HUD work that M2 owns; benefit: clearer start signal. | DECLINED |

## Out of scope
- Any gameplay, balance or input change: timings, reach, damage, walk speed, bounds, cancels, contact, keys, the round clock (it keeps running during the intro) and the controls hint.
- Screen shake, camera bob or sway, motion blur, depth of field, vignette, lens flare (the accepted punch-in is a distance nudge, not a shake). Punch-in for any move other than a landed jab or cross (no slip, guard or miss reaction), and any punch-in when the opponent is hit by something else.
- Declined extras X1, X3, X4, X5, X6 (see Optional extras).
- Any new asset: no image, model, font or sound; no ropes, posts, walls or scenery added to hide the empty background at the frame edges (that is M2 look work).
- Camera yaw, orbit or tilt; a free or user-controlled camera; a first-person view; a replay camera.
- KO, knockdown, round-end or victory cameras; per-boxer camera targets by height or reach; split screen.
- Audio for the zoom (a whoosh), HUD text for the intro.
- Gamepad and rebinding.

## QUESTIONS
For the client: none open. Resolved at G2 (2026-12-01): (1) the round clock does not wait for the intro; (2) `follow.playerShare` stays 0.65 (raising it pins the player nearer the screen centre but lets the opponent leave a narrow frame sooner; it is one number if the client changes their mind at playtest); (3) X2 accepted, X1, X3, X4, X5, X6 declined.
For the developer (no client answer needed): existing smoke scenes that assume the fixed camera should measure from the final pose or ignore the camera; the camera must update in render time (`_Process`), while all fight state stays on the physics tick.
For boxing-consultant: none (no real-boxing claim).
For tech-artist: none (no shader or look decision; M1).

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a New Game and watch the first two seconds without touching anything: the camera opens zoomed out with the whole ring (all four corners of the floor) visible, holds for a moment, then pushes in quickly and settles with both boxers clearly bigger than before.
2. When the push-in has finished, the whole floor is no longer in frame (the near edge is cut off by the bottom of the screen), and the camera is closer than the old fixed view.
3. Hold D to walk toward the opponent, then hold A to back away to the far end: the camera slides left and right along with you (it follows your boxer), the opponent stays visible at both extremes, and the motion is smooth with no snapping or shaking.
4. Stand still for a few seconds after walking: the camera settles and stops, with no drifting. Walk up and land a jab (J) and then a cross (K) so "Contact:" shows: each landing gives a quick small push-in that eases back in about half a second (the cross a little bigger), a fast J then K stacks but never zooms in much further, and the camera never shakes or moves sideways. Guard and slips (S, Q, E) do not move the camera, and the fight plays exactly as before (same timing, same walking speed, same contact text).
5. Press Escape to the menu and start a New Game again (also try the other stance): the intro plays again from the zoomed-out view every time, and resizing the window to a narrower shape keeps both boxers in view.
