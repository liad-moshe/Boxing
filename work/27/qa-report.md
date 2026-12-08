# QA report: task 27, STEP 1 (pace, slip-then-punch buffer, punch from guard, chains, jab/cross combos, combo label)

VERDICT: PASS

First QA cycle on this task (no earlier FAIL). Branch task/27-punch-variety-pace at 0a1b397 plus one new QA test file (uncommitted).

## Commands (docs/process/commands.md, in order, re-run by QA)
| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | 0 | 0 Warning(s), 0 Error(s) (re-run after adding the QA file: same) |
| 2 | `dotnet test tests/Core.Tests` | 0 | Failed 0, Passed 787, Skipped 1 (the developer's count). With the QA file: Passed 791, Skipped 1, Total 792. The 1 skip is the pre-existing `CameraQaTests.Two_contacts_in_the_same_render_frame...` (not step 1) |
| 3 | `godot --headless --path . --build-solutions --quit` | 0 | no tracked file changed afterwards (Main.cs not rewritten) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | 0 | `SMOKE: PASS after 14984 physics frames (fight script included)`; 0 lines matching `ERROR`, `SCRIPT ERROR`, `Unhandled exception` |

## Other checks
- **API-drift scan** (changed .cs in game/ and src/: SmokeFight.cs, FightController.cs, ComboTable.cs, ContactBanner.cs, MoveSet.cs, PlayerFighter.cs): no hit for Spatial, KinematicBody, .Translation, yield, `Connect("`, Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]. CLEAN.
- **No external assets:** no image, model, font, audio, .tres/.res file in the diff. CLEAN.
- **Protected paths:** the diff touches none of .claude/, .github/, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes. CLEAN.
- **Absolute paths** in added lines of game/, src/, data/: none.
- **Input map:** `project.godot` is not in the diff; no new action (AC19). Every [input] action (fight_forward, fight_back, fight_jab, fight_cross, fight_guard, fight_slip_left, fight_slip_right, fight_body, ui_back, menu_*) is listed in docs/kb/input-map.md; every backticked path in docs/kb exists. KB still valid. Note for kb-keeper: the fight_jab, fight_cross and fight_guard rows and feature-map.md still describe the old rules (guard ignores punches, no buffer); they need the step-1 rules.
- **Steps 2/3 inert:** `moves.leadHook|rearHook|leadUppercut|rearUppercut`, the 7 hook/uppercut combos (entries 9 to 15), `reaction.hook`, `reaction.uppercut`, `aim.uppercutHeadHeightShare` and the new `visual` keys are in the data only. `MoveSet` reads only jab, cross and the slips; hook/uppercut combo steps parse with `State = null` and never match. The QA test `Step_two_and_three_combo_entries_and_moves_stay_inert` drives 100,000 random ticks: only the 8 step-1 names ever appear, and no state outside the step-1 set ever occurs. hit-reaction.json changes are additions only (existing values unchanged).

## QA test file (tests/Core.Tests/QaStep1ReferenceModelTests.cs, 4 tests)
An independent re-implementation of Part S and Part C written from the spec (hard-coded C1 matrix, tick order, buffer, counter window, chain cap, flow skip, most-specific combo rule, guard, walking, bounds), compared with `PlayerFighter` on every tick of 3000 random scripts (2 x 1500 seeds x 400 ticks = 600,000 ticks, `punchFromGuard` true and false, simultaneous presses, random L, guard, walking). It compares State, Phase, PhaseFrame, ChainLength, ComboName, GuardFrame, X, IsBlocking and IsEvading. Coverage guards in the test: over 100 ticks at chain length 4, over 100 flow-punch start ticks, at least 6 distinct combo names. Mutation check: changing the model's buffer expiry by one tick makes it fail at seed 0, so the model is sensitive. Result: no difference anywhere. Also pins the shipped step-1 numbers.

## Acceptance criteria (step 1)
| AC | How verified | Result |
|---|---|---|
| AC1 data parse and bad copies | `Step1DataTests` (shipped values, 20 bad-copy cases naming the key, 7 bad combo entries naming the entry, step-2/3 entries accepted); QA `Shipped_step_one_numbers_are_the_spec_values` | PASS |
| AC2 pace pins, jab < cross <= 1.5 jab | `Step1DataTests.Pace_numbers_are_the_issue_27_values`, `MoveSetTests`, QA pin test; old player-controls ACs re-run in updated PlayerFighterTests | PASS |
| AC3 buffer, press on every tick 2..last Active, expiry (tick 2 expires, tick 3 fires), never before Recovery | `InputBufferTests` (two tests); QA model fuzz | PASS |
| AC4 slip counter from Active frame 7, `max(t, C)`, IsEvading false, both slips, both stances | `InputBufferTests` (theory x4, stance glove test); QA fuzz | PASS |
| AC5 latest press wins; no slip-to-slip | `InputBufferTests`; QA fuzz | PASS |
| AC6 same-tick priority, loser dropped | `InputBufferTests` (all 15 press masks); QA fuzz (simultaneous presses) | PASS |
| AC7 target latched on the press tick | `InputBufferTests`, `HeadBodyTargetTests`; QA fuzz (body level is part of flow/combo matching) | PASS |
| AC8 punch from GuardRaising, Guarding, Idle+guard same tick; IsBlocking false; guard raises again | `PunchFromGuardTests`; QA fuzz | PASS |
| AC9 `punchFromGuard` false: old rule, buffered press waits for release within the window | `PunchFromGuardTests` (4 tests); QA fuzz with false | PASS |
| AC10 cancel matrix | `ChainAndComboTests.Exactly_the_matrix_moves_start_on_every_cancel_tick`, `MoveSetTests`; QA fuzz | PASS |
| AC11 chain cap 4, slip still allowed, capped press buffers and starts as chain 1 | `ChainAndComboTests` (5 tests); QA fuzz (chain length 4 reached many times) | PASS |
| AC12 flow skip (PhaseFrame 1 + skip, active/recovery unchanged, head/body suffix cases, first punch never skips) | `ChainAndComboTests` (3 tests); QA fuzz | PASS |
| AC13 combo names on first Active tick, most specific wins, ties earlier entry, misses count, chain restarts | `ChainAndComboTests` (5 tests); QA fuzz (names compared per tick) | PASS |
| AC14 upperBodyFrames <= smallest startup - skip; smoothed lean equals raw lean by the first Active tick (slip counter and flow punch, both stances) | `Step1DataTests.The_upper_body_smoothing_fits...`, `UpperBodyLeanTests` | PASS |
| AC15 reaction stacking over the new gap range; lone hits end in 36 / 60 ticks | `HitReactionTests`, `QaPlaytestFixTests` (gaps from a real PlayerFighter chain) | PASS |
| AC16 BodyHeld invariance of X/State/Phase/PhaseFrame/IsBlocking/IsEvading/chain length | `ChainAndComboTests.The_body_key_never_changes_the_move_timeline`; QA fuzz (body level is random) | PASS |
| AC17 `Combo: One-Two` label from the cross's first Active tick, cleared after `labelFrames` | Smoke (`SmokeFight.cs`, both stances); `ContactBannerTests` | PASS |
| AC18 Q then J 3 ticks later fires the counter; S held + J fires out of the guard and the guard returns | Smoke (both stances) | PASS |
| AC19 input map unchanged | `project.godot` not in the diff; `Smoke.CheckInputMap` passes | PASS |

Out of step 1 and not tested here: AC20 to AC39 (hooks, uppercuts); the data is inert, see above.

## Defects
None.

Observations (not defects):
1. A press while a capped chain's last punch is in early Recovery can expire before the free tick: after a 4-punch chain ending in a cross (10 recovery ticks), a press in the first 2 Recovery ticks is older than 8 ticks when the cross ends and is dropped. This is what the spec says ("if within bufferFrames"); the client may feel it as "the fifth punch of a long mash did nothing". Mention at the playtest.
2. A slip press that cannot start (during a slip's counter window) replaces a buffered punch in the slot (latest wins, per spec S1). Spec-conform.
3. `docs/kb/*` still describes the pre-step-1 rules in the input-map rows for fight_jab, fight_cross, fight_guard (kb-keeper's job, after this report).

## Playtest checklist for the client (step 1, as built)
Keys: **D** walk forward, **A** walk back, **J** jab (lead hand), **K** cross (rear hand), **L** hold = punch the body (the level when you press the punch key decides), **S** hold = guard, **Q / E** slip left / right. The controls hint at the bottom is unchanged. No new keys.
1. **Pace.** Walk in with D: it is quicker (2.0 m/s instead of 1.6). Tap J and K: each punch snaps out and back faster than before. Press J, K, J, K quickly: they flow into each other with no gaps. A fifth quick press does not extend a four-punch string; it waits for the string to end and starts a new one, or is dropped if you pressed it too early.
2. **Slip then punch.** Press Q (or E), then J or K at any moment while the head is still moving, even a few frames after the slip starts: the punch always fires as the slip comes out (earliest around 0.17 s after the slip starts), and the head stops dodging when the punch starts. Never "nothing happens". Pressing J and Q on the same tick gives the slip only.
3. **Punch from guard.** Hold S, then press J: the jab fires out of the guard, the gloves leave the guard pose for the punch, and the guard pose comes back (within about 0.05 s) while S is still held. Pressing S and J together also throws the jab.
4. **Combo names.** Press J then K quickly: `Combo: One-Two` appears under the Contact text for about one second. Try J, J, K (`Combo: Double Jab` then `Combo: Double Jab, Cross`); hold L only for the first J, then J then K (`Combo: Body Jab, Cross to the Head`); J, K, J (`One-Two-Jab`). The name also appears when the punches miss (stand out of range). The second punch of a named combination starts slightly sooner than a normal chained punch.
5. **Nothing else changed.** Contact text, camera push-in and the opponent's head reaction behave as before for each punch; L still aims the body (the aim label colour); after Esc and New Game, no punch from before starts by itself (a new fight scene builds a new fighter). There are no hooks or uppercuts yet (U, I, M, comma do nothing); those come in steps 2 and 3.
