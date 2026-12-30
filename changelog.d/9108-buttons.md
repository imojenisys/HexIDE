### Fixed

- **A `CheckBox` and a `CommandButton` pressed with Space keep their `Click` when `KeyPress` or `KeyUp` hides or disables them, or moves the focus** (#9108), and so does the tick. A `SetFocus` in their
  `KeyDown` gives the focus back to the button for this key, as in VB6. `KeyCode = 0` stops the `Click` also when the key is up again before `KeyDown` has run. F4 opens no list of a `ComboBox` that `KeyDown` has disabled.
