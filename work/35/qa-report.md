# QA report: task 35 step 3, the opponent defends

Branch task/35-ai-opponent-defends (HEAD 302a099 plus the new QA test file). First QA cycle on this step (not a 2nd FAIL).

VERDICT: PASS (summary; the final line of this file repeats it)

## Acceptance criteria

| AC | How verified | Result |
|---|---|---|
| AC26 one draw on S + reactDelayFrames, none otherwise, D1 choice | QaStep3: `AC26_ExactlyOneDraw...` (12 punch/target rows x delays 0,1,2,4,7 x 70 seeds, draws counted per tick against a twin generator), `AC26_ThePunchsOwnReach...` (gap == reach eligible, reach + 0.001 not), `AC26_NoDraw...BrainItself...` (Wait, Tell, Attack, Defend), `AC26_NoDraw...CpusFighter...` (8 busy states none, Idle/GuardRaising/Guarding draw), Recover eligible, zero chances draw nothing, dropped read never retried, `AC26_To_AC28_AReferenceModel...` (independent model of D1 to D3 replayed tick by tick on 4 x 3 minutes of a random player), `AC26_EveryPlayerPunchStart...` and `...OneTwo...` (one read per punch start) | PASS |
| AC27 Blocked/Slipped on the contact tick, jab and cross, both slip sides | `AC27_...` x2 over 250 seeds in the real Bout: guard gives Blocked and Guarding on contact, slip gives Slipped and IsEvading (SlipLeft and SlipRight both seen, side = second draw), no defence gives Landed. Margins printed: jab contact tick 5, defence up 0 ticks early (guard, both slips); cross contact tick 7, defence up 2 ticks early. Core has no stance: the CPU stance only changes which glove the adapter moves, so "both stances" is covered by smoke (guard Orthodox, slip + counter Southpaw) and the playtest | PASS (stance part: smoke, see AC30) |
| AC28 hold, counter, cooldown | `AC28_GuardHeld...` (hold 10, 30, 31, 90: exactly N held ticks from the read tick, then Stalk), `AC28_ASlipIsOneFreshPress...` (3 draws, one press, counter on tick read + startup + cancelFrom - 1 = +9, cross and jab counter, chance 0 and 1), `AC28_TheCounterStarts...ThroughTheRealFighter` (CPU is Cross, Startup frame 1, chain 1, no combo name, Head, brain Recover), `AC28_AGuardNeverCounters...`, `AC28_NoNewReadForDefenceCooldownFrames...` (cooldown 33, 45, 60, 100: read at +c-1 blocked, +c allowed), nothing-roll starts no cooldown, return to Approach by the gap rule | PASS |
| AC29 shares, body jabs | `AC29_...`: shipped seed 176 head jabs reached, 53 defended (30 %, limit 45 %: 33 blocked, 20 slipped), 4 counters after 20 slips (20 %, limit 35 %); 177 body jabs reached, all landed. 8 more seeds pooled: 1387 head jabs, 21.5 % defended, 24 counters after 122 slips (19.7 %). Pooled share is below guardChance + slipChance because a CPU in Tell or Attack cannot read (D1); this is within "at most" | PASS |
| AC30 guard pose, slip pose, counter glove | Smoke `ai-defend` section (real engine): guard glove rise, "Blocked: Jab"; Southpaw slip head dip, "Slipped: Jab", counter cross with the Southpaw rear glove extended, lead glove still. Not covered by smoke: slip pose in Orthodox and guard pose in Southpaw (same code path, `PoseBlend.From(Cpu, ...)`); the look itself needs the client | PASS (smoke), look to confirm at G3 |
| AC3 determinism with defences | `AC3_TwoRuns...`: 10800 ticks, shipped tuning with attacks, every Rec field identical; different seed differs; guard, slip, Defend and attacks all occur | PASS |
| AC18 in Defend | `AC18_...`: landed punch moves Approach/Stalk/Tell to Recover, changes nothing in Defend or Recover | PASS |
| AC25 (chances 0 = step 1b) | `AC25_...`: with guard = slip = 0 no Defend, no guard/slip press, every player contact Landed, every draw is a Stalk think roll or the plan draw on entering Tell | PASS |
| AC10/P1 | `P1_...`: AiBrain has one constructor taking AiTuning only, no field of type PlayerFighter, PunchContact, BodySurface, Bout or a delegate, source of AiBrain.cs and AiTuning.cs contains no HeadReach, PunchContact, BodySurface or PlayerFighter, range probe called exactly 10800 times in 10800 ticks with defences on. `AC10_...`: 10800 ticks with defences in 30.1 ms (budget 200 ms) | PASS |

## Commands (docs/process/commands.md and ci.yml, run in this order)

| # | Command | Result |
|---|---|---|
| 1 | `dotnet build Boxing.sln -warnaserror` | exit 0, 0 Warning(s), 0 Error(s) |
| 2 | `dotnet test tests/Core.Tests` | exit 0, 1604 total: 1603 passed, 0 failed, 1 skipped (pre-existing); 63 of them are the new QaStep3 tests; wall-clock 2 min 11 s |
| 3 | `godot --headless --path . --build-solutions --quit` | exit 0 (8.4 s) |
| 4 | `godot --headless --fixed-fps 60 --path . res://game/scenes/smoke/Smoke.tscn` (CI form) | exit 0, `SMOKE: PASS after 15076 physics frames`, no ERROR / SCRIPT ERROR / Unhandled exception; wall-clock 18 s (smoke's own total 17.7 s); `ai-defend` section 324 frames, 301 ms (guard 119 ms, slip 142 ms). Run while a background mutation run was using the CPU, so the time is an upper bound |

`git status` after the commands shows only the new test file (godot did not rewrite any tracked file).

## Mutation check (scratch copy outside the repo, real tree untouched)

40 mutants of AiBrain.cs / AiTuning.cs, each run against QaStep3AiAcceptanceTests plus the developer's AiDefenceTests.
**Killed 39 of 40.** Mutants: guard against body punch, hold one too long / short, read delay +1 / -1, no cooldown, cooldown boundary both ways, slip against hook/uppercut, slip against body punch, counter after a guard, extra draw, slip side inverted, counter one tick early / late, counter then Stalk instead of Recover, counter at the body, reads allowed in Tell / Attack / Wait, no CPU-fighter check, Idle-only check, GuardRaising not free, no gap check, gap check strict at reach, jab reach for every punch, wrong hook reach, slip threshold ignoring the guard share, duplicate reads per punch, draws with both chances zero, defence return swallowing the gap rule, landed punch moving a Defend brain, counter chance inverted, cooldown counted from defence end, slip pressed every Defend tick, no reads in Recover, counter tick table off by one, guard-roll counter on body, no cooldown after slips.
Only the QA tests killed: counter at the body, reads allowed in Attack, gap strict at reach, jab reach for every punch, defence return swallowing the gap rule, wrong hook reach, no cooldown after slips (the developer's tests alone would have missed these 7).
The one survivor (M27, "stale reads fire late") is an equivalent mutant: the read queue is drained on every tick, so a read can never be older than the current tick.

## API-drift scan and repo checks

- CI pattern (`Spatial`, `KinematicBody`, `.Translation`, `Godot.Object`, `OS.GetTicksMsec`, `Engine.EditorHint`, `[Remote]`, `[Puppet]`) over all of src/ and game/: no hits. Extra scan of the 5 changed .cs files for `yield` and string `Connect("...", this`: no hits.
- External assets: no image, model, font or audio file added (the one new non-code file is `SmokeAiDefend.cs.uid`).
- Protected paths (`.claude/`, `.github/`, CLAUDE.md, docs/process/, global.json, .gitignore, .gitattributes): none in `git diff --name-only main...HEAD`. No `data/` file changed. No absolute or user-specific path added (one grep false positive: `uid://`).
- The diff touches src/ and game/, so kb-keeper still has to run; docs/kb is not changed yet and no kb-referenced path was removed (AiBrain.cs and AiTuning.cs still exist). The kb-check CI job was not re-run here.

## Notes (not defects)

1. Cooldown boundary reading: "no new read for cooldownFrames ticks after a defence starts" is implemented as reads at read tick + c - 1 blocked, + c allowed, the same convention as the step 1b attack cooldown. The tests pin it. Because guardHoldFrames (30) is below cooldownFrames (45) it only matters on a data change.
2. A pooled defended share of about 21 % (not 35 %) is real play: Tell and Attack ticks cannot read. Still within AC29's "at most".
3. Size: 910 changed lines (about 150 production, 585 developer tests). Over the ~400 line mark, already recorded in brief.md and flagged for the PR.
4. The smoke checks the guard in Orthodox only and slip/counter in Southpaw only.

## Playtest checklist for the client (step 3 view of the spec's 5 items)

1. Walk to jab distance and jab it repeatedly: most jabs land (your contact text shows), but about one in five or six it raises its guard and the text reads `Blocked: Jab`, with the CPU's gloves visibly up at its face.
2. Keep jabbing: now and then it dips its head to one side and the text reads `Slipped: Jab`; the jab goes past. Try both Orthodox and Southpaw CPU fighters and check the dip and lean are to the CPU's own side.
3. After some slips (about one in four to five) it fires one cross straight out of the slip with its rear glove, once, and then backs off: no flurry.
4. Throw body jabs (L held): every one lands, the CPU never guards or slips them. Hooks and uppercuts to the head are never slipped, but a guarding CPU does block them.
5. Walk out of range or let it attack: it does not defend while it is in its own tell or punch, it does not defend twice in a row within about three quarters of a second, and the fight feels the same each time with the same play (fixed seed).

Only the client playing can confirm the look of the guard, slip and counter poses in both stances and the "feels forgiving" tuning; the numbers, timings and outcomes are proven by tests.

VERDICT: PASS
