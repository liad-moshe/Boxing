# Dev notes: task 35 step 1b (developer)

## Decisions
- Brain timing (AC13 reading): the attack roll is drawn on the think tick D; the brain is in Tell from D+1, where the plan draw happens (2 draws per attack). Tell lasts exactly `tellFrames` ticks (D+1 .. D+tellFrames), first press on the next tick.
- Cooldown: a think tick draws only when `tick - recoverEntryTick >= cooldownFrames`; the think counter runs regardless.
- Plan end: Recover is entered on the first tick the brain sees its fighter Idle after the first press (this is the tick after the fighter became free). A second punch pressed at (first Recovery tick + followUpDelayFrames); delay 0 needs the jab/cross active-frame counts, carried in `AiTuning.PunchActiveFrames` (set by Parse, init-only property, not a constructor parameter of the brain).
- `AiRandom.Draws` (counter) and `AiBrain.Plan` / `AiBrain.ChoosePlan` (static) exist for tests. `Bout.CpuHit` reports a landed CPU punch (kind, target). `ContactBanner.ShowHitTaken` makes `Hit by CPU: <punch>`.
- Player reaction: struck part = CPU target (Head -> Head, Body -> Torso), glove side from `StanceRules.PunchSide(cpu state, cpu stance)`, attacker facing -1; registered the same tick, no fighter change. The CPU glove is posed through the existing blend plus the punch state (cross reach); no miss-lift, no glove stop (spec Known limits).
- Smoke hooks: `GameSession.AiOverride` (tuning for the next rings), `LastTickUsec` on both controllers, `FightController.LastReaction/HitTakenLabel`.
- Old step-1a tests now use a copy with `attackChance` 0 (BoutTests, QaStep1aAiAcceptanceTests); the QA test "no draw in step 1a" (AC2) was removed because the brain draws from 1b. The 1a smoke script runs with `attackChance` 0.

## Deviations / findings (for the Producer)
1. **AC10/AC22 smoke tick-time cut (size rule).** Also measured: the 4.0 ms bound cannot hold in the headless smoke even without the AI: the player's own head-reach query (`HeadReachLimit`, asked once per player Head punch start, existing code) took 18 to 60 ms in a scripted 10 s fight, and ticks of a player punch in progress cost 4 to 20 ms. With the AI attacking and the player standing, the fight nodes were mostly far below 4 ms but one or two ticks per run reached about 13 ms (not traced to the AI; looks like engine hitches). The smoke therefore prints the longest tick and the count of ticks over the limit; it does not enforce. Core budget kept: 10800 bout ticks with the attacking CPU = about 11 ms (limit 200).
2. **Spec number off:** the spec says a plan every 2.5 to 3.5 s against a standing player; the shipped data give an average of 2.06 s start to start (min 94 ticks) in the AC17 test output. Data not changed (designer decision).
3. The head-reach call-count smoke check (AC10) was cut; Core tests assert `Cpu.HeadReach` is null and the brain holds no geometry (AC9).
4. Player-reaction A/B run (reaction on vs off identical) is not done as a smoke run; the smoke checks the fighter state and root stay unchanged during the reaction, the pose returns (head/torso rotation), text 45 ticks, no camera push-in.

## Size
Production (src + game, without smoke): +238 / -22 lines. Smoke: SmokeAiAttack.cs 159 lines + small edits. Tests: +551 lines (AiAttackTests 540). Total over 400: Producer may re-ask G1 (spec size rule).

## Smoke
Full smoke PASS: 237 s wall clock, 14173 physics frames (1a was about 228 s). New sections: ai-attack 8.3 s (497 frames). In the final run the AI-attacking run (player standing) had a longest fight-node tick of 4.62 ms, 1 of 425 ticks over 4 ms (an earlier run showed 13 ms once).
