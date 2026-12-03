VERDICT: PASS

# QA report, task 21 (issue #21, branch task/21-punch-contact-realism)

First QA cycle for this task (not a 2nd FAIL). Defects: 0. Non-blocking findings: 5 (see Findings).

## Commands (docs/process/commands.md, in order, run by QA)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) (re-run after adding QA tests: same) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 589, Skipped 1, Total 590 (581 passed + 1 skipped before QA tests; QA added 8). The 1 skip is the existing `CameraQaTests.Two_contacts_in_the_same_render_frame_...`, not in this diff |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (only the documented known-noise); `git status` clean afterwards, so Main.cs was not rewritten with tabs |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS after 7751 physics frames`, `SMOKE: contact ok (4624 checks)`; zero lines matching ERROR / SCRIPT ERROR / Unhandled exception |

## Other checks
- API-drift scan (changed .cs in game/ and src/ for Spatial, KinematicBody, .Translation, yield, string Connect(this), Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]): 0 hits. PASS.
- External assets: no image/model/font/audio/.tres/.res added; the only non-code additions are `SmokeContact.cs.uid`, data JSON and docs. PASS.
- Protected paths (`git diff --name-only main...HEAD`): nothing under .claude/, .github/, docs/process/, CLAUDE.md, global.json, .gitignore, .gitattributes. No governance banner needed. PASS.
- Data files: only `data/balance/hit-reaction.json` (new). player-moves, fighters, footwork, camera json unchanged; project.godot unchanged. PASS (AC2 data part).
- Existing tests: no existing test file modified; TestData.cs and Core.Tests.csproj only gain additions (the hit-reaction loader and the json link). PASS.
- Fight rules: `PlayerFighter` diff = new read-only `PunchWillLand` plus the Contact inequality moved into a shared private `InReach` (exactly what the spec asks). Same constant and `ReachEpsilon`. PASS.
- Camera code: no file named Camera* changed. `FightCamera` reads only `Position.X` of the two roots and `ContactLanded` (still raised at the same place). PASS.
- KB validity: every path-like backticked reference in docs/kb exists; every [input] action in project.godot is in docs/kb/input-map.md. PASS. Note: the feature-map row "Contact feedback ... The opponent does not react" is now stale; kb-keeper is the next role in the plan, so this is expected and is not a QA failure.

## AC table
| AC | Verified by | Result |
|---|---|---|
| AC1 data parse + bad copies | `HitReactionTuningTests` (shipped values; ~80 bad-copy cases: every key missing/wrong type, every range, the cross>=jab rule for 7 keys, message names the key; edge values allowed) | PASS |
| AC2 no rule change; PunchWillLand | `PunchWillLandTests` (gap 0.75..2.00 step 0.01, jab and cross, true on startup tick 1 exactly when a Contact later comes, constant through the move, Contact kind/phase/frame checked, false outside the punch); data files unchanged (diff); existing tests untouched and green | PASS |
| AC3 struck part, profile vs meshes | `PunchContactTests.Struck_part_with_the_shipped_roster_...` (Ghost->Anvil head, Anvil->Ghost torso, all 16 pairings by deepest-overlap rule), `BodySurfaceTests`; mesh agreement within 1 cm in smoke `CheckProfile` (head, neck, torso top and bottom, waist pivot) for every pairing | PASS |
| AC4 glove stops on surface, tiers in order, caps | `PunchContactTests.Glove_stops_on_the_surface_...` and `Every_pair_reaches_its_longest_gap_with_the_shipped_caps` (2x2 fighters x 2 punches x 2 stances x every 0.01 m gap, every tick); lean cap pinned by `The_shipped_lean_cap_is_the_smallest_whole_degree...`; smoke checks real glove nodes at contact | PASS (see Finding 1 on 18 vs 17.25) |
| AC5 limb lengths, elbow not above glove | same sweep, 1e-6; smoke AC15 reads the nodes (limb scale equal, <= 1 + maxArmStretch) | PASS |
| AC6 follows blend, no pop; missed punch absent | `Travel_lean_and_stretch_follow_the_pose_blend_...` (monotone in startup, full on active, per-tick change bounded); adapter: `LandedPunchLook` returns null unless `PunchWillLand`; smoke `MissedPunchUnchanged` (every node transform of both boxers identical to switch-off run, label hidden) | PASS (test has two decorative lines: Stance expression always Orthodox, `pose != default`; harmless) |
| AC7 moved-back surface | `A_surface_moved_back_by_a_reaction_is_reached_...` (jab then cross reaction poses, 3 gaps, every pair/stance) | PASS |
| AC8 envelope | `HitReactionTests.Head_hit_follows_the_smoothstep_envelope_for_every_channel` (jab, cross: 1e-9, never negative, per-tick bound, exactly 0 after), `Every_cross_peak_is_greater...` | PASS |
| AC9 signs | `Reaction_signs_follow_the_attacker_and_the_striking_glove_lane`, `Southpaw_jab_and_orthodox_jab_turn_the_face_opposite_ways...`; `HitReaction.Register` takes no struck-stance input | PASS |
| AC10 stacking | `A_jab_then_a_cross_stack...`, `Ten_contacts_one_tick_apart...` (developer; second contact only during rise/hold); QA `Second_contact_in_any_phase_of_the_first_stacks_to_min_of_sum_and_cap_without_a_jump` (5 combos, second contact on every tick of the first's envelope including the fall, mixed struck parts, all 4 channels, peak = min(a+peak, cap), no jump, exact 0) | PASS |
| AC11 no rule change with reactions | smoke `NoRuleChange`: look on vs off, same script (walk, jab, cross, one-two, back, jab, guard, slip), compared per physics frame on X, State, Phase, PhaseFrame, Contact, label, footwork tick, opponent waist, feet and root: identical; opponent root within 1e-6 of start every frame. Camera registered contacts: `ContactLanded` unchanged. | PASS (covers anvil vs ghost, orthodox) |
| AC12 mid-bounce | structural: `HitReaction` has no footwork input, `OpponentController` adds the reaction after the bounce and never touches its counter; smoke `NoRuleChange` compares footwork tick, waist and feet with hits landing at arbitrary bounce phases. The literal four phases (0, 9, 18, 27) are not driven one by one | PASS (weaker than literal, see Finding 3) |
| AC13 camera/frame | heads in frustum every frame in `NoRuleChange` (anvil vs ghost, orthodox); root unchanged; camera code unchanged; QA `Head_front_at_the_stack_cap_moves_back_no_further_than_maxHeadDisplacementM` (Anvil 0.218 m, Ghost 0.242 m, ceiling 0.25) | PASS with deviation (a) below |
| AC14 adapter timing and touch | smoke `LandedPunches` x 8 (2 fighters x 2 opponents x 2 stances): head moved the tick after contact, glove squashed, head pitch exactly at peak x share at `attackFrames` ticks after contact, head displacement bounded, root and height unchanged, glove front within tolerance + 1 cm at contact, part matches (head for Ghost->Anvil, torso for Anvil->Ghost) | PASS (see Finding 2) |
| AC15 limbs and missed punch | smoke (limb scale <= 1.15 and equal per tick; missed punch identical to switch-off run) | PASS |
| AC16 return to rest | smoke: after contact + attack + hold + return + 8 ticks every opponent part within 1e-4 of its guard pose; player parts at rest (squash gone) via `ExpectPoseAtRest`; also `HitReactionTests.Glove_squash_...` | PASS |
| AC17 body-hit head share | `Head_channels_scale_by_the_head_share_and_body_channels_do_not` (torso, neck; jab, cross), `A_zero_head_share_keeps_the_head_still_on_a_torso_hit`; part chosen by AC3; smoke checks the impact carries Head/Torso | PASS |

## Judgement of the known deviations
(a) AC13 camera-pose equality not compared run to run: ACCEPTED. The camera's only inputs are the two roots' X and the window aspect (`FightCamera.cs` lines using `_player.Position.X, _opponent.Position.X`), no camera file is in the diff, and the smoke proves both roots and the whole fight state are identical per physics frame with the look on and off. Pose equality is therefore structural. The stated reason (render-frame deltas are real time) is plausible: the camera runs in `_Process`. PASS.
(b) `contact.leanInMaxDeg` = 18: ACCEPTED with a note. Whole-degree reading of "smallest value in range"; the unit test pins that 17 fails. QA probe in 0.25 degree steps: 17.00 leaves 2 uncovered cases, 17.25 passes, so the strict minimum is between 17.0 and 17.25. The difference (under 1 degree of upper-body lean at the longest gaps) is not visible and the value is recorded in the JSON as the spec asks. Not a defect.
(c) OpponentController at physics priority -1, reaction starts one tick after Contact: ACCEPTED. Spec explicitly allows one tick of latency; the reason is sound (the player's plan then sees this tick's pose of the struck boxer). The smoke asserts the head has moved on the tick after contact and is at its peak `attackFrames` ticks after contact.

## Findings (non-blocking)
1. leanInMaxDeg 18 vs strict minimum about 17.1 (see (b)).
2. AC14 literal coverage in smoke: the jab is tested at reach minus 0.02 m (not exactly `reachM`) and the cross at minSeparation + 0.1 m; the jab is not tested close in and the cross not at long gap in the engine, and the check is skipped when the plan reports Capped (never the case with shipped data). The Core sweep covers every gap exactly, and the smoke only has to show that nodes match Core, so the risk is low.
3. AC13 heads-in-frame in the engine runs for one pairing and stance (Anvil player, Ghost opponent, orthodox). The other pairings rely on the Core ceiling test and the identical-root argument. AC12's four named bounce phases are not driven individually (structural argument above).
4. `maxHeadDisplacementM` and `follow.edgeMarginM` had no test using them; QA added the displacement ceiling test. It passes with little room for tuning (Ghost 0.242 of 0.25), so raising any peak or the stack cap will fail this test first, which is the intended guard.
5. Stale KB text ("the opponent does not react", no entries for hit-reaction, BodySurface, PunchContact, new smoke): for kb-keeper.

## Scope and size
Diff `main...HEAD` about 2500 lines including docs and work/. Production src + game is about 990 lines (src/Core: BodySurface 168, HitReaction 154, HitReactionTuning 154, PunchContact 205, PlayerFighter 10, TwoBoneArm 3; game: FighterAnimator +121, FightController +81, OpponentController +73, Main +15, GameSession +6), smoke about 300, tests about 860, against an estimate of 270-370 production and 300 tests. Producer already waived the 400-line trigger at G2. Code beyond what an AC strictly requires:
- `TwoBoneArm.Solve` fallback elbow direction normalised (3 lines, shared function). It is needed for the AC5 1e-6 length equality at a fully straight arm. Existing tests pass; the change only affects the degenerate "arm exactly straight" fallback by under 1e-6 (and a vertical straight arm, which cannot occur).
- Public `FightController.LastPlan`, `OpponentController.Struck` / `LastReaction`, `LastFootworkTick` already existed: small read-only hooks used by the smoke.
- `BodySurface` polylines (33 point head) and a bisection plan solver: size driven by the AC4 sweep tolerance of 1 cm; nothing else looks unrequested. No feature outside spec sections A and B (no X1 puff, no X3 guard opening) was found.
Nothing found that I would call scope creep.

## Playtest checklist for the client (G3), as built
Keys: D walk in, A back, J jab, K cross, S guard (hold), Q / E slip. Stance and boxer are picked on Character Select (Up or Down toggles the stance). Every item was checked against the code path it relies on.
1. Walk in (D) to a close gap and throw a jab (J). The glove should stop on the opponent's head or chest, not slide through it: with the shipped roster, a punch thrown by Ghost (taller) hits Anvil on the face, and a punch thrown by Anvil (shorter) hits Ghost on the chest. On a face hit the head tips back and turns a little; on a chest hit the head barely moves and the upper body leans and rocks back a few centimetres; it settles in about a third of a second (about 21 ticks) with no snap. Note: the opponent's own raised gloves can still look overlapped by yours (known limitation, follow-up #22).
2. Throw a cross (K) the same way. The cross should visibly hit harder and take a bit longer to settle than the jab; the glove squashes briefly (about 0.12 s) on the target; "Contact: Cross" and the camera push-in appear as before.
3. Throw a one-two (J then K quickly). The second hit adds to the first with no jump, the opponent never leans past a modest amount (cap 1.3 x a cross), settles after the last hit, and its feet and position on the floor never move.
4. Throw a punch from too far away (no "Contact" text). It looks and times as before, the opponent does not react at all, the glove never squashes. Guard (S) and slips (Q, E) look as before.
5. Repeat items 1 and 2 with the other stance and with the other boxer as yours. The right glove hits each time (lead glove for jab, rear for cross), arms keep a natural length (a slightly longer arm is acceptable only at the farthest range, at most 15 percent), and both boxers stay fully on screen with the camera behaving as before.

## Tests written by QA
`tests/Core.Tests/QaPunchContactAcceptanceTests.cs` (8 cases, all green): AC10 second contact in every phase of the first including the fall (5 cases), the head-displacement ceiling at the stack cap for both fighters (2 cases), and the lean-cap probe in quarter-degree steps (1 case, informational plus "18 passes").
