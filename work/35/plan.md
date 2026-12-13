# Plan: task 35, step 1b (the opponent attacks) - developer

TDD order. Every Core item: failing test, code, `dotnet test tests/Core.Tests` green. Numbers come from the shipped JSON files.

## Core (src/Core, tests/Core.Tests/AiAttackTests.cs)
- [ ] 1. AiRandom counts its draws (`Draws`), AiTuning carries the jab/cross active frames (for follow-up delay 0); old step-1a QA tests that assumed "never attacks" use a copy with attackChance 0.
- [ ] 2. AC13 Stalk think rolls: one draw per `thinkIntervalFrames`-th tick from entering Stalk, none otherwise, none while the cooldown runs; Tell on the next tick iff number < attackChance; attackChance 0 never attacks in 3 min, 1 attacks on the first think tick after the cooldown.
- [ ] 3. AC14 Tell + plan choice: one plan draw on entering Tell, exactly `tellFrames` ticks of axis 0 and no press, first punch pressed on the next tick (BodyHeld only for `:body`); pinned first draws; 10000-draw share within 0.02.
- [ ] 4. AC15 Attack: every shipped plan through a Bout matches a separate PlayerFighter fed the same inputs and opponent positions; second punch on (first Recovery tick + followUpDelayFrames), PhaseFrame 1 + flowSkip, chain 2, combo name on its first Active tick; followUpDelay 0 and 6 also work.
- [ ] 5. AC16 CPU Contact on the root-gap rule (no head reach); player walks back during the tell -> no Contact.
- [ ] 6. AC17 Recover: next tick after the plan ends, axis -1 for `backOffFrames` ticks (0 on freeze ticks, bound respected), then Approach/Stalk; cooldown; no two plan starts closer than cooldown + tell over 3 min (prints the average).
- [ ] 7. AC18 landed player punch: Approach/Stalk/Tell -> Recover next tick, Tell throws nothing; Attack/Recover unchanged.
- [ ] 8. AC19 never guard/slip, no punch outside Attack, no key held more than one tick (3-minute scripts); AC3 determinism including plan names; AC9 reflection + one range query still pass; AC10 core budget with attacking CPU.
- [ ] 9. Bout reports the CPU's Contact (every Contact Landed in 1b); ContactBanner `ShowHitTaken` text `Hit by CPU: <punch>`.

## Adapters (game/)
- [ ] 10. OpponentController: pass the CPU's punch to the animator (glove per stance, reach), expose its stance.
- [ ] 11. FightController: player HitReaction on a landed CPU punch (struck part from target, glove side, facing -1), HitTakenLabel (red constant, under ComboLabel), one GD.Print per hit, no change to the Contact/combo labels or camera.
- [ ] 12. Smoke (SmokeAi.cs): AC20 (reaction, return to rest, no hitstun, label), AC21 (glove per stance), AC22 (tick time and head-reach call count with the AI attacking) within the diff budget.

## Checks
- [ ] 13. `dotnet build Boxing.sln -warnaserror`, `dotnet test tests/Core.Tests`, `godot --headless --path . --build-solutions --quit`, smoke (wall clock and frames).
- [ ] 14. work/35/dev-notes.md.
