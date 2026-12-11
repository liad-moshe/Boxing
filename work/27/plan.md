# Task 27 CI fix: smoke wall-clock
- [x] 1. Per-section timing (`SMOKE: timing <section> <ms> (<frames> frames)`, plus total). Baseline 377 s, 22535 frames.
- [x] 2. Cut frames (engine runs 60 ticks per real second headless; Engine.TimeScale does not add ticks, tried and reverted): landed sweep 16 to 4 passes, post-reaction wait counts frames since contact, shorter idle holds.
- [x] 3. Four checks green: build, 1037 tests, build-solutions, smoke PASS in 215 s / 12844 frames.
