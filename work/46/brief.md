# Task 46: Fight-feel architecture (camera states, range/rope/clinch, momentum, fatigue and rounds)
Issue: #46   Branch: task/46-fight-feel-architecture   Type: mechanic (design-only)   Route: table, trimmed to a design task (proposed, pending G1)

## Request
Client asks for an architectural breakdown, inspired by a reference boxing-film clip, in four parts:
1. camera states and transition rules; 2. range, footwork, corner/rope mechanics and clinch;
3. combat loop, hit reactions and momentum swings; 4. fatigue, damage and round-to-round escalation.
No outcome of the bout is referenced. The deliverable is a design, not code.

## Roles run (in order)
- game-designer · opus · writes the architecture spec (docs/specs/fight-feel-architecture.md), balance data drafts, and the phased slicing into follow-up tasks
- boxing-consultant · sonnet · realism review (clinch, body work, reach/pressure, ropes, fatigue, eye damage, round structure)
- (G2) client approves the spec

## Roles skipped
- tech-artist · Milestone 1 (never routed here); look decisions are only described as requirements
- developer, qa, kb-keeper · no code is written in this task; each slice becomes its own task later

## Gates
G1 (route) · G2 (spec). G3 not applicable (nothing to playtest); G4 = client merges the docs PR.

## Model overrides
- game-designer · opus · rule (a) milestone design / new combat mechanics · 2026-12-17

## Constraints
- No external assets. No game code. Designer writes only docs/specs/ and data/balance/.
- docs/vision.md has a client decision "Camera: side-on" (2026-11-21); the request asks for over-the-shoulder, low-angle and close framings. Raise as a client question; do not edit vision.md.
- docs/roadmap.md M1 skip-list lists multiple rounds, corners between rounds, clinching and knockdowns; the spec must say which milestone each slice belongs to.
- Pillar 1 and the "forgiving by default" decision must hold.
- Every slice small enough for one task (about 400 lines, at most 3 systems).
- The reference clip is a copyrighted film; the spec cites it generically and copies no names, likenesses or scenes.
- Files likely touched: docs/specs/fight-feel-architecture.md, data/balance/ (drafts), work/46/*

## Updates
- 2026-12-17 G1 approved (Route OK). G2 approved (client: "Spec OK, all recs": Q1 A, Q2 accept, Q3 3x90 s, Q4 yes, Q5 M3, Q6 accept, Q7 symmetric surge with switch).
- Extra role run: game-designer (sonnet, no override) applied the 9 boxing ADJUST rows, then recorded G2 decisions.
- Skipped: developer, qa, kb-keeper. `git diff --name-only main...HEAD` shows no src/, game/ or project.godot change; no code to build or test. JSON parse check done by the Producer.
- Producer edits: docs/roadmap.md (M3 "Full Bout"), docs/vision.md (camera decision 2026-12-17).
