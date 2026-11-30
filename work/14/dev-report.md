# Dev report: task 14 playtest fixes

## Item 3 (slip to punch smoothing)
- `FootworkTuning.Smoothing.TransitionFrames` parsed and validated (positive int, error names the key).
- `Footwork.Step` slew-limits sideways shift, forward shift, pelvis yaw, rear-foot yaw, rear heel lift (full-scale / transitionFrames per tick, never overshoots). Hip drop, bounce, walking untouched.
- Tests: AC21 (held input = steady state after 2x frames; AC11/12 tests now settle first), AC22/AC23 (per-tick limits, convergence, no overshoot, flip within 2x frames, both stances), smoke AC25 (worst pelvis step equals the limit, never above). AC19 smoke now waits for the shift to ease in.

## Item 2 (flicker) root cause
Z-fighting: the Waistband box's top face was in the same plane as the Shorts box's top face (both at shortsTop), and the torso's bottom disc sat in the waistband's bottom plane. Coplanar faces flicker. Fix: shorts top starts mid-band (hidden inside it), band is 3 mm taller than the build height so it swallows the torso bottom plane. Repro/guard check: Smoke.CheckPose fails if any of Shorts top/bottom, Waistband top/bottom, Torso bottom share a height within 1 mm (would have failed on the old boxes).

## Item 1 (shorts)
Boxes replaced by elliptical CylinderMesh primitives: shorts flared (top 0.88 of hem), 85 percent of the old height, hem width about 0.76 W (old 0.855 W), waistband an ellipse matching the torso waist. Hem still covers both thigh tops (smoke check). Node names unchanged, so the footwork and animator adapters work as before.

## Not verifiable headless
How the shorts LOOK (shape, size, whether the flare reads right from the side-on camera) and the visual absence of flicker on a real GPU; only geometry rules are checked. Leg-vs-shorts clipping is only checked at the thigh top at rest; a swinging thigh passes through the hem surface as before.

## Checks
build 0 warnings/errors; dotnet test 264 passed; build-solutions exit 0; smoke SMOKE: PASS, no ERROR lines. No commits made.
