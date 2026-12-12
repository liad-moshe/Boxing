# Plan: task 35, step 1a (the opponent moves)

Each item: failing test first, then code, then `dotnet test tests/Core.Tests` green. Tick when done.

- [x] 1. PlayerFighter takes a moving opponent: `Tick(input, opponentX)`, walk bound recomputed each tick (AC4). Test: existing suite unchanged + a moving-opponent test (X within bounds, PunchInReach/Contact use this tick's gap).
- [x] 2. `AiRandom` (SplitMix64, [0,1)): same seed same sequence, range, pinned first five, different seed differs, no System.Random (AC2).
- [x] 3. `AiTuning.Parse` of data/balance/ai-opponent.json plus validation errors that name the key or plan (AC1). Test csproj copies the file.
- [x] 4. `AiBrain` Wait/Approach/Stalk + walk freeze B4, view record (AC6, AC7 brain part, AC8).
- [x] 5. `Bout` (B3 order, mirrored CPU, one range query per tick, hit outcome = today's Contact): AC5, AC6 (full bout), AC7, AC8, AC9 (probe count + reflection), AC3 (3 min determinism), AC10 Core budget.
- [x] 6. Adapter: `AiSwitch`, `GameSession.Ai`, FightController owns the Bout, OpponentController moves the CPU root and feeds footwork (AC11, AC12); Smoke turns the AI off for every old check and adds the 4 s AI check.
- [x] 7. Full checks: build, tests, build-solutions, smoke. Diff size. work/35/dev-notes.md.
