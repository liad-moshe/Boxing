# Plan 53 (Producer checklist; developer extends)
- [x] game-designer: docs/specs/range-bands-reach.md
- [x] boxing-consultant: review spec section "Boxing claims for review"
- [x] G2 spec OK
- [x] developer, qa
- [x] kb-keeper

## Developer steps (test first, `dotnet test tests/Core.Tests` after each)
- [x] D1 `RangeTuning` parser (rangeBands + reach blocks, cross rules, E3 `CheckEngage`) in src/Core/RangeTuning.cs. Tests: AC1.1, AC1.2 (RangeTuningTests).
- [x] D2 Band rule `RangeTuning.Next`/`PlainBand` + `Bout.Band` (set after the one range query, start band from start gap, frozen after Result). Tests: AC12.1 (scripted + real bout with rangeProbe, probe once per tick), AC12.2, AC12.3.
- [x] D3 Live reach: `PlayerFighter.ReachMult` and `EffectiveReachM`, used by `InReach`; Bout sets both multipliers from `RangeSetup`. Tests: AC13.1, AC13.2 (player and CPU), AC-F3-3 reach part.
- [x] D4 AI defence read uses the player's effective reach (Bout hands the brain a tuning whose PunchReachM is scaled; the brain ctor stays tuning-only, AC9). Test: AC-F3-2; AC9 reflection tests stay green.
- [x] D5 Outside rest regen (`Stamina.Settle(guarding, resting)`, Bout passes band Outside; fighter drops it while punching). Tests: AC-F3-1; update F1 AC33.3 Outside test.
- [x] D6 E1/E2/E3 data checks across the roster (AC13.3: counting limit calls, limits vs engageGapM with effective reach; engageGapM <= effective reach; E3 shipped).
- [x] D7 Determinism and safety: AC-F3-3 (perStatPointShare 0, restRegenMult 1 equals pre-F3 trace; Anvil vs Anvil shipped), AC-F3-4 (two runs equal, budget test still passes).
- [x] D8 Adapters: GameSession.Range, FightController builds RangeSetup and head-reach limit uses effective reach, OpponentController same for the CPU table.
- [x] D9 Smoke (AC-F3-5): the landed-punch sweep (SmokeContact) now runs Ghost to his effective reach; CPU-as-Ghost edge not added (diff budget, reported).
- [x] D10 Data comments: fighters.json `_comment`, fight-feel.json top-level `_comment`, stamina `_comment` (restRegenMult now used).
- [x] D11 Run build (warnaserror), tests, build-solutions and the smoke (bounded timeout, no leftover processes); log.md line.

## QA fix 1 (defect 1: AC-F3-5 smoke missing)
- [x] F1 Smoke-only placement hook `Bout.PlacePlayerAtGap` (internal `PlayerFighter.PlaceAt`). Test: RangeReachTests `TheSmokeHookPlacesThePlayerAtAnExactGapThatTheNextTickKeeps`.
- [x] F2 game/scenes/smoke/SmokeRange.cs: Ghost vs Anvil and Anvil vs Ghost, AI on, player six kinds and CPU jab/cross, head and body, at effective reach and -0.01 m. Test: smoke section `range-edge`.
- [x] F3 Build, tests, build-solutions, smoke.
