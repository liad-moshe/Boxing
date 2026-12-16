# Plan: issue #35 step 4 (extra X1, the opponent's glove stops on you)

Spec: docs/specs/ai-opponent.md Part X, AC31 to AC37. No commits by the developer this step (the Producer commits).

## Core (src/Core), test first
Item 5 (XD3) was escalated and resolved by the designer: engageGapM is now 0.80 (data, not edited by the developer).

- [x] 1. `HeadReachTable` (Core type): `Build(kinds, limitOf)` calls `limitOf` once per kind; `CanReach(move, gap)` = `gap <= limit + 1e-9`, kinds not in the table reach. Test: AC31 (counting limit function, 2 calls, each limit in [minSeparation, reachM], every shipped plan's first Head punch limit >= engageGapM, printed, both CPU stances, every roster pair), New Game builds again (+2).
- [x] 2. Bout with the table on `Cpu.HeadReach` over the 3 minute script: counter unchanged after setup, one lookup per CPU Head punch start in reach, none for body, one range query per tick (AC32).
- [x] 3. Scripted CPU Head jab and cross at g1 (limit) and g2 (midpoint) and gaps above reach, plus a Body punch at g2 (AC33).
- [x] 4. Determinism with the table, brain reflection check, brain states/inputs/world X equal with the table removed (AC34).
- [x] 5. XD3: resolved (engageGapM 0.80); the Skip on the engage-gap test is removed.

## Adapter (game/)
- [x] 6. Extract `GloveSquashTracker` from FightController (squash counter and side), used by both nodes (XD4).
- [x] 7. `FightController.Struck` (X3): the player's struck pose of the last tick.
- [x] 8. `OpponentController`: table builder at Watch (AI on only, 2 calls, counter `HeadReachSetupCalls`), per-tick plan for the CPU arm while `Cpu.PunchInReach` (counter `PlanSolves`, `LastPlan`), squash on a Landed CpuStrike. Build solution.
- [x] 9. Smoke `ai-glove` section (AC35 to AC37): AI off unchanged; AI on no punch equals HitReactionSwitch off poses; both stances, scripted Head jab, Head cross, Body jab at 3 gaps, surface checks every tick; walking player during a punch; counters. Existing smoke sections set AiSwitch before ReloadMain where they need the table.
- [x] 10. Full checks: build -warnaserror, dotnet test, godot build-solutions, headless smoke. Report diff size and systems.

## XD3 result (item 5), printed by `HeadReachTableTests` (CPU boxer -> player boxer, both CPU stances give the same limits)
RESOLVED: engageGapM is now 0.80 (was 1.00), so every limit below is at or above it (lowest 0.83). Jab reach 1.10, cross reach 1.25. Head reach limits (m), as printed:
- anvil -> ghost: jab 0.83, cross 1.00   (jab is BELOW engageGapM; the same in Orthodox and Southpaw)
- anvil -> anvil: jab 1.03, cross 1.24
- ghost -> anvil: jab 1.10, cross 1.25
- ghost -> ghost: jab 1.10, cross 1.25
Plans whose first punch is a Head jab ("Jab", "One-Two"; weights 40 + 30) would, for Anvil as the CPU against Ghost, start from the engage gap 1.00 m and short-miss every time (0.17 m beyond the 0.83 limit). (That was with engageGapM 1.00.) `EveryPlanThatStartsWithAHeadPunchCanLandFromTheEngageGap` is active.

## Notes from the build
- The CPU's arms are posed by `OpponentController.PoseAfterTick`, called by the fight node at the end of its tick (not in the priority -1 pass), so a CPU punch is planned from the same tick's gap and the player's struck pose of the same tick. With the one-tick-old gap a walking player would sit about 3.3 cm inside the glove (over the 2 cm AC37 tolerance). The hit-reaction latency of the player's punches (opponent node first) is unchanged. This also makes the X3 "one tick old" limitation not apply to the CPU's glove.
- `QaStep1aAiAcceptanceTests.Qa_AC6_ACpuHoldsItsGroundWhenThePlayerWalksInOnIt` assumed the player could get inside engageGapM (1.00) within the 60-tick start delay; with 0.80 it uses a 120-tick delay.
- Existing smoke checks of the CPU's glove "extension" (ai-attack jab and cross, ai-defend counter) now compare with the plan's travel (a punch in reach stops on the player), as the spec's interaction note allows for.
