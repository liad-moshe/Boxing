# Task 38: Smoke test is tied to the wall clock; QA runs hang and leave processes behind
Issue: #38   Branch: task/38-smoke-wall-clock   Type: refactor   Route: table (refactor)
## Request
The client reports QA agents stop finishing and smoke runs time out, first seen after the last merged PR to main (#34). Evidence and acceptance idea are in issue #38 (read it first: `gh issue view 38`). The task is test infrastructure, not game behaviour.
## Roles run (in order)
- developer · sonnet · measure and find the root cause first (no guessing), then make the smoke independent of the wall clock; writes governance-proposal.md for protected files
- qa · sonnet · verify; foreground commands only, explicit timeouts, check no leftover processes
- kb-keeper · haiku · only if src/ or game/ behaviour map changes (smoke code is not a feature row; likely skipped)
## Roles skipped
- game-designer, boxing-consultant, tech-artist · no gameplay, boxing or visual change
## Gates
G1 (refactor), G3, G4. Protected paths (docs/process/commands.md, the CI workflow, agent definitions) are changed only by the client, from work/38/governance-proposal.md.
## Model overrides
none (opus only if the refactor touches more than 3 systems or needs a new architecture ADR; log it here if so)
## Constraints
No weakened smoke checks, no frame cuts, no raised timeouts. Do not touch PR #37 / task 35 (AI opponent; the smoke there gains an "ai" section later). Main-branch smoke today: about 13,324 frames, 222 s in CI against a 300 s kill. Files likely touched: game/scenes/smoke/*, work/38/governance-proposal.md.
## Client facts (2026-12-12)
- First seen "since the last committed pull request to main" (#34). #34 did not change the smoke length on CI, so another cause may exist: measure first.
