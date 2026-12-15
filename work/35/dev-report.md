# Dev report: issue #35 step 2 (defence rules, both boxers)

## What changed
- `src/Core/HitOutcome.cs` (new, 40 lines): `HitOutcome` (Landed/Blocked/Slipped), `Strike(Kind, Target, Outcome)`, pure `HitRules.Decide(kind, target, blocking, evading)` = Part H (H1 guard blocks any head punch, H2 slip evades jab/cross to the head, H3 else Landed).
- `src/Core/Bout.cs`: B3 step 5 now resolves each tick's Contact of both fighters from the defender's state after both ticked: new `PlayerStrike` / `CpuStrike`. `CpuHit` is unchanged in type and now means "CPU punch Landed". The brain's "player punch landed" flag counts only Landed (A3/A5). New hook `CpuInputOverride` (test/smoke only: replaces the CPU's input, the brain still runs). Still one range query per tick; no geometry in the brain.
- `src/Core/ContactBanner.cs`: `Show(kind, outcome)` and `ShowHitTaken(kind, outcome)` give `Contact:`/`Blocked:`/`Slipped:` and `Hit by CPU:`/`You blocked:`/`You slipped:` (defaults keep old calls unchanged).
- `game/scripts/FightController.cs`: texts for every outcome (one GD.Print per outcome, same line shape); ContactLanded (camera push-in), ImpactLanded/glove squash and the player's hit reaction only on Landed. `LastPlayerOutcome` exposed for smoke. With AiSwitch off every contact is Landed (unchanged). OpponentController is untouched (it only reacts to ImpactLanded).
- `game/scenes/smoke/SmokeAiDefence.cs` (new) + one call in `SmokeFight.cs`: held guard vs CPU One-Two (two `You blocked:` texts, no reaction, no hit), slip pressed as the CPU jab starts (`You slipped: Jab`), scripted guarding CPU vs player head jab (`Blocked: Jab`, no ImpactLanded/ContactLanded, no CPU reaction, no push-in).
- `tests/Core.Tests/DefenceRulesTests.cs` (new, 22 tests): AC23 table (6 kinds x head/body x 11 defender states x both attackers, expected values written from the spec, defender states reached by dry runs), AC24 (One-Two vs held guard both Blocked; slip window first/last Active tick Slipped and one tick outside Landed, both sides; body jab through guard Landed; scripted CPU guard Blocked: Jab), A3/A5 (Blocked does not send a Stalking brain to Recover, Landed does), AC25 (3-minute script, every player Contact Landed, CpuHit == Landed CPU strikes), banner texts.

## Checks
- `dotnet build Boxing.sln -warnaserror`: 0 warnings, 0 errors.
- `dotnet test tests/Core.Tests`: 1512 passed, 0 failed, 1 skipped (pre-existing skip). All step 1a/1b tests unchanged and green (AC25 regression).
- `godot --headless --path . --build-solutions --quit`: exit 0.
- Headless smoke: `SMOKE: PASS`, exit 0, no ERROR / SCRIPT ERROR / Unhandled exception. Wall-clock 247 s total (14752 physics frames, real time at 60 fps); the new `ai-defence` section is 9.7 s (579 frames). The total was about 237 s before: the CI limit of 300 s is tight.

## Diff size
Production (src + game, excluding smoke): about 110 lines. Smoke: 137 lines. Tests: 442 lines (the AC23 table harness is most of it). Total about 690 lines, but only Core + the two adapters (3 systems); production is within the spec estimate.

## Risks / notes
- The `Contact:` GD.Print line for hooks and uppercuts now prints the banner name (`Lead Hook`) instead of the enum name (`LeadHook`); nothing parses it.
- A blocked/slipped player punch still draws the player's glove to the CPU's face (spec known limitation).
- Smoke slip scenario relies on the CPU's Jab Startup frame 1 being visible one tick before the slip press lands (margin: contact is 5 ticks later, window starts at tick 4); passed on this machine, deterministic by seed.
- Nothing committed (the Producer commits).
