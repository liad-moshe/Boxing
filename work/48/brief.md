# Task 48: Slice F1 playtest fix
Issue: #48   Branch: task/48-stamina-core-condition   Type: mechanic   Route: playtest fix (PR #49)

## Request
Client playtest comment on PR #49: "punches feel roughly the same speed as fresh when tired (or exhausted); same for holding guard and slipping".
- Item 1 (tweak, this branch): Tired/Exhausted punches should feel slower to start. Shipped values are tiredStartupExtraFrames 1 and exhaustedStartupExtraFrames 2 (jab +20% / +40%), too subtle.
- Item 2 (new idea): tired guard/slip effects. Moved to issue #50, NOT built here (the approved spec says slips and guard get no extra Startup).

## Roles run (in order)
- game-designer · sonnet · item 1: raise the two Startup values in data/balance/fight-feel.json (stamina block) and keep spec and comments in step
- qa · sonnet · re-run the checks; confirm tests that depend on the values still pass and read them from data

## Roles skipped
- boxing-consultant · extra Startup is already a labelled game penalty with no boxing claim; wording stays the same
- developer · data-only change expected; run again only if a test or code needs to change
- kb-keeper · no src/ or game/ change expected

## Gates
G3 and G4 again (client re-tests and approves client-approval again).

## Model overrides
none

## Constraints
- Data and spec wording only. Keep the allowed ranges in the stamina `_comment` and in StaminaTuning (the parser rejects out-of-range values), unless the designer proves a range must grow; if so, STOP and report (that is a code change).
- Never say tired boxers punch slower as a boxing fact. Keep the GAMEPLAY ABSTRACTION labels.
- No more than ~400 changed lines.
