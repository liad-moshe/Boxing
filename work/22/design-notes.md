# Design notes: task 22 (X3 guard opens, X1 impact puff)

## Decisions and alternatives
- **When the guard opens.** Triggered on the attacker's startup tick 1 of a landing punch (`PunchWillLand` is latched there), with one tick of order lag because the opponent node is processed first. Alternatives:
  - drive the opening from the attacker's pose blend: rejected, because it dips between the two punches of a one-two and closes while the glove is still withdrawing;
  - a fixed envelope from the contact tick: rejected, because it is too late, since the glove passes the guard in late startup.
- **How long it stays open.** It holds while the attacker is in a landing punch, plus `holdFrames`. Alternative: fixed hold frames. Rejected, because the guard could close onto the glove during Recovery.
- **Two channels (head pose, body pose) that cross-fade.** This handles mixed-target one-twos without a snap. Alternative: one amount plus a "current target". Rejected, because the gloves would jump between low and high.
- **Both arms open as mirror images.** Alternative: only the in-lane glove moves. Rejected for now, because that adds per-hand and per-stance cases. It is asked of boxing-consultant (FOR BOXING REVIEW item 1).
- **Head opening goes down and out; body opening goes up, out and elbows out.**
  - Head: the attacking glove rises toward the face, so the gloves get out of the way below it.
  - Body: the attacking glove comes down to the mid body, so the gloves and elbows get out of the way above it and to the sides.
  - Rejected:
    - one direction for both targets: down blocks body punches, up blocks head punches;
    - outward only: it needs about 0.3 m of spread, which looks like flailing.
- **Overlap check (AC6).** Spheres of the unstretched glove radius plus forearm capsules, with a gap-dependent allowance only on the 2 to 5 opening ticks. Measured by hand from the shipped geometry: at the longest jab gap with equal heights the resting gloves are only about 2 cm apart, so on startup tick 1 (the opening has not begun, because of the lag) some overlap is unavoidable. The allowance is honest about that, and from full open on the check is strict.
- **Puff.**
  - Sphere plus rays in the X-Y plane, no depth test, flat colour, scale-only animation (no alpha). Alternatives:
    - transparency fade: rejected, because of sorting issues and because it edges into a look decision;
    - particles nodes: out of M1 scope.
  - Size is relative to the attacker's glove radius, so it scales with the boxer.
  - The cross puff is bigger and longer. Head and body puffs are the same, because the glove position already shows the target.
  - Lifetimes are bounded by the earliest next contact, so at most one puff exists at a time.
- **Data in `hit-reaction.json`, not a new file.** This reuses the loader and the export include. The current parser ignores unknown blocks.
- **One switch for both extras (`ImpactExtrasSwitch`).** This lets the smoke compare runs with the extras on and off and prove that nothing in the fight changed.

## Unverified estimates (the developer measures)
- Whether the shipped `guardOpen` values pass AC6 for every pair. They come from hand geometry: glove radius about 0.13 to 0.15 m, gloves about 0.16 m off the centre line, the head aim about 0.09 H above the guard glove, the body aim about 0.15 H below it. Tuning ranges are given, and the developer reports BLOCKED if AC6 cannot pass inside them.
- Body punches at close range may graze the struck upper arm. This is printed, not failed.

## Size
About 330 to 380 production lines plus about 250 to 300 test lines, which is likely over about 400 in total, inside 3 systems. Cut order: drop the puff rays first, then split X1 into its own PR.

## Revision 2026-12-07 (developer BLOCKED on AC6, AC11 inconsistency)
Verified against tests/Core.Tests/GuardOpenSweepTests.cs and src/Core/GuardOpen.cs:
- The sweep opens on index 1 (tick 2), so the lag is real. The jab glove moves about 6 to 7 cm per tick (blend 1/6) toward gloves that are 2 cm away or already overlapping. A lagged, smoothstep-started opening (slow start) cannot keep up.
- **Why "half open" barely helped (129.6 -> 125.7 mm on head tick 2):** both worst cases are mismatched heights. In Anvil->Ghost head, Ghost's gloves DROP toward Anvil's lower glove. In Ghost->Anvil body, Anvil's gloves RISE toward Ghost's higher glove. The vertical move goes INTO the path. Outward and back always go away. So the ranges now allow upH = 0.
- **Body late-Recovery failure (82.7 mm, gap 0.75, tick 24):** the attacker's glove is back near its own resting guard, which overlaps the struck guard at that gap with no punch. No X3 can fix that. The honest baseline is the resting overlap R(gap).
Decisions:
1. **Remove the X3 order lag.** FightController steps the opponent's GuardOpen right after Fighter.Tick, and OpponentController re-applies its stateless Apply with the stored inputs. Rejected: changing ProcessPhysicsPriority, because it would shift the reaction and the opponent's state relative to the Contact decision (risk to fight rules and AC9). Rejected: an earlier hook, because no Core signal exists before startup tick 1 (input and PunchWillLand latch on that tick).
2. **Ease-out rise** 1 - (1 - u)^2 instead of smoothstep. It is front-loaded (75 percent on tick 1 at attackFrames 2) and reads as a flinch. Rejected: attackFrames 1 (a one-frame snap) as the shipped value, though the range allows it if the sweep needs it.
3. **AC6 measured above R(gap)** in both windows. This keeps the strict 10 mm promise where the guards do not touch at rest (about 1.04 m and beyond), and says "no deeper than at rest" closer in. Rejected: restricting the strict check to the contact ticks, because a withdrawing glove through a glove is just as visible. Rejected: dropping close gaps from the sweep, because it hides the residual instead of bounding it.
4. **openingOverlapM 0.06 as a ceiling**, lowered to the measured worst. I cannot measure, so I set a ceiling well under the closed-guard tick-1 excess (69 to 83 mm) and far under ticks 2 to 4 (up to 198 mm). If it fails, the developer reports and the Producer offers the client "X1 alone". That pre-decided fallback avoids another designer loop.
5. **AC11:** rayCount must be even. An odd N puts ray k = (N - 1)/2 at exactly 180 degrees. The shipped value is 8, so nothing visible changes.
6. **AC5:** the direction checks moved from the glove centre to the solved wrist, which sits exactly on its target. So they hold for upH = 0 and do not depend on forearm-angle side effects.
Size cuts: the orthodox-only sweep (mirror) and the AC3 one-two moved to the AC8 smoke. Rays kept, because they are already built and the look was approved. Revised: production about 360 to 380 lines, tests about 540 Core plus 120 to 150 smoke.
Open (not verifiable by me): whether the open window passes at R + 10 mm for every pair. The developer's best body set (now the starting values) failed only the strict 10 mm, at gap 0.75 where R is large, so I expect it to pass, but that is unmeasured. Whether the opening-window worst falls under 60 mm with no lag and an ease-out rise is also unmeasured.
Visible-result change vs G2: the promise "never inside a glove" becomes "never deeper than the resting guards already overlap (+1 cm), plus up to 6 cm on the first frame". This is narrower than what the client approved, so re-ask G2.
