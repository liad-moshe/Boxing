# Plan: task 35 step 3, the opponent defends (developer)

- [x] 1. AiTuning: add `PunchReachM` and `SlipCounterPressTicks` (init props set by Parse, from the move data). Covered by AiDefenceTests (AC26/AC28 use them).
- [x] 2. AiBrain: Defend state, player punch start detection from consecutive views, pending read (S + reactDelayFrames), D1 eligibility and the one draw. Tests AC26 (draw count per tick, guard/slip/nothing per r, kind and target; no draw in Wait/Tell/Attack/Defend, cooldown, gap above reach, CPU busy).
- [x] 3. D2 guard hold (exactly guardHoldFrames ticks) and slip press (side draw). Tests AC27 (real Bout, jab and cross, guard / slip left / slip right, tick margins printed, Blocked / Slipped) and AC28 hold frames.
- [x] 4. D3 counter (one draw on the read tick, press on the slip's first counter tick, chain length 1, brain to Recover) and D4 cooldown. Tests AC28.
- [x] 5. AC18 in Defend; AC3 determinism with defences; AC29 3-minute shares.
- [x] 6. Existing tests that assume a CPU that never defends keep passing (TestData.AiNoDefence, chances 0; shipped data untouched).
- [x] 7. Smoke: AC30 (CPU guard pose, slip pose, counter glove) with the real brain, short (SmokeAiDefend.cs).
- [x] 8. build (warnings as errors), full dotnet test, godot build-solutions and smoke; dev-notes.md.
