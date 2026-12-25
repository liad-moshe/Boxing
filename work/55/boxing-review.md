# Boxing review: task 55, slice F4 "Overcommit and counters"

Scope: boxing claims only (spec, playtest checklist, `overcommit` and `counter` comments in fight-feel.json). No design, balance or code review. Architecture claim 7 is not re-opened.
Checked 2026-12-25: [S2] read in the publisher PDF (printed page numbers). [S3], [S19] and [S25] were not re-read; lines resting on them stand on the earlier approval.

| # | Spec item | Verdict | Note | Sources |
|---|---|---|---|---|
| 1 | Return to a balanced stance after punching | OK | Approved claim 7. | [S19] |
| 2 | A defence is followed by a counter (slip then punch) | OK | Approved claim 7. | [S2][S3][S19] |
| 3 | Step back, punch falls short, come back into range | OK | Approved claim 7; seen again in [S2] p.57. | [S2][S3][S19] |
| 4 | Jab before an incoming lead hook disrupts the attack | OK | Approved claim 7; seen again in [S2] p.58. | [S3][S19] |
| 5 | Winners threw fewer air punches (association) | OK | Approved claim 7. | [S25] |
| 6 | Abstraction: extra Recovery and cost instead of "loss of balance a real miss may cause" | CHANGE (open) | The approved [S19] claim is the return to a balanced stance, not that a miss causes loss of balance. Text A below. | [S19] |
| 7 | Abstraction: fixed window with damage, reaction and points bonus | ABSTRACTION | No registered source read here gives a window or a bonus. The `counter` comment says the same. No change. | none exists |
| 8 | Abstraction: jab exempt, "a real jab can be countered too" | CHANGE (open) | True but uncited. [S2] teaches counters against the jab (pp.54-62). Text B below. | [S2] |
| 9 | Abstraction: no opening after a block, though real boxers counter after a block | CHANGE (open) | The claim holds on [S2]: Table 7.10 items 7-8 (p.106), Table 7.11 item 4 (p.107, jab after blocking a lead hook), Table 2.6 (pp.32-33). Drop [S3] here (its block case was not checked). Text C below. | [S2] |
| 10 | Abstraction: CPU punishes by fixed delay and chance | ABSTRACTION | A design simplification of recognising the chance to counter. No change. | [S2] |
| 11 | Playtest checklist, banner texts, Goal, Player story | OK | They describe game behaviour and claim nothing about real boxing. | - |
| 12 | fight-feel.json `overcommit._comment`: "unmeasured loss of balance after a miss [S19]" | CHANGE (open) | Same problem as item 6. Text D below. Comment only, no value changes. | [S19] |

Totals: 6 OK, 4 CHANGE (all open), 2 ABSTRACTION. No new registry row is needed. Lasting note updated: docs/boxing/defence-and-distance.md.

## Replacement text (not applied)
This agent's path guard blocks edits to docs/specs/overcommit-counters.md, so "Boxing notes" is unchanged. fight-feel.json is also outside its write paths.

**A** (spec, first GAMEPLAY ABSTRACTION):
> GAMEPLAY ABSTRACTION: a missed power punch gets a fixed number of extra Recovery ticks and a stamina cost instead of any measured cost of a miss (coaches teach returning to a balanced stance after punching [S19]; no registered source read for this slice measures what a miss costs) — a readable price for wild punches.

**B** (spec, jab abstraction):
> GAMEPLAY ABSTRACTION: the jab is exempt from both windows, although coaches teach counters against the jab too [S2] — it stays the safe probe.

**C** (spec, block abstraction):
> GAMEPLAY ABSTRACTION: a blocked power punch gets no extra Recovery and no Counter window instead of the counters coaches teach after a block, for example a jab after blocking a lead hook [S2] — one simple lesson: make him miss.

**D** (fight-feel.json, inside `overcommit._comment`):
> GAMEPLAY ABSTRACTION: fixed extra ticks instead of a measured cost of a miss (coaches teach returning to a balanced stance after punching [S19]).

Also in the spec's "Boxing notes": the intro can say that the one addition to claim 7 is counters after a block [S2], and review point 2 under "Boxing claims for review" is answered by item 9.
