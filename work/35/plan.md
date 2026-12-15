# Plan: issue #35 step 2, defence rules (both boxers)

Each item: test first, then code, `dotnet test tests/Core.Tests` green.

- [x] 1. Core `HitOutcome` (Landed/Blocked/Slipped) + pure rule `HitRules.Decide(kind, target, blocking, evading)` (Part H). Test: AC23 table over every punch kind x target x defender state (Idle, GuardRaising, Guarding, slip Startup/Active/Recovery either side, punch), checked with real `PlayerFighter` defenders.
- [x] 2. `Bout` decides each tick's outcome for both fighters at the end of the tick (B3 step 5): new `PlayerStrike` / `CpuStrike` (kind, target, outcome); `CpuHit` stays "CPU punch Landed" only; one range query per tick unchanged. Test: both fighters as attacker, Bout-level.
- [x] 3. "A player punch landed on the CPU" (brain A3/A5) counts only Landed. Test: scripted CPU guard, player jab Blocked -> brain does not go to Recover; Landed does.
- [x] 4. Bout test hook `CpuInputOverride` (scripted CPU driver replacing the brain) for AC24 "CPU guards". Test: AC24 four cases (One-Two vs held guard, slip window covers contact tick, body jab through guard, scripted CPU guard vs player head jab).
- [x] 5. AC25 test: a CPU that never guards or slips -> every player Contact is Landed, outcome sequence identical to a `Landed`-only reading over a 3-minute script.
- [x] 6. `ContactBanner` texts: `Blocked:`/`Slipped:` (player's Contact label), `You blocked:`/`You slipped:` (HitTakenLabel). Test per text.
- [x] 7. `FightController`: gate ContactLanded/ImpactLanded/squash/`Hit by CPU` reaction on Landed; text only on Blocked/Slipped; one GD.Print per outcome.
- [x] 8. Small headless smoke (SmokeAiDefence): CPU One-Two vs held guard shows `You blocked:` x2 with no reaction; slip; body jab lands; scripted CPU guard shows `Blocked: Jab`, no push-in/reaction. Report wall-clock.
- [x] 9. Run all four checks from docs/process/commands.md; write work/35/dev-report.md.
