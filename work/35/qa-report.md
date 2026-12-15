# QA report: issue #35 step 2 (defence rules, both boxers)

Branch task/35-ai-opponent-defence, HEAD dab6747, working tree clean when QA started. First QA cycle on this step.

VERDICT: PASS

## Acceptance criteria
| AC# | How verified | Result |
|---|---|---|
| AC23 | `DefenceRulesTests.AC23_EveryKindAndTargetAgainstEveryDefenderStateGivesTheOutcomeOfH1ToH3ForBothAttackers` (11 rows: Idle, GuardRaising, Guarding, slip L/R x Startup/Active/Recovery, Jab Startup, Cross Active; 6 kinds x head/body x player and CPU as attacker = 24 cases per row), `AC23_TheTableCoversEveryOutcomeAtLeastOnce`, `HitRulesDecideH1ToH3OnTheDefendersFlags`. Expected values are written in the test from spec text (not from `HitRules`); the gap comes from the min `ReachM` in player-moves.json; defender states are reached by dry runs on real `PlayerFighter`s; the test asserts the strike's kind/target and the contact tick. | PASS |
| AC24 (a) One-Two vs held guard | `AC24_ACpuOneTwoToTheHeadAgainstAHeldGuardIsBlockedTwiceAndNeverLands` (real brain, shipped plan "One-Two"; both Blocked, `CpuHit` never set) + smoke `ai-defence/One-Two` (texts `You blocked: Jab`, `You blocked: Cross`, no player reaction, no Contact text, no push-in) | PASS |
| AC24 (b) slip | `AC24_ASlipWhoseActiveWindowCoversTheCpuJabContactTickIsSlippedAndOneTickOutsideItLands` (L and R; first and last Active tick Slipped, one tick either side Landed; startup/active frames read from data) + smoke `ai-defence/Jab` (`You slipped: Jab`, no hit) | PASS |
| AC24 (c) body jab through guard | `AC24_ACpuBodyJabAgainstAHeldGuardLands` (Core only; the smoke has no body-jab scenario, see notes) | PASS |
| AC24 (d) CPU guards | `AC24_AScriptedGuardingCpuBlocksThePlayersHeadJab` (via `CpuInputOverride`) + `A3A5_OnlyALandedPlayerPunchSendsAStalkingBrainToRecover` + smoke `ai-defence/cpu-guards` (`Blocked: Jab` on ContactLabel, `LastPlayerOutcome == Blocked`, ImpactLanded 0, ContactLanded 0, CPU pose still, camera `PeakPushInM == 0`) | PASS |
| AC25 | `AC25_WithACpuThatNeverGuardsOrSlipsEveryPlayerContactIsLandedAndACpuHitIsEveryCpuStrikeTheDefenderDidNotStop` (10800-tick script, real brain, every player Contact Landed; contacts > 0 asserted) + all step 1a/1b tests unchanged and green (1512 passed) + all earlier smoke sections (`ai-attack` etc.) unchanged and passing | PASS |

### Test strength (independent mutation check)
I copied HEAD into a scratch folder (production code in the repo was not touched) and broke the rules one at a time. `DefenceRulesTests` failed every time (failures in brackets):
slip evades hooks too (3); guard blocks body (3); slip evades body (3); brain's "player punch landed" counts any Contact (1); `CpuHit` set for any strike (2); attacker's flags used instead of defender's (9); GuardRaising blocks (1); any slip phase evades (6); banner prefix typo (1). The unmodified copy passes 22/22. No tautological tests found: the tests would fail if the rule were wrong, and numbers come from the data files (only `AttackTick = 30` and the LCG seed are typed, neither is a game value).

### Part H semantics (read in the diff, confirmed by the tests above)
- Blocked = defender `IsBlocking` (`State == Guarding`; GuardRaising excluded) and Head target, any kind. OK.
- Slipped = not blocked, `IsEvading` (slip Active), Jab or Cross, Head. `kind is ContactKind.Jab or ContactKind.Cross` binds as one pattern, so `evading && (kind is Jab or Cross)` is correct. Hooks, uppercuts, body never slipped; body never blocked. OK.
- Decided at B3 step 5 from the defender's state after both fighters ticked, one range query per tick, no geometry in the brain (P1 intact). OK.
- Effects in `FightController`: `ContactLanded` (camera push-in), `ImpactLanded` / glove squash (`_ticksSinceContact`), the player's hit reaction, and the brain's "player punch landed" flag are all gated on Landed. Blocked/Slipped give only their text. With `AiSwitch` off the outcome is Landed (unchanged behaviour). `OpponentController` reacts only to `ImpactLanded`, so the CPU does not react to a defended punch.
- Texts: `Contact:`/`Blocked:`/`Slipped:` (player's label), `Hit by CPU:`/`You blocked:`/`You slipped:` (HitTakenLabel), as in the spec. Test `TheBannerTextsFollowTheOutcome`.

## Commands (docs/process/commands.md order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 1512, Skipped 1 (pre-existing `CameraQaTests.Two_contacts_in_the_same_render_frame...`), 1 m 43 s |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` (commands.md form, real time) | exit 0, `SMOKE: PASS after 14752 physics frames`, 0 lines matching ERROR / SCRIPT ERROR / Unhandled exception. Wall-clock 247 s. New section `ai-defence`: 9649 ms, 579 frames (One-Two 191, Jab 168, cpu-guards 220). |
| 4b | CI form: `timeout 300 godot --headless --fixed-fps 60 --path . res://...Smoke.tscn` (as .github/workflows/ci.yml now runs it) | exit 0, `SMOKE: PASS`, 0 error lines, wall-clock **15 s** versus the 300 s limit |

Smoke vs the 300 s CI limit: the CI uses `--fixed-fps 60` (on main since #42), so it takes 15 s here and has large headroom. Only the old real-time form is near the limit (247 s, of which the new section adds about 10 s).

## Other checks
- API-drift scan (Spatial, KinematicBody, .Translation, yield, Connect("..", this, ..), Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]) over the changed .cs files in src/, game/ and tests/: 0 hits.
- No external assets: the diff adds no image, model, font or audio file (only `SmokeAiDefence.cs.uid`, a script uid).
- Protected paths (.claude, .github, CLAUDE.md, docs/process, global.json, .gitignore, .gitattributes): not in the diff. project.godot unchanged, so no new input action. No absolute or user-specific path added.
- KB: every backticked path in docs/kb exists and every project.godot [input] action is listed in docs/kb/input-map.md. docs/kb itself is not changed yet (kb-keeper's step; `feature-map.md` should mention `HitOutcome.cs`, the `Bout.PlayerStrike/CpuStrike/CpuInputOverride` members and `SmokeAiDefence.cs`).
- Diff size: about 110 production lines, 137 smoke, 442 test; 3 systems (Core, both adapters, smoke), within the route's limits.
- QA did not change production code and did not commit.

## Notes (not defects)
1. The dev plan item 8 mentioned "body jab lands" in the smoke; the shipped smoke has no body-jab scenario. The rule is covered by the Core test (AC24 body jab) and by the AC23 table, so AC24 is still verified. Playtest item 4 covers it by hand.
2. The smoke slip scenario presses the slip on the first visible Startup frame of the CPU jab; deterministic by seed, passed twice here (real-time and fixed-fps).
3. The `Contact:` GD.Print line now prints the banner name (`Lead Hook`) instead of the enum name; nothing parses it.
4. Known limitation per the spec: a blocked or slipped player punch still draws the player's glove to the CPU's face.

## Playtest checklist for the client (G3)
1. Start a fight and do nothing: the CPU bounces about a second, walks in and stops at jab distance; back away and it follows (step 1a, must still hold).
2. Wait near it: it stops, holds a moment, then throws a jab, cross, one-two or body jab. With no defence, your head or body snaps back and red "Hit by CPU: Jab" shows; afterwards it steps back (step 1b, must still hold).
3. Step back with A during its warning: the punch falls short with no red text. Jab it while it holds still or walks in: it backs off instead of attacking. Your own jabs still show "Contact: Jab" and the CPU still reacts and the camera still pushes in a little (items 1 to 3 hold).
4. (new) Hold S before its punch comes: its head punches show "You blocked: Jab" (and "You blocked: Cross" in a one-two) in red at the top, your boxer does not snap back, no "Hit by CPU" text. Its body jab still gets through ("Hit by CPU: Jab", you react). Do not hold S yet at the moment it lands (the guard needs a moment to come up): that punch still lands. Press Q or E just as its jab or cross starts: "You slipped: Jab" or "You slipped: Cross" and nothing hits you; pressing too early or too late still gets you hit.
5. Check for regressions: hold S or slip with the CPU not attacking and confirm nothing odd shows; the CPU never guards or slips yet, so your punches always show "Contact:" and it still reacts (step 3 adds its defence); the glove of a blocked or slipped CPU punch travelling to your face is a known limitation, not a bug.

VERDICT: PASS
