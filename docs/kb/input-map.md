# Input map

Lists every InputMap action: its default keys, where it is defined and which code handles it.
Maintained by kb-keeper. CI kb-check fails if an action in project.godot is missing here.

menu_left and menu_right are NOT in project.godot. They are registered in code at startup by
`game/scripts/InputActions.cs` + `InputActions.EnsureRegistered` (called from `game/scripts/CharacterSelect.cs` + `CharacterSelect._Ready`),
which adds them only if they are missing. They are listed here because the select screen uses them.

menu_up and menu_down move the selection on the main menu, and on the Character Select screen they toggle the stance (Orthodox <-> Southpaw) of the boxer picked in the current step. They are not used on the ring.

The fight_* actions (ring only) are defined in project.godot with physical keycodes, one key each. They are
read every physics tick by `game/scripts/FightController.cs` + `FightController._PhysicsProcess`: "held"
actions use IsActionPressed, "fresh press" actions use IsActionJustPressed. The arrow keys are not bound to
any fight action. Escape (ui_back) is unchanged on the ring.

| Action | Default keys/buttons | Defined in project.godot | Handled in (`path` + `Type.Member`) |
|---|---|---|---|
| ui_back | Escape (physical key) | yes, [input] section | `game/scripts/Menu.cs` + `Menu._UnhandledInput`; `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput`; `game/scripts/Main.cs` + `Main._UnhandledInput` |
| menu_up | Up arrow (physical key) | yes, [input] section | `game/scripts/Menu.cs` + `Menu._UnhandledInput` (moves selection up); `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput` (fresh press toggles the stance via `CharacterSelect.ToggleStance`) |
| menu_down | Down arrow (physical key) | yes, [input] section | `game/scripts/Menu.cs` + `Menu._UnhandledInput` (moves selection down); `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput` (fresh press toggles the stance via `CharacterSelect.ToggleStance`) |
| menu_confirm | Enter and keypad Enter (physical keys) | yes, [input] section | `game/scripts/Menu.cs` + `Menu._UnhandledInput`; `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput` |
| menu_left | Left arrow (physical key) | no, registered in code by `game/scripts/InputActions.cs` + `InputActions.EnsureRegistered` | `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput` (highlight previous card, wraps) |
| menu_right | Right arrow (physical key) | no, registered in code by `game/scripts/InputActions.cs` + `InputActions.EnsureRegistered` | `game/scripts/CharacterSelect.cs` + `CharacterSelect._UnhandledInput` (highlight next card, wraps) |
| fight_forward | D (physical key), held | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (walk toward the opponent; with fight_back cancels out) |
| fight_back | A (physical key), held | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (walk away from the opponent) |
| fight_jab | J (physical key), fresh press | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (reads the press; the rule is in `src/Core/PlayerFighter.cs` + `PlayerFighter.Tick`); jab with the lead hand: left glove in orthodox, right in southpaw; key repeat and holding ignored; a press that cannot start yet is buffered for `input.bufferFrames` (8) ticks; starts out of a held guard (`guard.punchFromGuard`); starts from a slip's counter window (Active frame 7 on) or from a punch's Recovery only as a named follow-up (jab into jab = Double Jab; cross into jab only inside One-Two-Jab); any other press waits: during the 10-tick reset after an uncancelled punch only a named follow-up starts, and a waiting press expires after the buffer; the target is head, or body if fight_body is held on the press tick |
| fight_cross | K (physical key), fresh press | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (reads the press; the rule is in `src/Core/PlayerFighter.cs` + `PlayerFighter.Tick`); cross with the rear hand: right glove in orthodox, left in southpaw; fresh press only; buffered for `input.bufferFrames` ticks when it cannot start; starts out of a held guard; starts from a slip's counter window or from a jab's Recovery only as a named follow-up (One-Two; Double Jab, Cross), never from a cross's Recovery; otherwise it waits as for fight_jab; the target is head, or body if fight_body is held on the press tick |
| fight_guard | S (physical key), held | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (guard up while held, down on release; with `guard.punchFromGuard` true a jab or cross pressed while held starts at once and the guard is down for that punch, and comes back while S is still held; false: punches are ignored while held) |
| fight_slip_left | Q (physical key), fresh press | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (slip to the boxer's left; a jab or cross pressed from the slip's Active frame 7 on cancels it; a slip cannot cancel into a slip) |
| fight_slip_right | E (physical key), fresh press | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (slip to the boxer's right; same counter window and rules as fight_slip_left) |
| fight_body | L (physical key), held | yes, [input] section | `game/scripts/FightController.cs` + `FightController._PhysicsProcess` (IsActionPressed into the punch target: held on the tick a jab or cross key is pressed = body, not held = head; a buffered punch keeps the level of its press tick; L alone does nothing, no move, walk or guard) |
