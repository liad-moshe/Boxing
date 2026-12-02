# Design notes, task 18 (narrow-window camera fallback)

## Problem
Follow rule 4a skips the both-boxers-in-frame limit when gap + 2 x edgeMarginM > visible width W. At 4:3 and 1:1 with the 3.1 m zoom this happens once the gap is above about 3.05 m (4:3). The limit's output (clamped X) and the skipped output (smoothed X) differ by up to ~0.7 m, so X snaps in one tick and the opponent can leave the frame.

## Options
1. Midpoint fallback (chosen). Limit roots: lo = R + m - W/2, hi = L - m + W/2. Feasible iff lo <= hi; (lo + hi) / 2 = (L + R) / 2 = mid always. Rule: X = clamp(S, min(lo, mid), max(hi, mid)). Feasible: identical to today. Infeasible: both bounds collapse to mid, X = mid. At the boundary lo = hi = mid, so it is continuous. No tunable.
2. Blend the limit in over a margin around the boundary (weight 0..1 over `blendMarginM` of gap). Continuous too, but needs a new tunable, more tests, and the blended value in the margin band is neither limited nor centred, so both-in-frame is not guaranteed in that band even though it is feasible. Also changes widescreen if the margin band reaches 16:9 gaps (widest 4.3 m + 0.8 = 5.1 vs W 5.14: only 0.04 m of slack, so any margin would change 16:9). Rejected.
3. Keep following the player and accept losing the opponent (today). Rejected: the snap is the bug.
4. Clamp toward the player (hold the player at the edge margin when infeasible). Continuous only if it uses lo or hi, which drops the opponent; the client wants the opponent kept in view. Rejected.

## Why it never exceeds the walk step
min(lo, mid), max(hi, mid) and S are each a Lipschitz function of the player's X with constant <= 1 (lo, hi: 1; mid: 0.5; S: <= 0.65 per unit of target move after smoothing), opponent fixed. clamp, min and max do not raise the Lipschitz constant, so |dX| <= |d player X| = walkSpeed x dt per tick. Widescreen never takes the infeasible branch, so its trace is bit-identical (AC26).

## Residual
At 4:3 the widest gap (4.3 m) exceeds the whole frame (3.85 m): both roots end up equally off the edges. Unavoidable at this zoom and window; noted in the edge case and playtest item 5. A punch-in that changes W is not part of the walk-step guarantee (it moves the bounds by at most ~0.19 m over its 0.04 s ramp), but contacts only happen inside cross reach, where the limit is feasible and not binding even at 4:3.

## Out of scope kept out
D1 (two contacts in one render frame): not touched. No new tunable, only the `follow._comment` text in camera.json was updated to describe the fallback.
