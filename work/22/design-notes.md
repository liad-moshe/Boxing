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
