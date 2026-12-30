### Fixed

- **Library controls use their default members in VB6 code** (#790). Assigning to a ProgressBar or
  Slider sets its Value, and assigning to an MSFlexGrid sets the current cell's Text. This works
  through forms, object variables and bang access such as `Form1!Slider1 = 4`. Controls such as a
  ListView that have no default member raise trappable error 438 when used as a value or a Let target.
- **A Variant that holds an SSTab takes a new value** (#790). `v = 5` after `Set v = SSTab1` did nothing.
