# Spec: Dynamic fight camera

Status: DRAFT   Issue: #16

## Goal
The fight camera stops being a fixed picture. At the start of a match it shows the whole ring, then dollies in quickly to a closer framing to signal "the fight is on". During the fight it follows the human player left and right while still keeping the opponent and part of the ring in view. This is presentation only: no fight rule, timing, reach, walk speed or balance number changes.

## Player story
As a player, I want the camera to open on the whole ring, punch in when the fight starts and then track my boxer as I move, so that the fight feels more exciting and less static while I can still read the distance to my opponent.

## Controls
None added or changed. No new action, no re-bound key; docs/kb/input-map.md is unaffected. The fight keys (A / D, J, K, S, Q, E, Esc) behave exactly as today. The player can move and punch from the first tick, including during the intro (the intro does not block input or pause the round clock).

## What exists today (baseline for the developer)
- `game/scripts/Main.cs` builds one `Camera3D` ("Camera", Fov 50, vertical FOV) at (0, 1.6, 7) looking at (0, 0.8, 0), never moved. Those values are recorded in `data/balance/camera.json` -> `baseline`.
- The floor is a 6 m x 6 m box (no ropes or posts yet), centred on the origin.
- Player root X moves in [`movement.minX`, opponent X - `movement.minSeparationM`] (data/balance/player-moves.json). With the shipped roster that is -2.8 to +0.75 m. The opponent root X is fixed at `ring.opponentX` (+1.5 m) in fighters.json (it only bounces in place). The camera rule below takes the opponent's X as an input anyway, so a future moving opponent works unchanged.
- Everything the camera sees is the fight plane (world Z = 0), where both boxers stand.

## Design (3 pieces)
1. **Pure logic, `src/Core`** (unit-tested, no Godot): a camera rig type (name is the developer's call, e.g. `FightCameraRig`) plus a parsed tuning type for `data/balance/camera.json`, plus a small pinhole projection helper used by the tests to answer "is this world point inside the frame".
2. **Data:** `data/balance/camera.json` (new, shipped values already written).
3. **Godot adapter, `game/`:** `Main.cs` (or a small `FightCamera` node) builds the `Camera3D`, feeds the rig each rendered frame with `delta`, the player's root X, the opponent's root X and the viewport aspect (width / height), and applies the returned pose. `Main.cs` also builds the floor from `ring.halfWidthM` and `ring.halfDepthM`.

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

### What the shipped numbers do (for the client's mental picture)
Start framing is about 9.5 m back and 3 m up looking down on the ring: all four corners of the floor are in frame. The end framing is about 4.4 m back and 1.55 m up, much closer than today's 7 m: the boxers are roughly 1.6x bigger on screen, and the near edge of the floor is cut off by the bottom of the frame, so the ring no longer fits. The zoom takes under a second after a short hold, with a fast start and a soft landing. While walking, the camera follows about two thirds of the player's movement, so the boxer still drifts a little on screen, but the opponent stays in view.

## Edge cases
- **Boxer at the ring edge (player at `movement.minX`, or at minimum separation):** the camera X is clamped by `follow.maxCameraOffsetM`; with 16:9 it never needs to, and the left and right of the frame then show the floor edge and the empty background, as today. No walls or extra scenery are added.
- **Player and opponent far apart on a narrow window (4:3 or narrower):** limit (a) pulls the camera toward the player/opponent middle so both stay in frame while feasible; if infeasible, no limit (a) and the camera uses its normal value (a glove-side boxer may touch the frame edge).
- **Human idle (no keys):** target does not change; the camera settles at T within about 10 x `follow.smoothSeconds` and then does not drift.
- **Human knocked down or KO:** M1 has no knockdown or KO animation and the opponent has no attacks. The camera uses only the root X values and has no special state; whatever the player root does, the camera follows it by the same rule. A dedicated KO camera is out of scope (see Optional extras).
- **Player moves during the intro:** allowed. During IntroHold the camera ignores the player (X stays 0); during IntroZoom the camera slides toward the follow position by e, so there is no jump when the zoom ends.
- **Restart of match:** a new fight (Escape to menu then New Game, which reloads the ring scene) creates a new rig, so the intro plays again. If the rig lives across restarts, `Reset()` returns it to IntroHold, elapsed 0, and the first frame after it re-seeds the smoothed value from the target (equal to a new rig).
- **Frame hitch or paused game:** dt <= 0 changes nothing; dt > `follow.maxFrameDeltaSeconds` is treated as that cap.
- **Window resize:** the aspect is read each frame; nothing is cached.
- **Round clock and fight rules during the intro:** unchanged. The 3-minute clock runs from the first frame as today (open question 1).

## Acceptance criteria
Core ones (AC1 to AC13) are xUnit tests in `tests/Core.Tests` using the shipped `camera.json` text, a fixed fight-plane setup (player/opponent roots from fighters.json and player-moves.json) and the pinhole helper. "Frame" means the viewport at a stated aspect; the helper projects a world point for a camera at (X, height, distance) looking at (X, lookHeight, 0) with vertical FOV `fovDeg`, and the point is in frame when its horizontal and vertical offsets are inside tan(fov/2) (horizontal scaled by aspect). Tests run at 16:9, 4:3 and 21:9 where stated. dt = 1/60 unless stated. AC14 to AC17 are Godot smoke-scene checks (headless, scripted input as in `SmokeFight`) or the playtest.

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

**Godot adapter (smoke or playtest)**
- AC14. **Given** the ring just loaded, **when** the first frame is rendered, **then** exactly one `Camera3D` is current, its Z equals `intro.startDistanceM`, its Fov equals `intro.startFovDeg`, and `Camera3D.IsPositionInFrustum` is true for all four floor corners and for both boxers' `Head`.
- AC15. **Given** the fight has run `intro.holdSeconds` + `intro.zoomSeconds` + 0.1 s with no input, **when** the camera is read, **then** its Z is within 1 mm of `intro.endDistanceM`, `IsPositionInFrustum` is false for at least one floor corner and true for both boxers' `Head`, and its forward vector has X of 0 (side-on).
- AC16. **Given** the fight is in Follow, **when** the scripted player holds D for 1 s then A for 2 s (both stances), **then** the camera X increases during the first and decreases during the second, `Head` of both boxers is inside the frustum on every frame, and the camera stays within +-`follow.maxCameraOffsetM`.
- AC17. **Given** the same input script with the new camera and with the camera frozen at the baseline framing, **when** root X per tick, state timings, `Contact` results and walk speed are compared, **then** they are identical (the camera changes no gameplay); **and** the floor mesh size equals 2 x `ring.halfWidthM` by 2 x `ring.halfDepthM`.

## Balance values
All numbers live in `data/balance/camera.json` (new; shipped values already written). Specs and code never hard-code them.
Pointer: `data/balance/camera.json` -> `baseline.distanceM`, `baseline.heightM`, `baseline.lookHeightM`, `baseline.fovDeg` (read-only reference); `ring.halfWidthM`, `ring.halfDepthM`; `intro.holdSeconds`, `intro.zoomSeconds`, `intro.easing`, `intro.startDistanceM`, `intro.endDistanceM`, `intro.startHeightM`, `intro.endHeightM`, `intro.startLookHeightM`, `intro.endLookHeightM`, `intro.startFovDeg`, `intro.endFovDeg`; `follow.playerShare`, `follow.smoothSeconds`, `follow.maxCameraOffsetM`, `follow.edgeMarginM`, `follow.maxFrameDeltaSeconds`.
Read-only references to existing data: `data/balance/player-moves.json` -> `movement.minX`, `movement.minSeparationM`, `movement.walkSpeedMps`; `data/balance/fighters.json` -> `ring.playerX`, `ring.opponentX`. Parsing and validation in Core; the adapter only reads the file, which must be in the exported build.

## Boxing notes
None. This is camera presentation; it makes no claim about real boxing. (The side-on camera itself is a client decision in docs/vision.md.)
GAMEPLAY ABSTRACTION: the camera follows a weighted point between the two boxers (mostly the player) instead of a fixed ring-side view or a lock on the player alone — the client wants the player followed while the opponent and ring stay in view.
GAMEPLAY ABSTRACTION: the zoom is a dolly in a straight line with constant FOV instead of a lens zoom — keeps perspective consistent with today's side-on look.

## Optional extras (NOT part of the request; none is in the acceptance criteria)
The client accepts or drops each at G2. If accepted, the designer adds their acceptance criteria and keys to this spec before development; until then the developer builds none of them.
| # | Idea | Cost / benefit (one line) | Recommendation |
|---|---|---|---|
| X1 | Gap-based zoom: closer when the boxers are close, wider when apart (one extra tuning pair, one more rule beside AC5). | Cost: a second moving variable that fights the fixed "ring does not fit" rule and needs its own tests; benefit: dramatic clinch-range framing and an even safer both-in-frame guarantee. | Skip for now; reconsider after the first playtest. |
| X2 | Contact punch-in: on a landed jab or cross the camera pushes in a few percent for about 8 ticks, then eases back (reads the existing `Contact` result; not a shake). | Cost: one small tuning block plus one Core function and tests; benefit: punches feel weightier with no new assets. | Include (cheap, low risk), but only if the client wants more impact. |
| X3 | Screen shake on contact. | Cost: motion-sickness risk and tuning time; benefit: impact feel. | Skip (the core request is a cleaner follow, and shake hides readability). |
| X4 | Skip the intro early on the first fight key press. | Cost: reads input into the camera and would need a control note; benefit: faster restarts. | Skip (the intro is under two seconds; vision says the first punch is already seconds away). |
| X5 | Round-end pull-back when time runs out or on a KO. | Cost: needs the round-end event, which the ring does not expose yet; benefit: a clean closing shot. | Skip until the decision flow exists, then add as its own task. |
| X6 | A "FIGHT!" label or flash at the end of the zoom. | Cost: HUD work that M2 owns (docs/roadmap.md); benefit: clearer start signal. | Skip (M2 HUD). |

## Out of scope
- Any gameplay, balance or input change: timings, reach, damage, walk speed, bounds, cancels, contact, keys, the round clock (it keeps running during the intro) and the controls hint.
- Screen shake, camera bob or sway, motion blur, depth of field, vignette, lens flare (unless accepted in Optional extras, and shake is recommended skip).
- Any new asset: no image, model, font or sound; no ropes, posts, walls or scenery added to hide the empty background at the frame edges (that is M2 look work).
- Camera yaw, orbit or tilt; a free or user-controlled camera; a first-person view; a replay camera.
- KO, knockdown, round-end or victory cameras; per-boxer camera targets by height or reach; split screen.
- Audio for the zoom (a whoosh), HUD text for the intro.
- Gamepad and rebinding.

## QUESTIONS
For the client (Producer relays), none blocking:
1. Should the 3-minute round clock (and the opponent, once it has AI) wait for the intro zoom, about 1.7 s? Proposed: no, nothing waits, so behaviour stays identical to today and short sessions stay short. If yes, that is an input/rule change and becomes its own small task.
2. The player boxer still drifts a little on screen while walking because the camera follows only about two thirds of the move (so the opponent stays in frame). If you want the player pinned closer to the screen centre, raise `follow.playerShare` (one number); the cost is that the opponent can leave the frame earlier on narrow windows (limit (a) then pulls the camera back).
3. Accept or drop each optional extra X1 to X6.
For the developer (no client answer needed): existing smoke scenes that assume the fixed camera should measure from the final pose or ignore the camera; the camera must update in render time (`_Process`), while all fight state stays on the physics tick.
For boxing-consultant: none (no real-boxing claim).
For tech-artist: none (no shader or look decision; M1).

## Playtest checklist
Five things the client checks by hand at G3.
1. Start a New Game and watch the first two seconds without touching anything: the camera opens zoomed out with the whole ring (all four corners of the floor) visible, holds for a moment, then pushes in quickly and settles with both boxers clearly bigger than before.
2. When the push-in has finished, the whole floor is no longer in frame (the near edge is cut off by the bottom of the screen), and the camera is closer than the old fixed view.
3. Hold D to walk toward the opponent, then hold A to back away to the far end: the camera slides left and right along with you (it follows your boxer), the opponent stays visible at both extremes, and the motion is smooth with no snapping or shaking.
4. Stand still for a few seconds after walking: the camera settles and stops, with no drifting. Throw jab, cross, guard and slips (J, K, S, Q, E) while moving and standing: the fight plays exactly as before (same timing, same walking speed, same contact text) and the camera never lurches.
5. Press Escape to the menu and start a New Game again (also try the other stance): the intro plays again from the zoomed-out view every time, and resizing the window to a narrower shape keeps both boxers in view.
