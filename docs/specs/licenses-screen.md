# Spec: Licenses screen

Status: DRAFT   Issue: #3

## Goal
Add a Licenses entry to the main menu that shows the license notices the game must ship with (see docs/licenses/README.md). It makes the game legal to hand to other people.

## Player story
As a player, I want to open Licenses from the main menu, move through the text comfortably and come back with one key, so that I can read the notices without getting lost.

## Menu entry
Order, top to bottom: **New Game (0), Licenses (1), Exit (2)**. Exit stays last. Licenses looks and behaves like the other items (hover, click, Up/Down with wrap-around, Enter).

Focus when the menu appears:

| Arriving from | Selected item |
|---|---|
| Licenses screen (any way of leaving it) | Licenses |
| Launch, ring, Character Select | New Game (unchanged) |

The "return to Licenses" choice is used once. A later arrival from somewhere else selects New Game again. A mouse pointer resting over another item does not override it until the mouse moves.

This spec replaces the parts of docs/specs/main-menu.md that assume two items (item table, AC9, AC10, playtest item 1). Down then Enter now opens Licenses, not Exit.

## Screen content
A new screen with one continuous, scrollable text in four sections, in this order. Each section starts with a visibly larger heading.

| # | Heading | Content |
|---|---|---|
| 1 | Godot Engine | The line "This game is made with the Godot Engine.", then `Engine.GetLicenseText()` unchanged. |
| 2 | Third-party components | Every entry of `Engine.GetCopyrightInfo()`, in the engine's order: the component name, then for each part its copyright lines (each as "Copyright: <line>") and "License: <id>". |
| 3 | License texts | Every entry of `Engine.GetLicenseInfo()`, in the engine's order: the license id as a subheading, then its full text unchanged. |
| 4 | .NET runtime | The notice below. |

The source file lists (`files`) in the copyright entries are not shown: they are long lists of engine source paths and are not part of the notices.

Text is shown literally. Square brackets and angle brackets in license texts are never read as formatting (no BBCode).

### .NET runtime notice (exact wording)
MIT requires the copyright notice **and** the permission text to travel with every copy. A one-line "MIT-licensed by the .NET Foundation" notice is **not** enough, so the full text is shown. The copyright line and license text match the `LICENSE.TXT` shipped in the .NET runtime package.

Each paragraph below is a single line in the game, so it wraps to the window. The line breaks inside paragraphs here are only for this document.

```
This game is written in C# and includes files from the .NET runtime. The .NET runtime is distributed
under the MIT License, reproduced in full below.

The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so,
subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial
portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT
LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN
NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE
SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## Layout and narrow windows
Code-built Control nodes, default font, same dark background and colours as the menu.

- **Header (fixed):** title "Licenses", and under it the current section, "Section 2 of 4: Third-party components".
- **Text area (fills the rest):** the scrolling text, with a vertical scrollbar at least 12 px wide that is always visible. On wide windows the text column is at most about 800 px, centred.
- **Footer (fixed):** a "Back" button, always drawn in the menu's selected style (it is what Enter activates), and the hint "Up/Down scroll | PgUp/PgDn page | Left/Right section | Home/End top/bottom | Esc back".

Narrow windows:
- Body text keeps its size (at least 16 px). It is never scaled down to fit.
- Text, header and hint wrap to the window width. There is no horizontal scrolling. A word longer than a line (a URL, for example) breaks across lines.
- Resizing re-wraps at once and keeps the player in the same section.
- Guaranteed down to a window of 360 x 360 px: header, Back button, scrollbar and several lines of text are all visible and do not overlap. Smaller windows are not guaranteed.
- Engine texts have their own line breaks, so in a narrow window some lines look uneven. That is accepted; the words are not altered.

## Getting through the long text
- The screen always opens at the top.
- Left/Right jump between the four section headings. Right goes to the next heading below the top of the view. Left goes to the nearest heading above it (so from mid-section it first returns to that section's start). Neither wraps. A heading too near the end to reach the top scrolls to the bottom.
- Home and End go to the very top and bottom (End shows the .NET notice).
- Up/Down move 3 lines. PgUp/PgDn move one view height minus 2 lines, so some text carries over. Holding any of these four keeps scrolling.
- Mouse wheel over the text, and dragging the scrollbar, work as usual.
- The header's section is the last heading at or above the top of the view. At the very bottom it is section 4.

## Controls
| Action | Key | Notes |
|---|---|---|
| menu_up / menu_down | Up / Down arrow | Existing. Menu: move selection. Licenses: scroll 3 lines, repeats while held. |
| menu_left / menu_right | Left / Right arrow | Existing (registered by `InputActions.EnsureRegistered`). Licenses: previous / next section, fresh press only. |
| menu_page_up / menu_page_down | Page Up / Page Down | New, physical keys, in project.godot. Repeat while held. |
| menu_home / menu_end | Home / End | New, physical keys, in project.godot. |
| menu_confirm | Enter, keypad Enter | Existing. Licenses: activates Back. Fresh press only. |
| ui_back | Escape | Existing. Licenses: back to the menu, never quits. Fresh press only. |
| (mouse) | Click, wheel, drag | Back button, text area, scrollbar. |

The four new keys are free in docs/kb/input-map.md. No control on this screen takes Godot keyboard focus, so the built-in UI actions never scroll a second time.

## Acceptance criteria
Logic that needs no engine (selection start index, back decision, building the document from plain data, section-jump targets, current section) lives in src/Core and is unit-tested (AC1 to AC5). The rest is checked in the running game, with the smoke scene where practical.

- AC1. **Given** a menu selection over 3 items, **when** it is created with no start index, **then** index 0 is selected; **and when** created with start index 1, **then** index 1 is selected and Down gives 2.
- AC2. **Given** the current screen is Licenses, **when** `ScreenFlow.OnBack` is evaluated, **then** the result is `GoToMenu`.
- AC3. **Given** sample data with two components (one with two parts) and two licenses, **when** the document is built, **then** it has the four sections in order, every name, copyright line, license id and license text appears once per input entry, text containing `[yyyy]` and `<name>` is unchanged, and section 4 equals the wording above.
- AC4. **Given** section headings at known positions, **when** next or previous section is requested from the top, mid-section, on a heading, and the bottom, **then** the target follows "Getting through the long text", never below 0 or past the maximum scroll.
- AC5. **Given** a scroll position, **when** the current section is asked for, **then** it is the last heading at or above it, and section 4 at the maximum scroll.
- AC6. **Given** the menu, **when** it appears after launch, **then** it shows New Game, Licenses, Exit in that order with New Game selected.
- AC7. **Given** the menu, **when** the player presses Down then Enter, or clicks Licenses, **then** the Licenses screen opens at the top within 2 seconds, and a held Enter does not close it again.
- AC8. **Given** the Licenses screen, **when** its text is compared with the running engine, **then** it contains the full `GetLicenseText()` result, every component name from `GetCopyrightInfo()` and every license from `GetLicenseInfo()` with its full text.
- AC9. **Given** the screen is at the top, **when** the player uses Down, PgDn, Right, End, Up, PgUp, Left and Home, **then** each moves as described, Home and End reach the first and last line, and the header names the current section.
- AC10. **Given** the screen is open, **when** Down or PgDn is held, **then** it keeps scrolling until released or at the bottom, with no visible stutter that blocks input.
- AC11. **Given** the screen is open, **when** the player uses the wheel or drags the scrollbar, **then** the text scrolls and the header updates.
- AC12. **Given** the screen was reached from the menu, **when** the player presses Escape, presses Enter, or clicks Back, **then** the menu appears with Licenses selected and the game is still running.
- AC13. **Given** the screen is open, **when** Escape is held for two seconds, **then** the game returns to the menu once and does not quit.
- AC14. **Given** the player returned from Licenses, **when** they start a game and later return from the ring or Character Select, **then** New Game is selected.
- AC15. **Given** a window 360 x 360 px, and again at 360 x 640 px, **when** the screen is opened or resized while open, **then** the body text keeps its size, wraps with no clipped words or horizontal scrollbar, and Back stays visible.
- AC16. **Given** project.godot, **when** inspected, **then** `menu_page_up`, `menu_page_down`, `menu_home` and `menu_end` exist with the keys above.

## Balance values
No gameplay numbers. Font sizes, colours, margins and scroll steps are constants in the screen script. Pointer: none.

## Boxing notes
none. No real-boxing claims.

## Out of scope
- Other menu changes, settings, restyling, transitions, sound, external assets, gamepad, touch.
- Search, a clickable table of contents, copying text, opening links.
- The .NET runtime's own third-party notices (see Open questions).

## Open questions
- The .NET runtime package also ships a `THIRD-PARTY-NOTICES.TXT` for code bundled inside the runtime. This screen does not show it. Recommendation: do not block this task; open a follow-up to include those notices with the game before it is distributed publicly.

## Playtest checklist
Five things the client checks by hand at G3.
1. Launch the game: the menu reads New Game, Licenses, Exit. Open Licenses with the keyboard: a readable text appears at the top, headed "Godot Engine". Press Escape: you are back on the menu with Licenses highlighted and the game still open.
2. Open it again. Press Right repeatedly: you land on "Third-party components", "License texts", then ".NET runtime", and the line at the top names where you are. Press Home, then End: first and last lines of the text.
3. Hold Down, then hold Page Down: the text scrolls steadily. Then scroll with the mouse wheel and drag the scrollbar.
4. Make the window as narrow as a phone screen: the text wraps, stays the same size, nothing is cut off at the sides, and the Back button is still there.
5. Click Back with the mouse: the menu shows Licenses highlighted. Then choose New Game, press Escape to leave: the menu now highlights New Game.
