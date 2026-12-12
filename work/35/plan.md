# Plan 35 - AI opponent, STEP 1 (offence only)
Each item: test first (xUnit in tests/Core.Tests, "AC" = spec number), then code, `dotnet test tests/Core.Tests` green, tick.

- [x] 1. AiTuning parser + AiDataException; shipped file parses, every bad copy throws naming the key (AC1). Link ai-opponent.json into Core.Tests.
- [x] 2. PlayerFighter.OpponentX settable, upper bound follows it; fixed-opponent behaviour unchanged (existing tests untouched).
- [x] 3. PunchOutcome resolver, shared by both fighters (AC12).
- [x] 4. IRandomSource + SeededRandom (deterministic, in [0,1)).
- [x] 5. AiBrain: Start, Approach, plan pick, attack gap with head-reach query (AC5, AC6, AC9).
- [x] 6. AiBrain: Measure + tell, back to Approach on range loss (AC7).
- [x] 7. AiBrain: Attack for jab / cross / oneTwo (AC8).
- [x] 8. AiBrain: Recover with counter window and guard return; hit notice sends to Recover (AC10, AC11).
- [x] 9. Bout: tick order, perception delay, outcomes, hit notice, AI off equals lone fighter (AC2, AC3, AC4, AC15).
- [x] 10. Bout against scripted players: geometry bounds (AC14), CPU jab outcomes Blocked/Slipped/Landed/Missed (AC13), punch rate and counter window (AC16, AC17).
- [x] 11. ContactBanner label prefix (Blocked / CPU texts).
- [x] 12. Godot: AiSwitch, GameSession.AiTuning, shared AttackLook (moved from FightController), FightController uses Bout + player HitReaction + CpuLabel + Blocked text, OpponentController drives the CPU, Main wiring.
- [x] 13. Smoke: default AI off for existing checks, new SmokeAi (AC20, AC22 text, AC24, AC25, AC26) green.
- [x] 14. Final: build -warnaserror, test, build-solutions, smoke.
- [x] 15. Fix QA DEFECT-1: Bout also resolves a punch's outcome on the tick Contact is reported (both fighters); QaAiOpponentTests.EveryReportedPlayerContactHasAnOutcome now passes.
