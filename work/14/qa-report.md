# QA report: task 14 playtest fixes (PR #15)

VERDICT: PASS

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1-AC20 | Existing xUnit footwork tests (264 total pass) and smoke SmokeFootwork checks (3880 per-tick leg checks) still green; no regression | PASS |
| AC11-13 | Tests now settle first. The spec itself requires this (AC21: "AC11, AC12 and AC13 are evaluated after this settling time"). The assertions and values are unchanged, only the tick count before sampling, so this is legitimate and not a weakening | PASS |
| AC21 | Held-input test: output equals steady state after 2x transitionFrames | PASS |
| AC22 | Per-tick limit tests for the five channels, both stances; converges to cross target | PASS |
| AC23 | Mirrored sequences, no overshoot, Left-to-Right flip within 2x frames | PASS |
| AC24 | Code review: only the five channels (sideways and forward shift, pelvis yaw, foot yaw, heel lift) go through Slew. Hip drop, bounce, walking and root X are untouched. data/ diff vs main is footwork.json only, so player-moves.json, hit timing and walk speed are unchanged. There is no before/after replay test, so this is checked by diff review | PASS (by review) |
| AC25 | Smoke: SlipLeft then Cross and SlipRight then Jab both give worst pelvis step 0.0075 m sideways (limit 0.0075) and 0.0029 m forward (limit 0.0029) | PASS |
| Fix 1 (shorts smaller, less boxy) | Smoke geometry: hem width <= 0.9 x torso width, hem covers both thigh tops, band at least as wide as the torso waist. Elliptical CylinderMesh used. The look is not verifiable headless | PASS (geometry) / client playtest |
| Fix 2 (flicker) | Smoke CheckPose fails if the Shorts top or bottom, Waistband top or bottom, or Torso bottom share a height within 1 mm. See below | PASS (geometry) / client playtest |

Flicker check reasoning: the old code put Waistband center at shortsTop - bandH/2 with height bandH, so its top was exactly shortsTop. The old Shorts box was centered at hipY with height shortsH, and the dev report says its top was also at shortsTop. The old Shorts top and Waistband top therefore had the same Y, and the new coplanarity check (1 mm) would have returned a failure. In the new build the shorts top sits at the band's mid-height and the band is 3 mm taller than bandH, so the planes are at least 3 mm apart (above the 1 mm threshold). The check is a valid guard for the flat-face coplanarity that caused the flicker. It only compares the heights of horizontal planes, so it cannot catch other overlap, such as the side surfaces.

## Commands
| # | Command | Result |
|---|---|---|
| 1 | dotnet build Boxing.sln -warnaserror | exit 0, 0 warnings, 0 errors |
| 2 | dotnet test tests/Core.Tests | exit 0, Passed 264, Failed 0 |
| 3 | godot --headless --path . --build-solutions --quit | exit 0 |
| 4 | godot --headless --path . res://game/scenes/smoke/Smoke.tscn | exit 0, "SMOKE: PASS after 3007 physics frames", no ERROR / SCRIPT ERROR / Unhandled exception |

The working tree was clean afterwards. Main.cs was not rewritten.

## Other checks
- API-drift scan (Godot 3 names) over changed .cs files in game/ and src/: no hits.
- No external assets: the diff adds no image, model, font or audio files.
- No protected paths touched (.claude, .github, CLAUDE.md, docs/process, global.json, .gitignore, .gitattributes).
- project.godot is not in the diff, so the input map is unchanged. Every backticked path in docs/kb exists.
- Diff size for this fix round: 309 insertions and 24 deletions across 10 files, including about 30 lines of work/ files. That is under 400.
- No gameplay change: data/ diff vs main is footwork.json only (new smoothing block, transitionFrames 12). Walk speed, hit timing and player-moves.json are unchanged.

## Defects
None.

## Client playtest checklist (look and real GPU, not judgeable headless)
1. Shorts: look at both boxers side-on and from the front. Are they smaller and rounded, with a slight flare, and not boxy?
2. Waistband: stand still and then walk and punch. Does the waistband or shorts top still flicker or shimmer anywhere?
3. Slip then punch: slip left or right, then throw a cross or jab immediately. Does the hip and torso ease over instead of snapping?
4. Slip to the other side: slip left then right quickly. Is the sideways swing smooth, and not too laggy (transitionFrames 12 is about 0.2 s; the range 8 to 20 is tunable in footwork.json)?
5. Feel: do jab and cross timing, walking speed and hit feedback feel the same as before the fix? Do the legs and thighs poke through the new shorts hem during a step or a cross?
