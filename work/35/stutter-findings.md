# Stutter on AI interaction: findings
Cause: the CPU brain asked the head-reach query (AttackLook.HeadReachLimit -> PunchContact.HeadReachLimit, a 0.01 m scan of up to ~100 full contact plans)
on every tick of Approach and Measure, up to 3 times a tick. Measured in the engine (Stopwatch in Bout.Tick, headless smoke, Debug build): 60-75 ms per
tick in the brain (316 of 319 slow bout ticks were the brain), so the fight ran at about 12-15 ticks a second whenever the CPU was near. The player's own
head punch paid the same 70 ms once per punch (86 slow ticks with the AI off).
Ruled out: positions (no teleport or reversal: max step 0.033 m per tick, one walk step), camera rig (no change), per-tick allocations, labels, animator
(under 2 ms), the one-tick pose lag (constant).
Fix: (1) HeadReachLimit bisects (the capped plan is monotone in the gap; a test pins it to the scan for every roster pair, stance, pose) and takes the last
answer as a hint (two plans confirm it); (2) AttackLook remembers the last answer per move; (3) AiBrain asks at most once per tick and not while the gap is
beyond reach minus insideReach (no query). Same results, same AI decisions.
After: smoke "ai" section 26.2 s -> 10.6 s (now bound by the 60 Hz tick). Release-build timing and a real window were not measured.
