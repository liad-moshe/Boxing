# QA report, task 35 (AI opponent, step 1)

VERDICT: FAIL (1 defect). First FAIL on this task.

## Commands (docs/process/commands.md order)
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 1: Failed 1, Passed 1464, Skipped 1 (the 1 failure is QA's DEFECT-1 test; the developer's tests all pass) |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS` present, no `ERROR` / `SCRIPT ERROR` / `Unhandled exception`; ai/landed Orthodox + Southpaw, ai/blocked, ai/new-game all ran |

## Other checks
- API-drift scan (changed .cs in game/ and src/ for Spatial, KinematicBody, .Translation, yield, string Connect, Godot.Object, OS.GetTicksMsec, Engine.EditorHint, [Remote], [Puppet]): no hits.
- No external assets: the diff adds no image, model, font or audio file.
- KB: every backticked path in docs/kb exists; every project.godot `[input]` action is listed in docs/kb/input-map.md. docs/kb is not yet updated for #35 (kb-keeper is still to run).

## Acceptance criteria (step 1 only; AC18, AC19, AC27, AC28 are step 2, out of scope)
| AC | How verified | Result |
|---|---|---|
| AC1 | AiTuningTests; QA: QaAiOpponentTests (missing block x8, non-number, non-object block, every frame key fractional, min>max, tell>min, guardFrames>pauseMin, chance/weight/distance ranges, range endpoints accepted) | PASS |
| AC2 | BoutTests.WithoutTheAiTheBoutIsTodaysFixedOpponent (10800 ticks); QA: AiOffTheOpponentNeverActs... (opponent input empty, Idle, X fixed, no Blocked/Slipped, jabs Landed) | PASS |
| AC3 | BoutTests.TheOpponentIsJustAFighterFedByTheBrain (replay, 10800 ticks) | PASS |
| AC4 | BoutTests.SameSeedSameBoutDifferentSeedDiffers; QA: ScriptedRollsGiveTheSameBoutEveryTime (scripted source), EachPlanRollIsExactlyOneDraw... | PASS |
| AC5 to AC9 | AiBrainTests (developer) plus QA OneTwoCrossesOnTheFirstJabRecoveryTick... | PASS |
| AC10, AC11 | AiBrainTests; QA AHitNoticeSendsTheBrainToRecover... (Recover next tick, no press after hit) | PASS |
| AC12 | PunchOutcomeTests (all punches x targets x defender states) | PASS |
| AC13 | BoutTests.ACpuJabIsBlockedSlippedLandedOrMissed; QA: Cpu cross slipped by Q and E, body cross Landed | PASS |
| AC14, AC15 | BoutTests (gap, bounds, call order, perception delay) | PASS |
| AC16, AC17 | BoutTests (10 seeds x passive/guarding: 12 to 36 per min; counter window; Landed at 22/52, Blocked at 53); QA: player jab into raised Recover guard is Blocked, banner text `Blocked: Jab`, no Landed impact | PASS |
| AC20 | Smoke ai/landed (idle, walk, feet step, heads in frame every frame) | PASS |
| AC21 | Smoke ai/landed: CPU glove front vs player surface, touch and penetration tolerance, both stances. Penetration for Blocked / Slipped CPU punches is not checked anywhere (spec Known limitation Q3, client accepted) | PASS (Landed only) |
| AC22 | Smoke: Landed text and player rock, no root move; Blocked text, no reaction. Slipped and Missed CPU text: Core outcome tests only (no Godot smoke); text built by `$"CPU {State}: {outcome}"`, read in code | PASS (Slipped/Missed Godot text by code reading) |
| AC23 | Smoke (all existing checks pass with AI on where they do not need a fixed opponent) and no camera push-in on CPU punches (playerContacts == 0 in smoke) | PASS, but see DEFECT-1 |
| AC24 | Smoke existing sections run with AiSwitch off and pass | PASS |
| AC25 | Smoke ai/new-game | PASS |
| AC26 | Smoke CheckInputMap unchanged, project.godot untouched | PASS |

## Defects
**DEFECT-1 (AC23 / punch-contact regression): a player punch whose reach is only reached on a later Active tick gets Contact but no outcome, so it shows a bare text and does not land.**
- Cause: `PlayerFighter` reports `Contact` on any Active tick where the punch is in reach (src/Core/PlayerFighter.cs:237), but `Bout` resolves `PlayerOutcome` only on the first Active tick (`PunchOutcomes.IsFirstActiveTick`). Now that the CPU moves, it can walk into reach during the player's 2 to 3 Active ticks. First Active tick: Missed (out of reach). Later Active tick: `Contact` set, `PlayerOutcome` null.
- Consequence in FightController.cs:178-184: `landed` is false, so no `ContactLanded`, no `ImpactLanded`, no camera push-in and no CPU reaction, and the banner shows `_bout.PlayerOutcome.ToString()!`, which for null is an empty string, so the Contact label reads `: Cross` (or `: Jab`). Before this task (fixed opponent) that punch would show `Contact: Cross` and land.
- Reproduce: `dotnet test tests/Core.Tests --filter "FullyQualifiedName~QaAiOpponentTests.EveryReportedPlayerContactHasAnOutcome"`. Fails with: press 105 cross (contact on tick 114), press 106 cross (114), press 112 jab (118), all against `ScriptedRandom(Jab, Head, Low, Low, Low)` and a player that presses one punch while the CPU approaches. The same probe with AI off (`WithTheAiOffEveryReportedPlayerContactAlsoHasAnOutcome`) passes, so AI-off behaviour is unchanged.
- Fix direction for the developer (not done by QA): resolve the outcome on the tick Contact is reported (or the first Active tick if none), so every non-None `Contact` has an outcome; then re-check the CPU side the same way (`OpponentOutcome`, CPU `PunchWillLand` at a later Active tick when the player walks in).

## QA tests written
- tests/Core.Tests/QaAiOpponentTests.cs (24 tests; 23 pass, 1 fails on purpose to prove DEFECT-1). Covers: AC1 validation edge cases, AC2 AI-off, scripted-source determinism and draw counts, One-Two cross timing, Slipped cross by either side, slip then counter, Blocked-Jab banner text, hit notice, outcome-per-contact probe.
- Not testable in Core, left to playtest: glove penetration of the player for Blocked/Slipped CPU punches; `CPU Cross: Slipped` / `Missed` label text in the engine.

## Playtest checklist for the client (step 1)
1. Start a fight and do nothing. For about a second the opponent bounces, then walks in with its feet stepping, stops at punching distance, waits a moment, then throws a jab, a cross or a quick jab-cross. `CPU Jab: Landed` (or Cross) appears and your head or body rocks back; your feet and body do not slide. Then it backs off, its guard comes up, and only then does it come again.
2. Hold S as it comes in: `CPU ...: Blocked` and no rock. Release and press Q or E as it stops and starts its punch: head punches show `CPU ...: Slipped` (body punches still land). Walk out of its range: `CPU ...: Missed`.
3. Counter right after its attack, while it backs off and before its gloves rise: your `Contact: Jab` text, camera push-in and its rock-back appear. Too late (gloves up): `Blocked: Jab`, no reaction. Also try jabbing just as it walks into range: the text must read `Contact: ...` or nothing, never a bare `: Jab` (DEFECT-1). Both boxers stay on screen the whole time.
4. Play a minute in each stance and against both boxers: its jab uses its front glove, its cross its back glove (mirrored for southpaw); its glove stops on your head or body (through-the-guard on a block is accepted). Escape then New Game starts fresh with the opponent back at its start. It should feel beatable: no long flurries, always a window to hit back.
5. Press nothing for 3 minutes and then guard for 3 minutes: it keeps attacking about every 2 to 3 seconds (roughly 12 to 36 punches a minute) and never gets stuck or stops attacking.

---

# Re-run after the DEFECT-1 fix (commit 302b208, Bout.Tick change)

VERDICT: PASS (0 defects). The earlier FAIL is now closed; this was the first FAIL, so no opus escalation.

## DEFECT-1
- Fix in src/Core/Bout.cs: the outcome is resolved on the first Active tick, and again on any tick where `Contact != None` (the single tick the fighter reports Contact, guarded by `_contactReported`).
- `QaAiOpponentTests.EveryReportedPlayerContactHasAnOutcome` (the repro) now passes. The AI-off twin still passes, so AI-off behaviour is unchanged.
- New regression probe (added to tests/Core.Tests/QaAiOpponentTests.cs): `EveryReportedCpuContactHasAnOutcomeAndEachPunchReportsContactOnce`. The player walks toward and away from the CPU for 1500 ticks on 3 axis patterns. Every CPU Contact has an outcome, and no punch reports Contact twice. It passes.
- Double-resolve review: Contact is reported at most once per punch, so a punch resolves at most twice (first Active tick, then the Contact tick if later). The first-tick resolution is Missed in that case, then Landed/Blocked/Slipped on the Contact tick. A CPU outcome is not overwritten within the same tick. Side effect to know about: a CPU punch that first misses then connects shows two texts (Missed, then the real result). That is the intended result of the fix, not a defect.

## Commands
| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | Failed 0, Passed 1465, Skipped 1 (before adding the new probe); `QaAiOpponentTests` re-run after adding it: 25 of 25 pass |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 |
| 4 | `godot --headless --path . res://game/scenes/smoke/Smoke.tscn` | exit 0, `SMOKE: PASS` present, no `ERROR` / `SCRIPT ERROR` / `Unhandled exception` |

## Other checks
- API-drift scan on added lines of changed .cs: no hits.
- No external assets added (no image, model, font or audio file in the diff).
- KB: unchanged since the first run (no docs/kb edits in this fix); kb-keeper for #35 is still to run.
- All acceptance criteria rows from the first run stand; AC23 is now a clean PASS. AC18, AC19, AC27, AC28 are step 2, out of scope.

## Playtest checklist
Unchanged from the first run (items 1 to 5 above). Item 3 now reads: jabbing just as the CPU walks into range gives `Contact: ...` with the push-in and rock-back, or nothing, never a bare `: Jab`.

FINAL: PASS
