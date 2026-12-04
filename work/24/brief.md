# Task 24: Separate head and body punches, controlled by the player
Issue: #24   Branch: task/24-head-body-punches   Type: mechanic   Route: table (full; matches issue text)

## Request
From playtest of PR #23: no hit ever goes to the head, even at equal boxer heights (a punch has a fixed
height, so geometry picks the struck part; equal heights always hit the chest). The client wants punches to
the head and to the body, controlled separately.
Scope idea (from the issue): a player control to choose head or body for jab and cross; the glove aims at the
chosen target; the existing hit reaction (docs/specs/punch-contact.md: head share vs torso) is driven by the
chosen target instead of by geometry. No change to damage or AI unless the spec says so. No external assets.
Must land before follow-up #22 (X3 guard opening, X1 impact puff), which depends on which part is struck.

## Roles run (in order)
- game-designer · opus · new combat mechanic (rule a); spec + controls + checklist
- boxing-consultant · sonnet · label needs:boxing (head vs body punch realism, target selection)
- developer · sonnet · plan.md, TDD, src/Core + thin game/ adapters
- qa · sonnet · acceptance, build/test/smoke, Godot-3 drift scan
- kb-keeper · haiku · src/ and game/ will change (input-map, feature-map)

## Roles skipped
- tech-artist · Milestone 1, never routed

## Gates
G1 (mechanic), G2 (spec), G3 (playtest, client-approval deployment), G4 (client merges)

## Model overrides
- game-designer · opus · rule (a) · 2026-12-04

## Constraints
- Milestone 1 scope, no external assets (everything from code).
- Files likely touched: docs/specs/ (new head-body spec, or amend punch-contact.md), data/balance/,
  src/Core (PunchContact, BodySurface, input/target selection), game/scripts (FightController,
  FighterAnimator, OpponentController), tests/Core.Tests, docs/kb.
- No change to damage or AI unless the spec says so.
- Diff over ~400 lines or more than 3 systems: re-ask G1 (already a mechanic).
- Labels type:mechanic, needs:boxing, needs:design are already on the issue.
