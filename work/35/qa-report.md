# QA report, task 35 (earlier runs: PASS, see git history of work/35/qa-report.md)

## Playtest fix (stutter)

VERDICT: PASS

| Check | How verified | Result |
|---|---|---|
| Optimised HeadReachLimit equals the plain scan | QaStutterFixTests.HintedAndUnhintedLimitEqualTheScanForAnyHintAndTheCappedPlanIsMonotone: all roster pairs x Jab/Cross x both stances x 9 struck poses; hints 0, negative, 9, MaxValue, min, reach, reach+0.01, min-0.01/-0.02 and expected +-3 cm; no hint. Also asserts the capped plan is monotone in the gap at every cm (the bisection's precondition). | PASS |
| Empty / degenerate ranges (min == reach, min > reach) | ReachBelowMinimumSeparationAndEmptyRangesMatchTheScan | PASS |
| AI decisions unchanged | NewBrainMatchesTheOriginalBrainTickForTickOnRandomisedWalks: the pre-change AiBrain (HEAD~1, copied to tests/Core.Tests/RefAiBrain.cs) and the new one run in lockstep, 40 seeds x with/without a head-reach delegate x 3000 ticks of random gaps, own states and hits. Equal FighterInput, State, Plan, PlanBody and equal random-source call counts every tick. | PASS |
| Brain asks no more than before | NewBrainAsksNoMoreOftenThanOriginalAndCoarseTickCostIsSmall (5000 ticks) | PASS |
| AI-off identical | Bout.cs not in the diff; WithoutAnAiTheBoutNeverTouchesTheHeadReachQuery (0 queries in 500 ticks) | PASS |
| No new per-tick cost elsewhere | Bout with no query: 1500 ticks in about 9 ms (earlier probe 6000 ticks, 9 ms). With the real query wired in, all time is inside the query (28.6 s of 28.7 s in the probe); AFullBoutTickStaysUnderTenMsDebugWithTheRealHeadReachQueryWiredIn passes at < 10 ms per tick. Dev's test shows at most 1 query per tick and none when the gap is far. | PASS |

Commands (all foreground, with timeouts):
- `dotnet build Boxing.sln -warnaserror`: exit 0, 0 Warning(s), 0 Error(s).
- `dotnet test tests/Core.Tests`: exit 0, Passed 1475, Failed 0, Skipped 1 (run before I trimmed my own test's pose list for speed; the 6 QaStutterFixTests passed again afterwards, 54 s).
- `godot --headless --path . --build-solutions --quit`: exit 0.
- Smoke: exit 0, `SMOKE: PASS after 13960 physics frames`, no ERROR / SCRIPT ERROR / Unhandled exception. "ai" section 10597 ms for 636 frames (dev reported 26.2 s before).
- Godot-3 drift scan on changed .cs (AttackLook, AiBrain, PunchContact, HeadReachSpeedTests): no hits.
- External assets: none added.
- Processes: after `dotnet build-server shutdown`, tasklist shows no godot, dotnet or testhost left.

Observation (not a defect): in a Debug build one capped Head plan costs about 2 ms, so a confirmed hint (2 plans) is about 5 ms and the brain pays it on most ticks while the CPU is inside reach. That is about 15x better than the old 60-75 ms but is still about 30% of a 16.7 ms tick in Debug; Release build and a real window were not measured. If the client still feels hitching in a Debug run, the next step would be to skip the query when the player and AI poses and gap are unchanged.

Files written: tests/Core.Tests/QaStutterFixTests.cs, tests/Core.Tests/RefAiBrain.cs (test-only copy of the pre-change brain), work/35/qa-report.md.

Playtest checklist for the client:
1. Start a CPU bout and walk toward the opponent: movement stays smooth while it approaches and measures you (no hitching when it gets close).
2. Throw head jabs and crosses at the CPU: no freeze on the punch frame.
3. Let the CPU attack you for a full round: its jabs, crosses and one-twos come at the same rhythm as before.
4. Retreat and re-approach several times: the CPU re-engages without stalls.
5. Start a two-player or AI-off bout and throw head punches: no pause on the first head punch.
