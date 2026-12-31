### Fixed

- **Aligned PictureBoxes on an ordinary form share its layout with a Toolbar or StatusBar** (#7168).
  The controls stack by their saved positions, and the boxes raise `Resize` when a form or bar change
  alters their size. The first layout can raise the boxes' events during `Form_Load`.
