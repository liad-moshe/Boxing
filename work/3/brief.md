# Task 3: Main menu: Licenses entry (engine license notice)
Issue: #3   Branch: task/3-licenses-menu-entry   Type: ui   Route: table (UI change)

## Request
Follow-up to #2. Add a Licenses item to the main menu showing the engine license notice
(see docs/licenses/README.md). It was left out of #2 by client decision.

Acceptance idea: the main menu has a Licenses item; it opens a screen with the text the engine reports at
runtime (Godot's license, the third-party copyright entries and license texts) plus a short .NET runtime
notice; the player can scroll it and return to the menu by keyboard.

## Roles run (in order)      — role · model · why
1. game-designer · sonnet (light) · UI change: screen layout, controls, .NET notice wording, criteria, checklist
2. developer · sonnet · implementation, tests first
3. qa · sonnet · independent verification
4. kb-keeper · haiku · game/ will change, so ui-map and feature-map need updating

## Roles skipped             — role · why
- boxing-consultant · no claim about real boxing
- tech-artist · no style change

## Gates                     — G1? G2? G3 G4
G1 (the route includes game-designer), G2 (spec), G3, G4

## Model overrides           — role · opus · rule (a)/(b)/(c) · date
none

## Re-classification (2027-01-01, waiting at G1)
The diff is about 1260 added lines (about 610 code and project settings, 340 smoke, 270 tests) in 3 systems,
over the ~400-line limit in routing.md, so the task re-classifies as "New combat mechanic".
Proposed: keep the approved spec (no designer re-run on opus), skip boxing-consultant (no boxing claim),
continue with qa and kb-keeper.

## Constraints               — milestone scope, no external assets, files likely touched
- Milestone 1 menu item (docs/roadmap.md). No external assets: default font, code-built UI only.
- The license text comes from Engine.GetLicenseText(), Engine.GetCopyrightInfo() and
  Engine.GetLicenseInfo(), not from a hand-copied file.
- Out of scope: other menu changes, settings, restyling.
- Files likely touched: game/scripts/Menu.cs, game/scenes/Menu.tscn, game/scripts/ScenePaths.cs, a new
  licenses scene and script, possibly src/Core (text formatting) with tests, and a smoke test.
