VERDICT: PASS

# QA report, task 21 playtest fix (issue #21, PR #23, branch task/21-punch-contact-realism)

Scope: everything since the first QA PASS (ef32bb3). First QA verdict on this task was PASS (earlier version); this is the first QA of the playtest fix, so no second-FAIL escalation applies.

## What changed since ef32bb3 (verified with git diff ef32bb3..HEAD)
- Production code (src/, game/): NONE.
- Data: only `data/balance/hit-reaction.json`, and only four numbers plus the comment: jab hold 1 -> 2, return 16 -> 26; cross hold 2 -> 6, return 21 -> 44. Every peak, attackFrames, bodyHitHeadShare (0.25), stackCapShare (1.3), maxHeadDisplacementM (0.25) and every `contact.*` value is identical. `player-moves.json` and every other data file: unchanged.
- Docs: `docs/specs/punch-contact.md` (AC18, reworded playtest items 1-3), `docs/kb/feature-map.md` and `ui-map.md` (kb-keeper, from before the ship commit), `work/` files.
- Tests: `HitReactionTests.cs` (AC18 tests added), `HitReactionTuningTests.cs` (pinned shipped numbers updated), and my new `QaPlaytestFixTests.cs`.
- Protected paths (.claude/, .github/, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes): not touched. No governance banner needed.
- External assets: none. No image, model, font or audio file in `git diff main...HEAD` or since ef32bb3.

## Commands (docs/process/commands.md, in order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed: 0, Passed: 610, Skipped: 1 (pre-existing `CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap`), Total 611. Includes my 15 new tests |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (`git status` clean afterwards, Main.cs not rewritten) |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0; `SMOKE: contact ok (4624 checks)`; `SMOKE: PASS after 8055 physics frames (fight script included)`; 0 lines matching ERROR / SCRIPT ERROR / Unhandled exception |

## API-drift scan
Changed `.cs` files in game/ and src/ (`git diff main...HEAD`: 13 files incl. FightController, FighterAnimator, OpponentController, GameSession, Main, SmokeContact, SmokeFight, BodySurface, HitReaction, HitReactionTuning, PlayerFighter, PunchContact, TwoBoneArm) grepped for `Spatial`, `KinematicBody`, `.Translation`, `yield`, string `Connect("..", this, ..)`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`: 0 hits. Clean.

## KB check
Every backticked path in docs/kb/*.md exists (0 missing). Every `[input]` action in project.godot is listed in docs/kb/input-map.md (0 missing). No input change in this task.

## Acceptance criteria
| AC | How verified | Result |
|---|---|---|
| AC18 (a) jab then earliest-cancel cross | `QaPlaytestFixTests.The_gap_measured_from_real_key_presses_leaves_the_first_reaction_at_20_percent_or_more` (Jab/Cross, both sides): a real `PlayerFighter` driven by presses; earliest accepted K is 9 ticks after J; contacts 11 ticks (0.18 s) apart | PASS |
| AC18 (b) natural-pace jab then cross | same test, K pressed 0 to 9 ticks after the earliest cancel; contact gaps 11 to 20 ticks (0.18 to 0.33 s) | PASS |
| AC18 (c) cross then jab the first tick the cross is over | same test (Cross/Jab, both sides): earliest accepted J is tick 26; contacts 24 ticks (0.40 s) apart | PASS |
| AC18 (d) natural-pace cross then jab | same test, J pressed 0 to 18 ticks after the cross is over; gaps 24 to 42 ticks (0.40 to 0.70 s) | PASS |
| AC18 gaps match the spec formula | `Measured_gaps_equal_the_spec_formula_from_player_moves`: measured gap == jab.active + cross.startup + d and cross.total + jab.startup - cross.startup + d for every d | PASS |
| AC18 residual >= 20 % on all 4 channels | same theorem test, checked with the first Step on the contact tick (latency 0) AND one tick late (latency 1, the allowed opponent-processes-late case). Dev's own `HitReactionTests.The_first_reaction_is_still_at_least_20_percent...` also passes | PASS |
| AC18 lone jab / lone cross end | `A_lone_punch_settles_at_exactly_zero_on_its_last_tick_and_inside_the_ceiling`: jab reaches exactly 0 on tick 32 (0.53 s), nonzero on tick 31, ceiling 36; cross exactly 0 on tick 56 (0.93 s), nonzero on tick 55, ceiling 60; stays 0 afterwards. Dev's `A_lone_hit_ends_within_the_settle_ceiling` passes | PASS |
| Peaks, attack frames, stack cap, ceiling unchanged vs ef32bb3 | `Peaks_attack_frames_stack_cap_and_ceiling_are_unchanged_since_the_first_qa_pass` (literal values from ef32bb3) plus the JSON diff (only hold/return numbers changed) | PASS |
| AC10 stacking at the new gaps | `The_second_hit_adds_to_the_running_reaction_without_a_dip_and_stays_under_the_cap` (all four combo scenarios, every d, second hit with the other glove): no channel ever above stackCapShare x cross peak, no channel falls during the second rise (no dip), reaction ends at 0. QA's earlier `QaPunchContactAcceptanceTests` AC10 tests also still pass | PASS |
| maxHeadDisplacementM ceiling | `QaPunchContactAcceptanceTests.Head_front_at_the_stack_cap_moves_back_no_further_than_maxHeadDisplacementM` (anvil, ghost) | PASS |
| AC7 (dev test) | `PunchContactTests.A_surface_moved_back_by_a_reaction_is_reached_up_to_the_caps_and_never_entered` | PASS |
| AC7 (design-notes risk: longer residual) | New `The_second_punch_never_enters_the_surface_displaced_by_the_running_reaction`: every pair, both stances, every 2 cm gap 0.75 to 1.10 m, d = 0, 3, 6, ..., on EVERY tick of the second punch with the surface displaced by the stacked reaction. Jab then cross: 14,976 glove ticks, worst glove position 2.5 mm in front of the surface (never inside), 0 capped contacts. Cross then jab: 18,144 glove ticks, worst 7.8 mm in front (never inside; tolerance 10 mm), 82 contact ticks where the plan is capped (see note) | PASS |
| AC1 to AC6, AC8, AC9, AC11, AC12, AC16, AC17 | existing tests; HitReactionTuningTests shipped-number test updated by the developer, all others read the JSON and pass untouched | PASS |
| AC13 to AC16 (Godot adapter) | smoke `SMOKE: contact ok (4624 checks)` | PASS |

## Reworded playtest items 1 to 3 (reproducible as written?)
- Item 1 (jab settle "about half a second"): jab ends at exactly 0 on 0.53 s, every channel below 10 % of its peak from 0.45 s. Matches.
- Item 2 (cross "a bit under a second"): cross exactly 0 at 0.93 s, below 10 % from 0.80 s. Matches.
- Item 3a (J, then K about a quarter second later, sooner than 0.15 s does nothing): earliest accepted K is exactly 9 ticks = 0.15 s after J (verified). K pressed 15 ticks (0.25 s) after J gives contacts 17 ticks (0.28 s) apart; the jab reaction is still at 67 % of its peak when the cross lands (min over all four channels, tick before contact, one tick late). Reproducible as written. Anywhere from 0.15 s to 0.30 s after the J is at least 20 % (about 44 % at the slowest, per design notes).
- Item 3b (K, wait for the arm to return, then J about a quarter second later, about 0.6 to 0.7 s after the K): the arm is back when the cross ends on tick 26 (0.43 s). J pressed at tick 41 (0.68 s after the K) puts the contacts 39 ticks (0.65 s) apart; the cross reaction is still at 37 % of its peak (about 7.4 degrees of head pitch, 3 degrees of torso lean) when the jab lands. So yes, the second hit lands on a running reaction. Boundary: J pressed 0.30 s after the arm is back (0.73 s after the K) leaves about 24 %, the weakest point, and later than that the reaction is nearly gone. The wording "about a quarter of a second" is safely inside it, but a slower, relaxed 0.4 s wait will again look like a fresh bounce (it is outside AC18 on purpose).
- Item 3 "the pose never goes past a modest lean" and "a lone jab, then a lone cross ... calm recovery": covered by the cap and ceiling tests above.
- Items 4 and 5 unchanged and unaffected (no miss, guard, slip, stance, camera or arm change since ef32bb3).

## Side effect: longer lone-hit settle (for the client, no feel judgement)
- Lone cross: exactly 0 after 56 ticks = 0.93 s, every channel below 10 % of peak from 0.80 s (visibly at guard around 0.8 s). Lone jab: 32 ticks = 0.53 s, below 10 % from 0.45 s. Before: 0.35 s and 0.48 s.
- Nothing in the spec or ACs contradicts it: AC18 explicitly sets the ceilings at 0.6 s (jab) and 1.0 s (cross), playtest items 1 and 2 say "about half a second" and "a bit under a second", and the "slow and calm, without a snap" wording is in the Behaviour section. The smoothstep shape means no overshoot or oscillation; the per-tick change limits of AC8 only get easier. Camera, opponent root, legs and the rules are untouched.
- Smoke runs longer (8055 physics frames) but passes.
- Two things the client should know: (1) design alternative 3 in work/21/design-notes.md (cross return 36, lone cross 0.8 s) is the fallback if the cross feels sluggish, at the cost of cross then jab no longer stacking when the jab is pressed more than about 0.2 s after the arm is back; (2) a relaxed double jab is not covered (second jab loses the stacking above about a 25-tick gap).

## Notes (not defects)
1. Capped contacts: in a cross then jab with the opponent's head or chest still pushed back, 82 of 18,144 sampled glove ticks are contact ticks where the plan runs out of reach caps (lean 18 degrees, stretch 15 %) and the glove stops up to 7.4 cm short of the displaced surface, at the long end of the jab's reach (gap near 1.10 m). Never inside the surface. The spec allows a capped plan ("the glove stops at the cap and the gap is allowed; it never goes through the body", AC7 "up to the same caps"); the design notes anticipated it. The client may see the jab stop a few cm short of a head that is still rocked back when played from the farthest range.
2. Yaw (design notes): in a real one-two the two gloves turn the face opposite ways and the yaw channels are signed-summed, so the net face turn at the cross is smaller than a lone cross. Pitch, torso and rock back stack fully. Known, not a bug.
3. Skipped test `CameraQaTests.Two_contacts_in_the_same_render_frame_both_count_up_to_the_cap` is pre-existing, not related.

## Defects
None.

## Playtest checklist for the client (adjusted to what was built)
1. Walk in (D) and throw a jab (J) at close range, against both boxers (the taller gets hit on the face, the shorter on the chest): the glove stops on the body, the head tips back and turns a little (chest hit: barely, the upper body leans), then it eases back to guard slowly in about half a second.
2. Throw a cross (K): it hits visibly harder, the glove squashes briefly, "Contact: Cross" and the camera push-in still appear, and the opponent takes a bit under a second to settle (about 0.9 s; tell us if that feels sluggish, the fallback is a shorter cross recovery).
3. Combo timing, close enough that both punches show "Contact". (a) One-two: press J, then K about a quarter second later (pressing K sooner than 0.15 s after J does nothing). (b) Cross then jab: press K, wait until your arm is back at guard, then press J about a quarter second later (about 0.65 to 0.7 s after the K). In both, the second hit pushes the opponent further back from where it already is (no dip to upright, no second bounce from neutral), and after the last hit it eases back once in about a second; its feet never move. Then a lone jab and a lone cross: each one clean hit, calm recovery, no wobble.
4. Punch from too far away (no "Contact" text): the punch is as before, no reaction, no squash. Guard (S) and slip (Q, E) unchanged.
5. Repeat 1 to 3 with the other stance (character select, Up or Down) and the other boxer: the right glove hits, arms keep a natural length, both boxers stay fully on screen, camera as before.

## Files written by QA
- `D:\liad-moshe\Boxing\work\21\qa-report.md`
- `D:\liad-moshe\Boxing\tests\Core.Tests\QaPlaytestFixTests.cs` (15 tests, all pass)
