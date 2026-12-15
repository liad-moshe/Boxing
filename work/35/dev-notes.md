# Dev notes: task 35 step 3, the opponent defends

## What changed
- `src/Core/AiBrain.cs`: new state `AiState.Defend`; Part D (D1 read, D2 guard hold and slip press with side draw, D3 counter, D4 cooldown). About 120 lines with comments.
- `src/Core/AiTuning.cs`: two init-only dictionaries filled by `Parse` from the move data: `PunchReachM` (reach of each punch) and `SlipCounterPressTicks` (slip startup + punchCancelFromActiveFrame - 1). The brain still takes only `AiTuning` (rule P1: no fighter, no geometry, no delegate).
- `src/Core/Bout.cs`: unchanged. The brain needs no new input: it already gets the player's state, phase, phase frame and target in every `AiView`, and it spots a punch start itself (a punch state in Startup that was not already in Startup with a lower frame on the previous view). It queues a read for tick S + reactDelayFrames.
- Adapter (`OpponentController`, `FightController`): unchanged. The CPU's guard pose, slip pose and counter glove come from the existing `PoseBlend.From(Cpu, ...)` and the stance rules.
- Smoke: new `game/scenes/smoke/SmokeAiDefend.cs` (+ .uid) and one call in `SmokeFight.cs`; `SmokeAiDefence.cs` got a stance parameter on `DefenceRing` and its scripted-guard section now sets guard/slip chances to 0 in its own tuning copy.
- Tests: new `tests/Core.Tests/AiDefenceTests.cs` (28 tests with the theory rows). `TestData.AiNoDefence()` (shipped tuning with guardChance = slipChance = 0) replaces `TestData.Ai()` in the field of five older step 1a/1b/2 test classes (one line each: AiAttackTests, BoutTests, DefenceRulesTests, QaStep1a/1bAiAcceptanceTests). `AiTuningTests` still checks the shipped numbers.

## Decisions and deviations
- **Zero chances draw nothing.** A brain whose guardChance + slipChance is 0 returns before the D1 draw. Shipped data has 0.20 + 0.15, so the spec rule "one draw per eligible punch" holds for the game; with 0 the draws stay those of step 1b (the old QA test AC13 counts draws against a shadow generator while a random player punches). Used by tests and smoke only.
- **Draw order on the read tick:** r first; a slip then draws the side, then the counter number (3 draws for a slip, 1 for a guard or nothing).
- **Return from a defence:** to Stalk and `_stalkTicks` = 0 (the Stalk to Approach rule then runs on the same tick); after a counter, `EnterRecover` (this restarts the attack cooldown, as for any Recover entry).
- **Reads while in Defend** are dropped with no draw (state not in Approach, Stalk, Recover). Cooldown counts from the tick the defence starts: a read on read tick + 44 is dropped, on + 45 it draws (test AC28).
- No shipped data value changed.

## Tick margins observed (shipped data, reactDelayFrames 2)
- Jab (contact on tick 5 of the punch): guard is up on the contact tick (margin 0), slip Active starts on the contact tick (margin 0, both sides).
- Cross (contact on tick 7): guard and slip both up 2 ticks early.
- Counter: pressed on read tick + 9 (slip startup 3 + cancel frame 7 - 1); the cross is then Startup frame 1, chain length 1, brain in Recover.

## Shares (AC29, shipped seed, one head jab per second for 3 minutes)
176 head jabs reached: 53 defended (30 percent, limit 45), 20 slips, 4 counters (20 percent, limit 35). 177 body jabs reached, all landed.

## Checks
- `dotnet build Boxing.sln -warnaserror`: 0 warnings, 0 errors.
- `dotnet test tests/Core.Tests`: 1540 passed, 1 skipped (pre-existing), 0 failed.
- `godot --headless --path . --build-solutions --quit`: exit 0.
- Smoke (`--fixed-fps 60`, as CI): SMOKE: PASS, 15076 frames, 16.6 s total; the new `ai-defend` section 324 frames, 0.39 s (guard 224 ms, slip 158 ms).

## Size
Production about 150 lines (AiBrain 122, AiTuning 26), tests 590 lines (AiDefenceTests), smoke about 85 lines. Over the spec estimates for tests (150 to 200); systems touched: Core AI and the smoke only.
