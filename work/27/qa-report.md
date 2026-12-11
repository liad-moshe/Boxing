# QA report: task 27, step 2 (hooks, keys U / I)

VERDICT: PASS
Branch task/27-hooks. First QA cycle for step 2 (not a 2nd FAIL). 0 defects, 3 non-blocking notes.

## Commands (run in the order of docs/process/commands.md)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) (re-run after adding my tests: still 0/0) |
| 2 | `dotnet test tests/Core.Tests` | exit 0. Developer state: 1015 passed, 1 skipped (pre-existing skip). With my 22 added tests: 1037 passed, 0 failed, 1 skipped |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (known HotReload noise only); `git status` clean afterwards (Main.cs not rewritten) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: hooks ok`, `SMOKE: PASS after 22534 physics frames`; 0 lines matching ERROR / SCRIPT ERROR / Unhandled exception |

The two dotnet.exe processes on the machine (PIDs 2296 and 11248) were already running before my first command; they are not mine and were left alone. No godot process remained after the smoke.

## Other checks
- **API-drift scan** (changed .cs files, game/ and src/): no Godot 3 names. Only hit: the word "Translation" in an XML doc comment (FighterAnimator.cs:83, a description, not an API). The `yield return` hits in tests/ are C# iterators, not Godot 3 `yield`. PASS.
- **No external assets**: `git diff --name-only main...HEAD` adds no image, model, font or audio file. Added files: SmokeHooks.cs(+.uid), five Hook*Tests.cs, work/27 notes. PASS.
- **project.godot [input]** (AC28, AC19, step 1): diff adds exactly `fight_lead_hook` (physical 85 = U) and `fight_rear_hook` (physical 73 = I), one key each. Keycodes in the file contain no M (77) and no comma (44), so the uppercut keys do nothing. Nothing new on Escape (4194305), Enter, KpEnter, arrows or Space; no other action uses U or I (the smoke CheckInputMap asserts this too). PASS.
- **KB**: every backticked path in docs/kb exists. `docs/kb/input-map.md` does not yet list `fight_lead_hook` / `fight_rear_hook`. Expected: kb-keeper runs after QA (brief.md). Not a developer defect; kb-keeper must add both rows (handler `FightController._PhysicsProcess`, fresh press, `IsActionJustPressed`) and the step-2 hint text.
- **Step 1 regression**: AC1 to AC19 and AC40 to AC47 tests all green in the full suite (ChainAndCombo, InputBuffer, NamedOrWait, QaFix1, QaStep1ReferenceModel, PunchFromGuard, Step1Data); the step-1 jab/cross reference model (4 variants x 1500 seeds) still matches PlayerFighter.

## Independent tests I added (tests/Core.Tests/QaStep2HooksReferenceModelTests.cs, commit ea1fcdf, trailer Studio-Role: qa)
- **Reference model.** A second implementation of Part S, Part C and C7 (buffer, reset, named-or-wait, flow skip, C1 hand rule, chain cap, C3 specificity, slip counter window, guard, walking, per-hook reach and Contact kind). Frame counts, reaches and the whole combo list are hard-coded from the spec, not read from the data. It runs against PlayerFighter on 4 x 1200 random scripts (480,000 ticks each; hooks, straights, slips, guard, L, simultaneous presses) comparing State, Phase, PhaseFrame, ChainLength, ComboName, GuardFrame, X, Contact, Target, IsBlocking, IsEvading on every tick. No difference. Coverage is asserted: all 13 live combos reported (the 2 uppercut combos never), thousands of hook contacts of both kinds, >1800 flow hooks, max chain 3. A mutation check (model reset 10 -> 9) made it fail at once, so it is sensitive.
- **Hand-derived scenarios**: U,U waits to tick 32 (21+10+1) as a first punch; I followed by jab/cross/U/I waits to tick 35; J,U cancels at tick 8 with PhaseFrame 2 and reports "Jab, Hook" on tick 14; J,rear hook waits to 25; cross,U and cross,rear hook wait to 31 (both targets); U,K cancels at 11 and reports "Hook, Cross" on 17; J,K,U vs J,K,U(L) report "One-Two-Hook" / "One-Two, Hook to the Body" on tick 23 with the hook Target latched from the press tick; U(L),U reports "Double Hook" on 17 while head,body / body,body / head,head wait to 32; slip then hook, both slips, both hooks, every press tick 2 to 24, fires on max(press,10); mashing U gives 1, 32, 63, 94, 125; a held U starts exactly one hook.
- **Reach and Contact**: lead hook lands at gap 0.85 and 0.84, not at 0.86 or 1.15; rear hook the same at 0.96; Contact kind and tick (first Active) correct; a gap between lead-hook reach and the rear hook's does not land the lead hook.
- **Mapping**: PunchSide in both stances, Contact text `Contact: Lead Hook` / `Contact: Rear Hook`, jab and cross texts unchanged, camera push-in equals `crossM` for both hooks and `jabM` for the jab; reaction hook yaw equals the cross's, pitch < half the cross's, frame counts equal the cross's, and 300 random hook/jab/cross mixes never exceed `stackCapShare` x the cross's peak on any channel.
- **Lean (new coverage, the developer's UpperBodyLeanTests covers jab/cross only)**: 600 random scripts per stance with hooks, slips and flow punches. The smoothed upper-body yaw/roll/dip and the pelvis never step above their limits (50 deg full scale) and equal the raw lean on the first Active tick of every punch (more than 3000 punches, more than 1000 hooks, slip-into-hook exercised); full-scale yaw = 50 deg.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 to AC5, AC7 to AC13, AC17 (logic) | step-1 suites (all green) + step-1 and my step-2 reference models | PASS |
| AC6 (extended with LeadHook, RearHook after Cross) | HookRulesTests (same-tick priority) + my model's priority (SL, SR, J, K, U, I) over random double presses | PASS |
| AC14 (upperBodyFrames <= startup - skip; lean reaches raw) | Step-1/HookFootwork tests + `QaStep2HookLeanTests` (hooks, both stances) | PASS |
| AC15 (stacking, hook pairs) | HookReactionTests (developer) + my cap test | PASS |
| AC16 (BodyHeld only changes skip, name, named-follow-up) | HookRulesTests extension; my model compares with hook suffix entries over random L | PASS |
| AC17 to AC19 | step-1 smoke (ComboLabel, slip then jab, guard) + CheckInputMap; smoke PASS | PASS |
| AC20 data (moves, totals, reach range, cancel lists = C1, visual keys + ranges, reaction.hook rules) | HookDataTests + my data pin (frames, reaches, combo list = spec numbers) | PASS |
| AC21 timeline, Target, own reach, Contact kind, PunchSide both stances | HookRulesTests + my reach/Contact test + model | PASS |
| AC22 plan/pose sweep, bend >= 35 deg, contact within tolerance, never inside, head reach limit printed | HookGeometryTests (assertions on 2x2x2x2 pairs x gaps; printed: head reach limit equals reach for every pair, smallest elbow 35.0 deg) | PASS |
| AC22 elbow HINT never above glove centre; solved elbow printed | The hint is internal, no test observes it; verified by code review (`PunchContact.BuildPose`: `hint.Y = min(hint.Y, wrist.Y)`). Solved elbow printed: heads 0.21 cm, body 20.94 cm above the glove centre. See note 1 | PASS with note |
| AC23 outward arc 4b(1-b), exactly 0 in Active/Recovery, mirrored | HookGeometryTests (1e-9) | PASS |
| AC24 turn signs both stances, footwork blocks, pelvis share, smoothing | HookGeometryTests + HookFootworkTests + my lean test | PASS |
| AC25 reaction | HookReactionTests + my cap test | PASS |
| AC26 names, flow skip, U,U and I-pairs wait | HookRulesTests + my scenarios and model | PASS |
| AC27 push-in uses crossM | HookReactionTests + my camera check | PASS |
| AC28 input map and step-2 hint | smoke `CheckInputMap` + hint equality, my project.godot read | PASS |
| AC29 both stances, glove out at Startup, contact within tolerance, text, no penetration | smoke `SmokeHooks` + `LandedPunches` (hooks included, 19168 checks) | PASS |
| AC30 held U or I = one hook; out of range no reaction or text | smoke `SmokeHooks` (both stances, both keys) + my Sim hold test | PASS |
| Playtest-visible look (arc, bent arm) | G3 client playtest | pending G3 |

## Defects
None.

## Non-blocking notes
1. AC22 hint clause has no automated test (the hint is internal to `BuildPose`). The clamp is at the wrist, as Design H says ("the wrist, the glove centre"); the glove centre can sit up to `GloveOffset` below the wrist when the forearm points down, so strictly a hint could exceed the glove centre by that few centimetres. Not observable by the player. Suggest an optional later change: expose the hint for a test.
2. `HookGeometryTests` still prints "spec AC22 asks for none" for the solved elbow height; stale wording after the 2026-12-11 clarification, harmless.
3. docs/kb/input-map.md lacks the two new actions (kb-keeper is next).

## Client playtest checklist (step 2, hooks; the 5 items for G3)
1. Press U and I near the opponent (head, L not held): the gloves swing out to the side and come round into the side of the head, which turns away. Contact text reads "Contact: Lead Hook" / "Contact: Rear Hook". Far away nothing shows.
2. Hold L and press U, then I: the hook lands on the side of the body above the waistband, the arm stays visibly bent, the Contact text still names the hook.
3. Throw J then U ("Combo: Jab, Hook"), J, K, U ("Combo: One-Two" then "Combo: One-Two-Hook"), J, K, then U with L held ("One-Two, Hook to the Body"), U then K ("Hook, Cross"), U with L then U ("Double Hook"). The name shows even when the punches miss. Mashing U, I, or U then I leaves about a half-second pause between hooks; only the named pairs flow.
4. Hooks in both stances (start a southpaw fight): U always throws the lead glove (right in southpaw) and I the rear glove; the body turns one way for the rear hook and the other for the lead hook; the camera nudges in like a cross.
5. Press Q or E and then U or I at any moment while the head is moving: the hook always fires as the slip comes out, never "nothing happens". M and comma still do nothing (uppercuts are step 3); the controls hint reads "... U / I  hook ...".
