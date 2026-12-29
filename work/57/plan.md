# Task 57 plan: points-decision end text cut off on narrow windows

- [x] Repro: smoke layout check `game/scenes/smoke/SmokeEndText.cs` (every outcome, 5 window sizes, resize while
      shown). Test: smoke FAILS on the current code (20 "does not fit", points decisions and draws at 800 to 1024).
- [x] Core `TextFit.FontSize` (largest size up to the base that fits a width). Test: `tests/Core.Tests/TextFitTests.cs`.
- [x] `HealthHud` fits the end-text font to the window, again when the text or width changes. Test: smoke passes.
- [x] Four checks from docs/process/commands.md.

## Fix choice
Shrink the font, not wrap: at 800x600 the three lines already end near the "Target:" label, so a wrapped
fourth line would overlap it. Wide windows keep 56 pt.
