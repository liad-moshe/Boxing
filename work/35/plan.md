# Plan: stutter fix (playtest)
- [x] Measure per-tick cost in the headless smoke (temporary stopwatches, removed)
- [x] Test: bisected head-reach limit equals the 0.01 m scan (and any hint), and is faster (HeadReachSpeedTests)
- [x] Test: the brain asks the head-reach query at most once per tick and not while far (HeadReachSpeedTests)
- [x] Fix: PunchContact.HeadReachLimit bisection + near hint; AttackLook remembers last answer; AiBrain asks once per tick, never when far
- [x] build, tests, build-solutions, smoke green
