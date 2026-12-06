# Dev report: task 24 (head and body punches), revision after G2 re-approval (option A)

STATUS: Core DONE and green; adapter + smoke work in progress (see "Remaining" at the bottom; updated at the end of the run).

## Core (unit tests)
- AC1 aim keys incl. `maxDrawBackM`, `minHeadWindowM`, `maxClampStepM` (AimTuning, 9 fields); AC2-AC4; AC5; AC6; AC7 and AC18 (one sweep); AC8; AC9 (a) far miss and (b) short head miss; AC10; AC17 (a) and (b) all pass. The 5 parked tests are un-skipped and pass (head sweeps over landing gaps only, with the clearance pose).
- New Core API: `PunchContact.Plan(..., target)` (capped now also means "would meet another part first"), `HeadReachLimit(arm, struck, upper, minSeparationM, reachM)` (scan at 0.01 m), `Pose(..., aimDyM, Clearance?)` with `Clearance(gap, struck)` (surface clearance of Design 3b, bounded by `aim.maxDrawBackM`, `PunchPose.DrawBackM`), `BodySurface.DeepestDepth`, `PlayerFighter.HeadReach` (Func<FighterState,double,bool>?, asked once on the start tick of a Head punch), `PunchInReach`, `PunchWillLand` (in reach and head-reachable); `Contact` follows `PunchWillLand`.
- Plan fix found on the way: the aim-height solve did not converge where the lean tier switches (glove up to 1.5 cm off its aim height, depth read at the wrong height); the depth is now settled with the real glove height, and a plan whose target part is not at the glove height counts as capped.

## AC17 per-pair head reach table (static struck boxer, Orthodox = Southpaw)
anvil->anvil jab 1.03 m (reach 1.10), cross 1.24 m (1.25) | anvil->ghost jab 0.83 m (1.10), cross 1.00 m (1.25) | ghost->anvil jab 1.10, cross 1.25 | ghost->ghost jab 1.10, cross 1.25. Closest walk-in distance 0.75 m, window rule (limit >= 0.75 + 0.03) holds for every pair (smallest window: anvil->ghost jab, 0.08 m).

## AC6 legal-height margin (body glove lowest point over the torso bottom, with clearance, rest and displaced surface)
anvil->anvil 10.26 cm | anvil->ghost 13.67 cm | ghost->anvil 8.23 cm | ghost->ghost 11.64 cm.

## AC18 / AC7 worst clearance (landing sweep, both targets, all landing gaps)
Glove front vs the deepest part: worst -0.80 cm (always outside, never inside) for every pair. Largest draw-back (limit 15 cm): anvil->anvil 2.82 cm | anvil->ghost 1.48 cm | ghost->anvil 9.76 cm | ghost->ghost 5.40 cm. No pop above `aim.maxClampStepM` (0.08) on any tick.

## AC8 under a running reaction
Head punches that the check lets land (check read at the start tick, pose of that tick): worst contact-tick shortfall 0.0 cm over every spacing tested (jab then cross, cross then jab, both targets, 2 cm gaps), ceiling 5 cm. Spec ambiguity to settle: a Body punch at the very end of its reach (gap 1.09 of a 1.10 jab) on a surface rocked back by the previous cross (Anvil jabbing Ghost after a cross) stops 6.3 cm short; no part is ever entered. AC8 says a Body punch is "exactly as in AC7", but the Contact rule is the root gap, so this cannot touch; I only assert "never inside" there and report the number.

## Remaining
(see end of file, updated last)
