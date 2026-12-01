# Design notes: task 16 dynamic fight camera

## Decisions
- Dolly (move camera back/forward), constant FOV 50, rather than a lens zoom: keeps today's perspective; FOV pair still in the data so a lens zoom is a data change.
- "Follow the player but keep the ring/opponent": camera X = weighted point (playerShare 0.65) between player and opponent, exponential smoothing, plus a both-in-frame limit and a hard clamp. Pure player lock (share 1.0) would push the opponent out of a 16:9 frame at max gap (4.3 m) with the end distance 4.4 m (visible width about 7.3 m).
- "Whole ring" is defined testably: all four floor corners project inside the frame. End framing fails that because the near floor edge falls below the bottom of the frame (camera 1.55 m up, 4.4 m back), for any camera X in the clamp.
- Ring size is not data today (hard-coded 6 x 6 in Main.cs); added ring.halfWidthM/halfDepthM to camera.json so tests and scene share one source.
- Intro does not block input or the round clock (kept gameplay identical); asked as open question 1.

## G2 update (2026-12-01)
- Spec APPROVED; X2 contact punch-in accepted and promoted to core (camera.json `punchIn` block, AC18 to AC24). X1, X3 to X6 declined. Q1 (clock does not wait) and Q2 (playerShare 0.65) kept as proposed.
- Punch-in design: distance-only overlay (jab 0.12 m, cross 0.20 m, cap 0.30 m, linear attack 0.04 s, quadratic fall over 0.30 s), stacking capped, ignored during the intro. Cap validated at <= 0.1 x end distance: at 16:9 the effective distance 4.1 m still gives 6.8 m visible width vs 5.5 m needed for the widest gap plus margins, and the near floor edge stays out of frame.
- Chosen: time-based (render dt) not tick-based, so contact is latched from the physics tick and consumed on the next render tick.

## Alternatives considered
- Camera X = midpoint of the two boxers: simplest, but the camera moves only half as far as the player, so "follows the player" is weak.
- Smoothing by a fixed per-frame lerp: frame-rate dependent; used exponential with dt instead (testable at two frame rates).
- Zoom ending at a narrower-than-ring fight-plane width (about 5.8 m): rejected, boxers at max gap (4.3 m) would not keep margins.
- Per-tick (physics) camera update: rejected, 60 Hz steps on a 144 Hz display can look steppy; camera runs on render delta, fight state stays on the physics tick.

## Risks
- Existing smoke scenes may assume the fixed camera; the developer must check.
- At 4:3 and narrower the both-in-frame limit may be infeasible at max gap; documented as an edge case.
