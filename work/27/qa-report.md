# QA report, task 27, playtest fix 1 ("named or wait", rule C7), QA cycle 1 for this fix

VERDICT: PASS

Scope checked: commits e88ee66..HEAD (7b8c62e) on task/27-punch-variety-pace: `data/balance/player-moves.json`, `src/Core/{ComboTable,MoveSet,PlayerFighter}.cs`, `game/scenes/smoke/SmokeFight.cs`, the updated and new tests, the spec. Nothing in the developer's report was taken on trust: all four commands were re-run from a clean state (the two leftover `dotnet.exe` build servers were shut down with `dotnet build-server shutdown`, no `godot` process was running before the smoke).

## Commands (docs/process/commands.md, in order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 840, Skipped 1, Total 841 (the skip is `CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`, untouched by this fix). With the new QA file: Failed 0, Passed 856, Skipped 1, Total 857 |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (known editor-plugin noise only), `git status` clean afterwards |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS after 15768 physics frames (fight script included)`, `SMOKE: contact ok (17664 checks)`, no `ERROR`, `SCRIPT ERROR` or `Unhandled exception` anywhere in the 169 output lines |

Smoke flakiness: none seen. It passed on the first run on an idle machine (build servers stopped first, ran after command 3, nothing else running). The developer's camera-timing failures were not reproduced, so no re-run was needed; there is no failing line to report. The new smoke code of this fix (mashed K for 180 frames, J, K, J, J string, in both stances) is the part that ran green. A single run is not proof of zero flakiness, but nothing the fix edited is camera-related.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC1 (two new keys, bad copies) | `NamedOrWaitTests.Shipped_file_yields_the_two_new_keys`, `A_bad_copy_throws_naming_the_key` (8 cases: missing, string, number for the bool; missing, -1, 31, 10.5, "10" for the reset), `The_reset_accepts_its_range_limits` (0 and 30); QA `Shipped_numbers_are_the_ones_the_spec_table_is_written_for` pins 5/2/7, 7/3/10, skip 1, buffer 8, reset 10, true, cap 4. Data diff read: only the two keys and comments changed, no frame count, reach, buffer or list entry | PASS |
| AC3 (named follow-up of a jab, cross from Idle then jab is AC41) | `InputBufferTests` (amended), `QaStep1ReferenceModelTests` (random scripts, 4 data variants) | PASS |
| AC10 (named cancels only; switched-off copy = old behaviour) | `ChainAndComboTests` amended; `NamedOrWaitTests.Switched_off_...`; QA `The_two_switches_work_independently_of_each_other` (both off: K,K 1/21/41, K,J jab on 11, J,J,J third jab on 14; named-only: unnamed waits to 21; reset-only: double cross 31, K,J jab still cancels on 11) | PASS |
| AC11 (chain never past the longest entry, 4th press new chain) | `NamedOrWaitTests.The_chain_never_grows_past_the_longest_entry_...`, `Switched_off_the_chain_reaches_the_cap`; QA `The_five_mashes_...` (J,K,J then a cross on tick 40 with chain 1 and PhaseFrame 1) | PASS |
| AC12 (cross after a jab-with-L where no entry matches; flow skip) | `NamedOrWaitTests.A_target_that_matches_no_entry_...`; QA `Body_key_decides_a_named_cancel_by_the_target_of_the_press_tick_even_when_buffered_or_late` (copy with `jab, cross:body`: L pressed on a buffered tick 3 and released at once still starts the cross on tick 8 as a flow punch; no L = waits and expires; L inside the reset starts at once) | PASS |
| AC15 (reaction stacking, named pairs only) | `HitReactionTests` amended, in the 840 green | PASS |
| AC16 (target never changes timing except flow skip, name, named-follow-up decision) | `QaStep1ReferenceModelTests` plus QA `The_shipped_list_names_the_same_chain_whatever_L_does...` (J(L),K = "Body Jab, Cross to the Head", J(L),K(L) = "One-Two", identical start ticks) | PASS |
| AC40 (switched off = pre-fix; named chains tick-for-tick equal) | `NamedOrWaitTests.Switched_off_...` and `Every_named_chain_is_tick_for_tick...` (8 chains); QA `The_two_switches...` | PASS |
| AC41 (unnamed follow-up waits to F, expires when older than the buffer) | `NamedOrWaitTests.An_unnamed_press_starts_on_the_first_free_tick...` (4 cases, every t) and `..._tick_31_for_presses_from_tick_23`; QA `A_press_during_the_reset_starts_on_tick_31_when_made_on_tick_23_or_later_and_expires_before` (hand-typed: cross, then K or J on every tick 2..32: starts on 31 for 23..31, never for 2..22, 32 for 32) | PASS |
| AC42 (mashers) | `NamedOrWaitTests.Mashing_*`, `Alternating_*`, random-mash gap test; QA `The_five_mashes_of_the_spec_table...` with typed numbers: K every tick = starts 1, 31, 61, 91, 121, 151; J every tick = 1, 8, 31, 38, 61, 68; J,K alternating = 1, 8, 17, then 40; K then J = 1, 31; string over on tick 59 | PASS |
| AC43 (named timings and names) | `NamedOrWaitTests.Named_chains_keep_their_timing_and_names`; QA `Named_combos_keep_their_pre_fix_ticks...`: J,K starts 1, 8 (cross at PhaseFrame 2, name "One-Two" on tick 14, done in 26); J,J 1, 8; J,J,K 1, 8, 14 (gaps 7, 6; names Double Jab then Double Jab, Cross); J,K,J 1, 8, 17 (gaps 7, 9, done in 29; One-Two then One-Two-Jab) | PASS |
| AC44 (grace window) | `NamedOrWaitTests.A_named_follow_up_during_the_reset...`, `A_named_jab_after_a_jab_in_the_reset...`; QA `A_late_named_follow_up_inside_the_ten_tick_reset...` (jab then K on every tick 15..26: ticks 15..24 start at once as chain 2 / PhaseFrame 2 and report One-Two, 25 and 26 are chain 1 / PhaseFrame 1 with no name) | PASS |
| AC45 (slip clears reset, punch cancelled into slip, guard, new fighter) | `NamedOrWaitTests` slip/guard/new-fighter tests; QA `A_slip_in_the_reset_clears_it_and_the_counter_is_on_slip_tick_10...` (both slips, jab and cross priors, every d 1..10: counter on slip tick 10, chain 1, evade off), `A_punch_cancelled_into_a_slip_leaves_no_reset...`, `Punch_from_guard_and_a_fresh_fighter_start_on_the_press_tick`, `Guard_held_after_a_punch_changes_nothing...`, `A_new_game_after_a_punch_starts_with_no_reset` | PASS |
| AC46 (slip counter unchanged after a punch) | `NamedOrWaitTests.The_slip_counter_ticks_do_not_depend_on_a_punch_that_ended_just_before` (both slips, every press tick) | PASS |
| AC47 (smoke: 3 s mash, J,K,J,J labels) | Smoke exit 0 / SMOKE: PASS in both stances (the new code asserts at most floor(180 / 30) + 1 crosses, no two closer than 30 frames, labels "Combo: One-Two" then "Combo: One-Two-Jab", exactly 2 jabs started in J,K,J,J). The "checklist items 1 and 4" half: item 1 is checkable now; item 4 is a step-2 (hooks) item, see the note below | PASS (smoke part); client check pending at G3 |
| Unamended ACs touched by regressions (AC2, AC4 to AC9, AC13, AC14, AC17 to AC19) | whole suite green; `QaStep1ReferenceModelTests` 4 variants x 1500 seeds x 400 ticks; project.godot untouched so AC19 holds | PASS |
| AC20 to AC39 (steps 2 and 3) | not built; the hook and uppercut entries and cancel data are unchanged (`Step_two_and_three_combo_entries_and_moves_stay_inert`, QA `Hook_and_uppercut_data_stays_inert...`) | not applicable |

Extra checks asked for, all covered by the table above: K,K = 30 and K,J = 30 start to start; third jab of J,J,J on tick 31 (23 after the second); J,K,J,K fourth punch on tick 40; named combos 7 / 6 / 9 (One-Two, Double Jab, J,J,K, One-Two-Jab); late named follow-up inside the 10-tick reset; a press during the reset that expires with the 8-tick buffer; slip clears the reset (counter at slip tick 10); punch from guard unchanged; southpaw (QA `Southpaw_stance_data_changes_no_tick_of_the_move_rules`: 40 random scripts x 300 ticks, identical rows; PlayerFighter has no stance input, and the smoke ran both stances); body-key target; `namedCancelsOnly=false, unnamedResetFrames=0` reproduces the old numbers.

## Reference model review (`QaStep1ReferenceModelTests`)
Independent of `PlayerFighter` and `ComboTable`: it re-implements the order of a tick, the cancel matrix, the reset, and the combo prefix/match logic from the spec with string punch names, parsing `combo` and `combos.list` itself; it only shares the data values (frame counts) through `MoveSet`. It is run on shipped rules and on the pre-fix rules (4 variants, 600,000 compared ticks) with coverage guards (flow starts > 100, grace starts > 20, at least 6 combos seen, chain 4 never on shipped rules).
Sensitivity (mutations applied to a copy of the repo in the scratchpad, not to the working tree):
| Mutation of `PlayerFighter` | Reference model | QaFix1 (mine) | NamedOrWait (dev) |
|---|---|---|---|
| reset one tick longer | FAIL (2) | n/a | n/a |
| reset one tick shorter | FAIL (2) | n/a | n/a |
| any press may start inside the reset | FAIL (2) | FAIL (5) | FAIL (18) |
| chain not kept through the reset | FAIL (2) | FAIL (3) | FAIL (7) |
| reset never starts | FAIL (2) | FAIL (6) | FAIL (20) |
| named test ignores the press-tick target | passes (the shipped list has a suffix-free entry for every named path, so the target cannot change a decision; this is exactly what AC16 states) | FAIL (1) | FAIL (1) |
| slip no longer clears `_resetLastTick` | passes in all three | | | 
The last mutation is an equivalent mutant, not a gap: the slip branch of `Begin` empties the chain anyway, a slip lasts 24 ticks (longer than the 10-tick reset), and the counter punch is legal by the slip's own rules, so the cleared reset has no observable effect. The line is harmless defensive code matching spec C7.3.

## API-drift scan
Grep over all of `src/` and `game/` `*.cs` (a superset of the changed files) for `Spatial`, `KinematicBody`, `.Translation`, `yield`, `Connect("..", this, "..")`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`: no hits. The smoke additions use `Input.ActionPress`, `Input.ActionRelease` and `await NextFrame()`/`Frames()` helpers, all Godot 4.

## Other checks
- No external assets: the fix diff adds no image, model, font or audio file.
- No protected path changed (`.claude/`, `.github/`, `CLAUDE.md`, `docs/process/`, `global.json`, `.gitignore`, `.gitattributes`), `project.godot` untouched, no new input action (12 `[input]` actions, all listed in docs/kb/input-map.md).
- No absolute or user-specific path in any added line of the fix diff.
- KB: all 95 backticked repo paths in docs/kb exist. The fix itself did not touch docs/kb: feature-map.md still describes the step-1 keys without `combo.namedCancelsOnly` and `combo.unnamedResetFrames` and without the reset rule. That is for the kb-keeper step (already planned in the brief), not a QA failure.
- Hooks and uppercut data inert: confirmed (data diff, inert tests).

## Defects
None blocking. Notes (non-blocking):
1. Style only, in `src/Core/MoveSet.cs`: `var smallestStartup =Math.Min(` (missing space); in `src/Core/PlayerFighter.cs` `Begin`, the blank line before `_target = ...` was dropped. The build accepts both (no format analyser in the pipeline).
2. Spec wording: AC47 ends with "the playtest checklist items 1 and 4", but item 4 of the spec checklist is the step-2 hooks item (U and I keys, no such keys exist in this build). It cannot be performed in this PR. Suggest the designer reword AC47 to "item 1" (and the "mash U or I" sentence of item 4 stays for step 2). The checklist below is the as-built version.

## Playtest checklist for the client, as built (step 1 plus the fix)
1. **Mash test.** Hold K down or tap it as fast as you can: a cross leaves about every half second (30 ticks) and never faster. Mash J: a quick double jab (0.12 s apart), a short pause, then another quick double jab; the third jab comes about 0.38 s after the second. Mash J and K alternately: a quick One-Two-Jab (`Combo: One-Two`, then `Combo: One-Two-Jab`), then a pause of about 0.17 s after the glove is back, then a new string; never four in a row. Press K and then J straight away: the jab waits, about half a second after the cross started (the cross-then-jab that used to flow out like a combo).
2. **Named combos still fast.** One-Two (J, K), Double Jab (J, J), J, J, K ("Double Jab, Cross"), J, K, J ("One-Two-Jab"): they should feel exactly as quick as in the previous build. Hold L for the first J only, then K: "Body Jab, Cross to the Head". The name appears even when the punches miss the opponent.
3. **Late is still a combo, much later is not.** Throw J, then K a moment after the jab is back (up to about 0.17 s after the glove has returned): still `Combo: One-Two` and the cross is quick. Wait clearly longer: a plain cross with no name.
4. **Slips and guard.** Press Q or E right after any punch (even the same instant it ends), then J or K at any moment while the head is still moving: the punch always fires as the slip comes out, never "nothing happens", and it is not delayed by the punch you threw before. Hold S and press J: the jab fires out of the guard and the guard comes back up while S is still held. A single punch from standing still starts the instant you press it.
5. **Feel and the two open questions.** Walking with D is noticeably quicker and punches snap out and return faster than in the original game. Then answer: (a) is 0.5 s between two crosses (or a cross then an unnamed jab) the right feel, or should it be shorter or longer (one number, `combo.unnamedResetFrames`, 6 = 0.43 s, 16 = 0.6 s)? (b) J, J, J gives a double jab, a pause and a third jab: fine, or should a triple jab become a named combination (needs a boxing source first)? Also check once in southpaw (Character Select): everything above behaves the same with the other glove leading.

Not built in this PR, so not on this checklist: the hook (U, I) and uppercut (M, comma) items 4 and 5 of the spec checklist.

## Files written by QA
- `work/27/qa-report.md` (this file)
- `tests/Core.Tests/QaFix1NamedOrWaitTests.cs` (16 tests, all green; typed-in spec numbers, deliberately independent of the formulas in `NamedOrWaitTests`)

This is the first QA cycle for this fix (no earlier FAIL on it); no opus re-run is implied.
