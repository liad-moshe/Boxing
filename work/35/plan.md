# Plan: issue #35 step 4 (extra X1, the opponent's glove stops on you)

Spec: docs/specs/ai-opponent.md Part X, AC31 to AC37. No commits by the developer this step (the Producer commits).

## Core (src/Core), test first
STOPPED at item 5 (XD3): shipped limit below engageGapM, see the printed limits under item 5. Items 6 to 10 not started.

- [x] 1. `HeadReachTable` (Core type): `Build(kinds, limitOf)` calls `limitOf` once per kind; `CanReach(move, gap)` = `gap <= limit + 1e-9`, kinds not in the table reach. Test: AC31 (counting limit function, 2 calls, each limit in [minSeparation, reachM], every shipped plan's first Head punch limit >= engageGapM, printed, both CPU stances, every roster pair), New Game builds again (+2).
- [x] 2. Bout with the table on `Cpu.HeadReach` over the 3 minute script: counter unchanged after setup, one lookup per CPU Head punch start in reach, none for body, one range query per tick (AC32).
- [x] 3. Scripted CPU Head jab and cross at g1 (limit) and g2 (midpoint) and gaps above reach, plus a Body punch at g2 (AC33).
- [x] 4. Determinism with the table, brain reflection check, brain states/inputs/world X equal with the table removed (AC34).
- [ ] 5. If a shipped limit is below engageGapM: stop, report ESCALATE designer (XD3).

## Adapter (game/)
- [ ] 6. Extract `GloveSquashTracker` from FightController (squash counter and side), used by both nodes (XD4).
- [ ] 7. `FightController.Struck` (X3): the player's struck pose of the last tick.
- [ ] 8. `OpponentController`: table builder at Watch (AI on only, 2 calls, counter `HeadReachSetupCalls`), per-tick plan for the CPU arm while `Cpu.PunchInReach` (counter `PlanSolves`, `LastPlan`), squash on a Landed CpuStrike. Build solution.
- [ ] 9. Smoke `ai-glove` section (AC35 to AC37): AI off unchanged; AI on no punch equals HitReactionSwitch off poses; both stances, scripted Head jab, Head cross, Body jab at 3 gaps, surface checks every tick; walking player during a punch; counters. Existing smoke sections set AiSwitch before ReloadMain where they need the table.
- [ ] 10. Full checks: build -warnaserror, dotnet test, godot build-solutions, headless smoke. Report diff size and systems.

## XD3 result (item 5), printed by `HeadReachTableTests` (CPU boxer -> player boxer, both CPU stances give the same limits)
engageGapM 1.00. Jab reach 1.10, cross reach 1.25. Head reach limits (m):
- anvil -> ghost: jab 0.83, cross 1.00   (jab is BELOW engageGapM; the same in Orthodox and Southpaw)
- anvil -> anvil: jab 1.03, cross 1.24
- ghost -> anvil: jab 1.10, cross 1.25
- ghost -> ghost: jab 1.10, cross 1.25
Plans whose first punch is a Head jab ("Jab", "One-Two"; weights 40 + 30) would, for Anvil as the CPU against Ghost, start from the engage gap 1.00 m and short-miss every time (0.17 m beyond the 0.83 limit). The check test (`EveryPlanThatStartsWithAHeadPunchCanLandFromTheEngageGap`) is skipped with that reason; remove the Skip once the designer has fixed the data.
