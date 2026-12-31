### Added

- **A FileListBox can have several files selected** (#164). A form with `MultiSelect` 1 or 2 didn't start. Clicks and keys select as in a ListBox, and the program reads and
  writes `Selected(i)`, also with one choice. With several, `FileName` is the file with the focus, selected or not.
