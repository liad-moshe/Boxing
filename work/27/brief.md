# Task 27 step 2 — CI fix: smoke exceeds the 300 s CI timeout
Issue: #27   Branch: task/27-hooks   Type: bug   Route: bug (developer, qa); no designer/boxing/tech-artist; kb-keeper skipped if no src/game behaviour change
PR: #29 (open).  CI run 48822256681: build-test failed, step "Headless smoke test": `timeout 300` killed godot (exit 124), no SMOKE: PASS printed. kb-check and governance pass.
Evidence: smoke step took 4m24s on CI for step 1 (run 48764543163, passed) and hit 5m00s (killed) for step 2. Local smoke ~7 min, 22535 physics frames.
Goal: the whole smoke finishes on a CI runner in well under 300 s (target <= ~200 s) without removing any AC coverage that matters (AC17-19, AC28-30, camera, footwork, contact sweeps). .github/** is protected: do NOT change ci.yml; speed the smoke up instead.
Models: developer sonnet (default). Overrides: none.
