# Plan: Licenses screen (issue #3)

Spec: docs/specs/licenses-screen.md. One line per step, each with its test.

- [x] 1. Core: `MenuSelection` takes an optional start index. Test: `MenuSelectionTests` (AC1).
- [x] 2. Core: `Screen.Licenses` goes back to the menu. Test: `ScreenFlowTests` (AC2).
- [x] 3. Core: `MainMenuItem` order and the one-time "return to Licenses" choice (`MenuStart`). Test: `MainMenuTests` (AC12, AC14 logic).
- [x] 4. Core: `LicenseDocument` builds the four sections from plain data, with the .NET notice and section paragraph indices. Test: `LicenseDocumentTests` (AC3).
- [x] 5. Core: `LicenseScroll` next/previous section, current section, line and page steps, resize anchor, column margin. Test: `LicenseScrollTests` (AC4, AC5).
- [ ] 6. Game: `menu_page_up`, `menu_page_down`, `menu_home`, `menu_end` in project.godot. Test: smoke `licenses` section (AC16).
- [ ] 7. Game: menu shows New Game, Licenses, Exit; starts on the remembered item. Test: smoke (AC6, AC12, AC14).
- [ ] 8. Game: Licenses scene and thin screen script (RichTextLabel, literal text, header, Back, hint). Test: smoke (AC7 to AC9, AC11, AC13, AC15).
- [ ] 9. Smoke: `SmokeLicenses.cs` drives the real menu and screen; three-button check in `Smoke.cs`. Test: `SMOKE: licenses ok` and PASS.
- [ ] 10. All four checks of docs/process/commands.md pass.

Playtest checklist (spec) covers what only a person can judge: smooth held scrolling (AC10), dragging the scrollbar (AC11), narrow-window look (AC15).
