# Roadmap

The Producer keeps this file up to date. Milestones are proposals until the client approves the plan
(see docs/process/gates.md).

## M1 — "Sparring Prototype"
Goal: one complete, playable sparring round that proves the core loop is fun.
- A ring made from primitives: canvas, ropes, posts and corners.
- Two boxers built from procedural primitives (player and opponent).
- Moves: **jab**, **cross**, **guard**, **slip**.
- **Stamina**: punches and slips spend it, and it recovers over time. Low stamina makes punches weaker and
  slower to start (a game penalty, not measured boxing; see docs/specs/stamina-condition.md).
- **3-minute round timer.**
- **Decision**: KO (the opponent's health is depleted) or a points decision when time runs out.
- **Keyboard controls** (the key map lives in docs/kb/input-map.md once it exists in project.godot).
- **Menu**: Start, Quit and Licenses (the engine license notice, see docs/licenses/README.md).
- **Opponent AI**: a simple state machine (for example: approach, attack, defend, recover), tuned
  **forgiving** by default (client decision, docs/vision.md).
- **Camera**: side-on, like a classic fighting game (client decision, docs/vision.md).

## M2 — "Look & Feel"
Goal: make M1 look and sound good. This brings in the tech-artist role.
- Shaders for the boxers, the ring and lighting.
- Procedural audio: punch impacts, crowd bed and bell (AudioStreamGenerator).
- HUD: health, stamina and round timer, styled to match the art direction (docs/art/style-guide.md).

## M3 — "Full Bout"
Goal: turn the sparring round into a full short bout with the fight feel designed in
docs/specs/fight-feel-architecture.md (approved at G2, 2026-12-17, issue #46).
- 3 rounds of 90 s, per-round scoring, a corner break between rounds, and escalation (slices F10, F17).
- Range, ropes and clinch: stopping jab, pivot-out (R), clinch (F), pinned-on-the-ropes pressure (F12 to F14).
- Momentum, a telegraphed comeback surge, and AI that uses counters, clinch and pivots (F15, F21).
- Knockdown, count and get-up, forgiving in every round (F16).
- Body work, eye swelling and partial vision, composure and heart (F11, F19, F20).
- Knockdown and cutaway cameras (F18), on top of the side-on base camera.
- The slices that need new visuals or sound (F17 to F19) also need the M2 tech-artist work first.
- The spec's slice list (F1 to F21) is the order of work. F1 to F4 (stamina, health and KO, range bands,
  overcommit and counters) belong to M1 and come first, since stamina, health and KO are M1 items still
  missing in code. The camera, impact, sensory and audio slices (F5 to F9) sit in M2.
- Rulebook text copies (S3, S16, S20, World Boxing) are needed before F13, F14 and F17.

## What M1 deliberately skips
Note (2026-12-17): hooks, uppercuts and body-target punches have since shipped. The multi-round, corner,
clinch and knockdown items below are now planned in M3.
- Multiple rounds, corners between rounds, judges' scorecards shown in detail.
- Hooks, uppercuts, body shots, clinching, footwork beyond basic movement.
- Knockdowns with a referee count. M1 uses a KO end state only.
- Gamepad support, rebinding controls, settings menu.
- Sound and visual polish beyond flat colors (that is M2).
- Difficulty levels, career mode, character customisation, multiplayer.
- Save data of any kind.
