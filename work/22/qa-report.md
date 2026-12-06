VERDICT: PASS

# QA report: task 22 (issue #22), guard opens on a landed punch (X3) and impact puff (X1)

Branch task/22-guard-open-impact-puff, first QA cycle (not a 2nd FAIL). Independent re-run of every command; nothing in src/ or game/ was changed by QA.

## Commands (docs/process/commands.md, in order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test` (whole solution, and `dotnet test tests/Core.Tests`) | exit 0, Failed 0, Passed 818, Skipped 1, Total 819 (developer's tests). After adding the QA test file: Passed 826, Skipped 1, Total 827. The 1 skip is `CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`, skipped on main before this task (unrelated) |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (only the known editor-plugin noise) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS after 16861 physics frames`, `SMOKE: guard and puff ok (399 checks, 26.7 s)`, `SMOKE: contact ok (17984 checks)`; 0 matches for `ERROR`, `SCRIPT ERROR`, `Unhandled exception` |

**Smoke wall-clock (my measurement, whole process incl. Godot start): 289 s** (developer measured 288.6 s). CI step has `timeout 300`: margin is about 11 s (3.7 percent). Run on an otherwise idle machine. See Risks.

## AC coverage
| AC | How verified | Result |
|---|---|---|
| AC1 data | `GuardOpenTuningTests` (shipped values, existing keys unchanged, about 90 fault cases incl. odd `rayCount`, cross<jab, bad colour, each names the key; edge values allowed) | PASS |
| AC2 envelope | `GuardOpenTests.Ac2_...` (5 kind/part cases, P = 0..30; ease-out values within 1e-9, hold, smoothstep return to exactly 0, per-tick bounds 2/attackFrames and 1.5/returnFrames, 0..1) | PASS, thresholds as spec |
| AC3 rapid/mixed | `Ac3_a_second_open_...` (3 kind pairs x 4 part pairs x every tick), `Ac3_a_switch_from_fully_open_cross_fades...` (sum stays 1); PlayerFighter one-two moved to smoke per spec, plus QA test below | PASS |
| AC4 timing | `Ac4_the_data_rule...` (1 <= attackFrames <= startup-2), `Ac4_a_landing_punch_opens_on_startup_tick_one...` (4 cases, PlayerFighter-driven, Open+first Step on tick 1, exactly 1 through recovery, 0 at hold+return), `Ac4_a_far_miss_and_a_short_head_miss...` | PASS |
| AC5 arm offset | `Ac5_the_solved_arm_...` (both roster fighters, both arms, (0,0),(1,0),(0,1),(.5,.5)+20 random: rest equality, limb lengths 1e-6, wrist on target, Z-mirror, directions). Independence from stance/kind/glove holds structurally (the function takes none of them) | PASS |
| AC6 sweep | `GuardOpenSweepTests.Ac6_...` (no Skip). Uses the REVISED definition: overlap of punching glove sphere vs struck glove spheres and forearm capsules, minus resting overlap R(gap) from the attacker's resting glove; open window limit R + `clearToleranceM` from tick `attackFrames`; opening window R + `openingOverlapM`; Open and first Step on tick 1; every pair, jab/cross, head/body, every landing gap in 1 cm steps, orthodox only (allowed by spec). Not weakened. Worst excess over R: 3.0 mm (Ghost on Ghost, body cross, gap 0.75, tick 16), all others 0.0; limit 10 mm. With `attackFrames` 1 the opening window is empty, so `openingOverlapM` sits at its 0.01 floor (allowed: at least 0.01) | PASS |
| AC7 no rule/surface change | `Ac7_...` (Plan, HeadReachLimit, BodySurface methods take no GuardOpen parameter) plus every pre-existing test unchanged (no existing test file modified, 0 deletions in tests/) and the #21/#24 sweeps pass; data diff only touches hit-reaction.json | PASS (the reflection test is thin, but the rest of the evidence is solid) |
| AC8 guard nodes | Smoke `GuardAndPuff` (arms moved on startup tick 1; R read from nodes before the punch; later distance within R + `clearToleranceM` + 1 cm; one-two equal targets never closes; limb lengths within 1e-4; arms back to no-hit pose within 1e-4). **Reduced pairing: Anvil (player, orthodox) on Ghost, one-two head-head and head-body, at `minSeparationM + minHeadWindowM` only.** Added QA Core test `One_two_keeps_the_guard_open_...` (7 cases: head-head, head-body, body-head, body-body, at 0.78 and 0.95 m, driven by PlayerFighter, stepped as FightController does) | PASS with reduced node coverage, see judgement below |
| AC9 extras switch | Smoke `ExtrasSwitchNoChange` (same scripted fight on/off: X, State, Phase, PhaseFrame, Contact, PunchWillLand, label, LastPlan, both head reach limits, `Struck`, `LastReaction` as exact strings; every non-arm opponent node within 1e-6; contacts identical; puff count 1 vs 0). **Camera pose not compared (developer deviation)** | PASS with deviation, see judgement |
| AC10 curve | `ImpactPuffTests.Ac10_...` (jab, cross: smoothstep, exactly 1 at grow, exactly 0 at lifetime, done above) and cross >= jab | PASS |
| AC11 rays | `Ac11_...` (even counts 0..16, unit, Z=0, half-step angles, none on the X axis) | PASS |
| AC12 lifetimes | `Ac12_...` (derived from player-moves.json: jab 8 <= 11, cross 11 <= 24) | PASS |
| AC13 puff spawn | Smoke (exactly one puff on each contact tick, within 1 cm of the glove front point, size = share x glove radius, scale = s(n) within 1e-4, world position fixed, gone after lifetime). Reduced to the AC8 pairing, orthodox | PASS (reduced) |
| AC14 no puff elsewhere | Smoke `NoGuardOrPuff` (far miss, guard, slip, short head miss Anvil on Ghost, landing jab with HitReactionSwitch off, then with ImpactExtrasSwitch off: no puff, arms untouched) and the full scripted fight (count never above 1, 0 at end) | PASS |
| AC15 puff look | Smoke `CheckPuffLook` (sphere + boxes, unshaded StandardMaterial3D, NoDepthTest, no transparency, no shadow, colour within 1/255, no texture, empty ResourcePath). Camera-equality part not done (same deviation as AC9) | PASS with deviation |

### Judgement of the known developer deviations
- **AC9/AC15 camera not compared: acceptable.** `FightCamera` listens only to `FightController.ContactLanded` (grep: it is the only subscriber besides tests), that event and its order are untouched, the puff is not a camera target, and the smoke compares the contact lists of both runs (equal). The camera follows render-frame time, so two live runs cannot be compared tick by tick (the same reason the existing `BodyKeyNoRuleChange` check does it this way).
- **Reduced smoke pairings (one pairing and gap instead of every fighter, both stances, jab/cross/one-two, three target combos, two gaps): acceptable for PASS, but a real coverage gap at node level.** The geometry is covered for all pairs by the Core AC6 sweep, the mirror by AC5, the targets by the QA one-two test. What no test runs on real nodes: the southpaw stance, Ghost-as-attacker, the landing-limit gap (1.10/1.25 m), a lone body jab, and body-head. The adapter code has no pair-specific branches (one Apply path, one stance mapping reused from the existing punch code), so the remaining risk is low. The 300 s CI limit is the reason, and the time margin (11 s) says it cannot be widened inside this smoke. Recommend a follow-up that splits the smoke or runs the full matrix manually.
- **Southpaw premise of the AC6 orthodox-only sweep:** QA test `Southpaw_premise_the_left_and_right_punching_arms_are_exact_z_mirrors_for_every_fighter` confirms the left and right rest arms are exact Z-mirrors (1e-9) for both fighters, which justifies skipping the southpaw sweep.

## Tests added by QA
`tests/Core.Tests/QaGuardOpenAcceptanceTests.cs`, 8 tests, all pass: the southpaw-mirror premise (2 fighters in one fact) and the PlayerFighter-driven one-two with the target pairings the smoke does not run (body-head included) at two gaps: both hits open (exactly 2 `Open`), the struck channel is exactly 1 on both contact ticks, HeadOpen + BodyOpen never above 1, equal targets never dip between the hits, and the guard is at 0 within hold + return ticks of the last punch's end.

## API-drift and hygiene scan (`git diff --name-only main...HEAD`, 24 files)
- Godot 3 names (`Spatial`, `KinematicBody`, `.Translation`, `Connect("..", this, "..")`, `Godot.Object`, `OS.GetTicksMsec`, `EditorHint`, `[Remote]`, `[Puppet]`, `[Master]`, `.Instance()`, `VisualServer`, `Reference`, `MeshInstance`, `Position3D`) in changed .cs files: 0 hits. The word `yield` appears only as C# `yield return` in test iterators (not Godot 3 `yield(...)`). Obsolete APIs: the warnings-as-errors build is clean.
- New game code uses Godot 4 APIs only (`Node3D`, `MeshInstance3D`, `SphereMesh`, `BoxMesh`, `StandardMaterial3D` with `NoDepthTest`, `Engine.GetPhysicsFrames`, `QueueFree`).
- Absolute or user-specific paths added: none.
- External assets: no image, model, font, audio or .tres/.res/.import file added. Only `.uid` files for the two new scripts (expected).
- Protected paths (`.claude/`, `.github/`, `CLAUDE.md`, `docs/process/`, `global.json`, `.gitignore`, `.gitattributes`): not touched.
- `player-moves.json`, `fighters.json`, `footwork.json`, `camera.json`: unchanged (data diff is `hit-reaction.json` only, 47 added lines, existing keys unchanged).
- KB: every backticked path in `docs/kb` exists; every `project.godot` [input] action is in `docs/kb/input-map.md`; no input change in this task. kb-keeper still has to add the new files (GuardOpen, ImpactPuff, ImpactPuffNode, SmokeGuard) to the feature map.
- `git status` after the commands: clean apart from the new QA test file (no `Main.cs` tab rewrite).

## Spec claims checked against the code
- Guard opens only on landing punches: `FightController.StepOpponentGuard` starts it only when state is Jab or Cross, `PunchWillLand` is true, Phase is Startup and PhaseFrame is 1; far miss and short head miss have `PunchWillLand` false (AC4 tests and the smoke). Guard (S), slips and walking never start it.
- Puff only on the contact tick: `_puffSpawn` is set only where `ImpactLanded` is raised (Contact != None and PunchWillLand), spawned after `Apply` in the same tick, node frees itself at lifetime + 1.
- `ImpactExtrasSwitch` off: the guard tick gets no start and a false flag, no puff spawns, `Apply` gets `guardOpen` null (the early Restore check is unchanged), so poses equal the pre-feature poses (structural, plus the smoke's on/off comparison for non-arm nodes and the arm no-hit check). `HitReactionSwitch` off also turns both off.
- Fight rules, timing, input: no change to `PlayerFighter`, `PunchContact`, `HeadReachLimit`, `BodySurface`, `ProcessPhysicsPriority`, the camera or `player-moves.json`; the only new `FightController` code reads `Fighter` state and calls the opponent. The opponent re-pose happens inside the same physics tick.

## Risks and notes (none blocks PASS)
1. **Smoke time margin is thin: 289 s against `timeout 300`** (about 11 s, 3.7 percent). A slower CI runner can time the smoke out and fail the PR checks. If it does, the cut is to shrink the guard part further or split the smoke, not to raise the limit (protected path).
2. **Production size is about 468 lines added in src/ and game/scripts/** (about 20 removed), over the ~400 guideline; the smoke adds 352 and tests 807. The task is already on the full/mechanic route, so G1 stands; the Producer should still say so in the PR.
3. **Resting overlap numbers are larger than the spec's wording.** The AC6 printout shows the largest resting overlap at the closest gap (0.75 m) of 297 mm (Ghost on Ghost), 164 mm (Anvil on Anvil), 37 mm (Anvil on Ghost), 24.5 mm (Ghost on Anvil). Those glove-in-glove overlaps exist with no punch thrown (the #21 baseline), and X3 only keeps the punch from adding more than 10 mm. The spec's Known limitations quote "about 83 mm" as the closest body case, and the playtest wording says "up to about 8 cm"; the as-built numbers for same-boxer pairs are bigger. The PR text must quote the printed R numbers, not 83 mm. Not a defect of AC6 as defined, but a client-facing promise to word carefully.
4. **Upper arm graze:** body cross on Ghost at close range still overlaps the struck upper arm by up to 80.9 mm (body jab 44.8 mm). Printed, not failed, as the spec says.
5. **One-frame snap:** `attackFrames` is 1 for both kinds, so the guard is fully open on startup tick 1 (about 17 ms). The client accepted this at the second G2; it may look like a pop rather than a part. Only G3 can judge.
6. **Puff is unverified visually** (no window in headless): drawn with `NoDepthTest` so nothing hides it, but its size and look are only checked numerically. The puff's front point is computed from the posed glove sphere (centre plus radius along the glove's long axis).
7. Cosmetic: `work/22/plan.md` item D1 has leftover garbled text; `docs/specs/punch-contact.md` says the #22 spec is "DRAFT" while it is APPROVED; both are harmless (work/22 is deleted on shipping; docs/specs is the Producer's path).
8. Not covered anywhere: south-paw, Ghost-as-attacker and the landing-limit gap on real nodes (see judgement above).

## Defects
None (0).

## Client playtest checklist (G3), adjusted to what was built
1. **Head hit.** Same boxer on both sides. Walk in until the head jab (J, L not held) lands and "Contact" shows, then jab and cross (K) to the head. As the punch starts the opponent's gloves snap apart and down in one frame (about 17 ms), your glove goes between them to the face, then the guard closes smoothly after the punch. Judge whether the one-frame snap reads as a quick flinch or as a pop. At long range the glove should not visibly sink into a glove.
2. **Body hit.** Same distance, hold L: body jab, then body cross. The opponent's elbows swing out and the gloves rise and move apart in one frame. Your glove lands on the body, then the guard closes. Now walk all the way in (chest to chest) and repeat. The two boxers' gloves already overlap before you throw anything (deeply for the same boxer on both sides, about 16 to 30 cm in the printed numbers); the punch should add at most about 1 cm of extra overlap, and a graze of the opponent's upper arm on body punches is known.
3. **Flash.** On every landed punch a small pale flash (a round core with 8 short rays, drawn on top of everything) pops at the contact point and is gone in about 8 frames (jab) or 11 frames (cross). The cross flash is a bit bigger and lasts a little longer. It has not been seen by anyone yet (headless checks only): note whether it is visible, the right size, and not hidden. No flash from too far away, on a guard or a slip, or when Anvil's head jab falls short of Ghost's face.
4. **One-two.** J then K about a quarter second later: once head-head, once head then body (hold L for the K), and once body then head. The guard stays open between the hits with no close-and-reopen flicker; when the targets differ the gloves move smoothly between the head pose and the body pose. It closes once after the last hit and each landed punch gets its own flash.
5. **Nothing else changed.** The "Contact" text, camera push-in, punch timing and the opponent's feet behave as before. Try the other stance (southpaw) and the other boxer, since the smoke only ran Anvil on Ghost orthodox on real nodes. Guard (S) and slips (Q, E) are unchanged, and a punch from too far away leaves the opponent's guard untouched.
