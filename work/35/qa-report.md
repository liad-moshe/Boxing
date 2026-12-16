VERDICT: PASS (0 defects; 3 non-blocking coverage gaps listed below, for the Producer to accept or send back)

Task 35, step 4 (extra X1: the CPU's glove stops on the player; CPU head-reach table). Branch task/35-ai-opponent-glove-stop at 336e0f1. First QA run on this step (not a 2nd FAIL).

## Acceptance criteria

| AC | How verified | Result |
|---|---|---|
| AC31 table built with 2 counted limit calls, limits in [minSeparationM, reachM], every plan opening with a Head punch has limit >= engageGapM (every roster pair, both stances), AI off builds nothing, New Game builds again | Core: `QaStep4AiAcceptanceTests.Qa_AC31_TheLimitIsTheLastGapWhereTheHeadPlanStillTouches...` (theory, every CPU/player/stance combination, also checks the limit against `Plan(...).Capped` at limit and limit+0.01, independent of `HeadReachLimit`), `Qa_AC31_ATableHoldsPlainDataAndANewGameBuildsAgain`; developer's `HeadReachTableTests`. Smoke `ai-glove`: `setup scans 2`, `limits jab 0.83 cross 1.00` both stances. Smoke `ai`: AI off gives `HeadReach is null`, `HeadReachSetupCalls == 0`. Code review: the only `HeadReachTable.Build` call is inside `if (AiSwitch.Enabled)` in `Watch` | PASS |
| AC32 0 limit calls in 10800 ticks, one lookup per in-reach CPU Head punch start, none for body, 10800 range probes | Core: `Qa_AC32_...` (3 pairings, seeds 1/4242/99, a different script from the developer's, the lookup count is asserted tick by tick: 0 outside a punch start, 1 on an in-reach head start, 0 on a body start, probes == 10800, setup counter still 2 at the end) | PASS |
| AC33 g1 = limit lands, far end of reach is a short miss, body ignores head reach, out of reach no contact, look switch irrelevant | Core: `Qa_AC33_...` (every pairing, both kinds, at limit, limit+0.01, midpoint and reach; body at the same gaps lands with 0 lookups; reach+0.02 nothing asked; no table lands on root gap). Smoke `ai-glove` with HitReactionSwitch off: head jab at the far gap does not land, body jab does | PASS |
| AC34 determinism, brain has no geometry, table only decides landing | Core: `Qa_AC34_TheBoutWithTheTableIsDeterministic...` (3 seeds, full per-tick frame compare incl. strike/contact/in-reach; with-table vs without: brain, inputs, CPU X, gap identical; the table never adds a hit), `Qa_AC34_TheBrainHoldsNoGeometry...` (reflection over fields, properties, ctor and method signatures of AiBrain, AiView, AiTuning), `Qa_AC34_AiOff...` | PASS |
| AC35 AI off: existing smoke unchanged, no table, no plan; AI on no punch: poses equal look-off; older smoke sections pass | Smoke: all older sections pass (see below); `ai` section: no table with AI off; `ai-glove`: `PlanSolves == 0` after 60 idle frames. The "5 seconds of poses equal a HitReactionSwitch-off run" comparison is NOT in the smoke (gap 1). Code review: `CpuLanding` returns null unless `Cpu.PunchInReach` and the look is on, so the idle poses take the old path | PASS (partly by review, see gap 1) |
| AC36 glove front never inside head/neck/torso, contact within tolerance, arm stretch equal on both limbs and <= maxArmStretch, other glove at guard, squash on Landed; both stances; Head jab, Head cross, Body jab at closest / middle / g1 | Smoke `ai-glove`, 279 per-tick checks, Orthodox full set, Southpaw reduced set (gap 2). Both stances ran green | PASS (Southpaw reduced, see gap 2) |
| AC37 player walks during the CPU punch: surface checks hold every tick, at most one plan solve per tick, none outside a punch in reach; AC10 run extension: longest tick below maxTickMs (printed), lookup counter = setup + player Head starts | Smoke `ai-glove`: head cross at its limit with the player walking in (gap changes >= 0.05 m asserted), plan solves per frame asserted to be exactly 1 in reach and 0 otherwise. Core AC32 covers the counter rule. The "AC10 smoke run extended" clause (smoke prints the longest tick with the table and the call counter) is NOT added (gap 3) | PASS (partly, see gap 3) |
| AC1 to AC30 still hold | Whole Core suite (all earlier AC tests incl. QaStep1a/1b/3, AI attack/defence tests) green; smoke sections ai, ai-attack, ai-defence, ai-defend, contact, hooks, stance, footwork, camera green | PASS |

## Commands (docs/process/commands.md, in order; run from Git Bash on this machine)

| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, Failed 0, Passed 1654, Skipped 1 (the old camera test skip `CameraQaTests.Two_contacts...`, not part of this step), Total 1655, 1 m 36 s. My 23 new tests are included |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (known editor-timer noise only); `git status` clean afterwards (no Main.cs tab rewrite) |
| 4 | `timeout 300 godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn` (the exact CI command) | exit 0, `SMOKE: PASS after 16153 physics frames`, 0 lines matching `ERROR`, `SCRIPT ERROR`, `Unhandled exception` (run twice, same result) |

**Smoke wall-clock: 15 s (two runs, both 15 s; the engine prints `timing total 14593 ms` and `14321 ms`).** The developer's "269 s" is the simulated time, 16153 frames / 60 fps = 269 s: with `--fixed-fps 60` headless the engine does not wait for real time. So the CI 300 s kill is not at risk here (about 20 times under). Section cost (ms, first run): contact 5249, stance-southpaw 2139, stance-orthodox 2142, footwork 903, ai-glove 856 (1064 frames), hooks 734, camera 663, ai-defence 437, fight 338, ai-defend 348, ai-attack 321, ai 179. The new `ai-glove` section is under 6 percent of the total. A slower CI runner would still have a large margin. Caveat: a CI runner is slower than this PC and was not measured.

The only ai-attack timing line remains "longest fight-node tick 5.70 ms, 2 of 434 ticks over the 4 ms limit; measured only, not enforced" (pre-existing wording, headless timing is noisy; the Core budget test is the enforced one).

## API-drift scan
Changed `.cs` files in src/ and game/ (git diff --name-only main...HEAD): no hits for `Spatial`, `KinematicBody`, `.Translation`, `yield`, `Connect("...")`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`. The CI pattern over all of src/ and game/ also finds 0 hits. PASS.

## Other checks
- Protected paths in the diff (`.claude/**`, `.github/**`, `CLAUDE.md`, `docs/process/**`, `global.json`, `.gitignore`, `.gitattributes`): none. No governance banner needed.
- External assets: none (diff has .cs, .cs.uid, .json, .md only). PASS.
- KB validity: every backticked path in docs/kb exists; every `[input]` action in project.godot is in docs/kb/input-map.md. PASS. Note for kb-keeper (not run yet): the new `HeadReachTable`, `GloveSquashTracker`, `OpponentController.HeadReach/PlanSolves/PoseAfterTick`, `FightController.Struck` and the `ai-glove` smoke section are not in docs/kb yet.
- Data change: only `approach.engageGapM` 1.00 -> 0.80 in data/balance/ai-opponent.json (the approved XD3 resolution). Core tests that depend on it pass.

## Review of the design deviation (CPU arms posed by `OpponentController.PoseAfterTick`, called at the end of `FightController`'s tick)
- Player hit-reaction latency: unchanged. The CPU node still runs first (priority -1); the player's impact is still raised in `LandedPunchLook` during the fight tick and registered at the top of the CPU node's next tick (`_pending`). Only the `_animator.Apply` for the CPU's arms moved later in the same frame. `OpponentController.Struck` and `LastReaction` are still computed in the priority -1 pass, so the player's plan reads the same one-tick-old CPU pose as before (AC18/AC20/AC21 untouched; their tests are green).
- Side effect (benign): with the AI on the CPU's punch pose is now taken from the bout state after this frame's tick (current), where before it was the previous tick's. So a CPU punch shows one tick earlier relative to the player's reaction text. The footwork shift still uses the pre-tick blend, same as before. No acceptance criterion is affected.
- AI off: `_posePending` is only set when `AiSwitch.Enabled && _bout is not null`, so `PoseAfterTick` returns at once and the old `_animator.Apply` path runs unchanged; the table is built only inside `if (AiSwitch.Enabled)` (Watch) and `HeadReachSetupCalls` stays 0 (asserted in smoke `ai`). The brain, `Bout` and `PlayerFighter` get no geometry (reflection test).
- One range query per tick: `Bout` untouched in this diff (probe count 10800 in my AC32 test).
- Existing smoke checks of the CPU glove "extension" (ai-attack jab and cross, ai-defend counter) were loosened from "at least half of `visual.punchExtendH`" to "at least half of the plan's travel, and the plan travel > 0.02 m". The spec's interaction note allows it (a punch in reach stops on the player).

## Non-blocking gaps for the Producer (no product defect found; verification depth only)
1. AC35, 2nd clause: no smoke comparison of the CPU's arm and glove poses over 5 idle seconds against a HitReactionSwitch-off run; only `PlanSolves == 0` after 60 frames is checked. Equal by code review.
2. AC36 asks for both stances at every gap; the Southpaw run only does cross at its limit, the walk-in cross, the jab (head and body) at the jab limit, and the three punches at the closest gap (the Orthodox run does the full set). The code comment says it was cut for CI time. The real cost is small (the whole `ai-glove` section is 0.9 s), so the cut is not needed.
3. AC37, 2nd clause: the AC10 smoke run was not extended (no printed "longest tick below maxTickMs with the table" and no adapter-level lookup counter vs setup calls plus player Head starts). The counter rule is proven in Core (AC32 tests); the adapter's only `HeadReachLimit` callers are `FightController.HeadReachLimit` (player) and `OpponentController.CpuHeadReachLimit` (setup).
If the Producer wants the ACs literally met, these three are cheap smoke additions for the developer (no production change). The product behaviour they would check was verified by the other tests above.

Also noted (not a defect): AC32 says "once per CPU Head punch start"; the lookup is only asked when the punch is in root-gap reach (`PlayerFighter` line 389 short-circuits `!InReach(move)`), the same as the player's rule. The shipped brain starts head punches only in reach, so with the shipped data both readings give the same count (my test asserts lookups == in-reach head starts and, per tick, 0 or 1).

## Defects
None.

## Playtest checklist for the client (step 4, G3)
1. Walk right up to the CPU with D, as close as you can get, and let it attack: its jab and cross glove stops on your face or chest instead of vanishing into you, the arm keeps a normal shape, and your head or body takes the hit as before. Try each opponent boxer on offer (their stances differ, so the other glove throws).
2. At that close range wait for its body jab: the glove stops on your chest or belly and squashes a little on the hit ("Hit by CPU: Jab" in red).
3. While it winds up, take one step in with D, then one step back with A: its glove follows your body and never sinks into it or hangs in the air in front of you.
4. Stand at the far end of its reach (about 0.9 to 1.0 m between the boxers' middles for a jab, a little more for a cross): its head jab can fall short with no red text, while a body jab at the same distance still lands. Step a little closer and the head punch lands again. (With the new 0.80 m stop distance it normally attacks from well inside this range.)
5. Play a normal round for a minute: no stutter, the CPU still walks, attacks, blocks and slips as in steps 1 to 3, and its punches land when you stand where it stops by itself (it now stops a little closer, about 0.8 m).

Added by QA this step: `tests/Core.Tests/QaStep4AiAcceptanceTests.cs` (23 test cases).
