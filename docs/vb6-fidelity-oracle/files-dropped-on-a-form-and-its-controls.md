## Files dropped on a form and its controls (2026-12-31, `/make`, native and p-code, SP6)

**The question.** With `OLEDropMode` 1, what do `OLEDragOver` and `OLEDragDrop` get when somebody drags files from Windows onto a form? What's in `Data`, what does `Effect` do, and which control gets the events?

**The probe:** 62 drags with the real mouse, from icons on the desktop of a Windows 10 guest onto a form with eleven controls, Windows' `Explorer` being the source. The program wrote down every event with all its arguments. Native and p-code gave the same.

### The events, in order

| | `State` | `Effect` | `Button` | X, Y |
|---|---|---|---|---|
| the pointer comes in | 0, `OLEDragOver` | 7 | 1 | where it is |
| it's over the form or control | 2 | 7 | 1 | where it is |
| it goes away, or Esc | 1 | 0 | 1 | **0, 0** |
| the button goes up | `OLEDragDrop`, without another `OLEDragOver` | 7 | **0** | where it is |

- **X and Y** count from the target's own corner, in twips, or in the `ScaleMode` of the form or PictureBox that is the target.
- **`Shift`** is 1, 2 and 4 for Shift, Ctrl and Alt, and added up. A key pressed on the way brings an `OLEDragOver` with `State` 2. `Effect` stays 7.
- **With the right button** `Button` is 2, and the drop comes as it goes up, without a menu of Windows.
- Afterwards came a `MouseMove`, and no `Activate` and no `GotFocus`.

### Who gets them

With `OLEDropMode` 1: the form, TextBox, ListBox, PictureBox, Label, Image, CommandButton, Frame, ComboBox, RichTextBox, ListView and TreeView, each its own. The property can be set at run time.

| | |
|---|---|
| **a control with 0 on a form with 1** | **nobody.** The form gets `State` 1 as the pointer reaches the control, a Label's and an Image's too, and nothing can be dropped there |
| a TextBox with 0 in a Frame with 1 | nobody |
| a disabled TextBox with 1, on a form with 1 | the form, with its own X and Y |
| a disabled PictureBox or Label with 1, on a form with 0 | nobody |
| everything 0 | nobody |
| 2, automatic: TextBox, PictureBox, Image | no event, nothing happens |
| 2, automatic: RichTextBox | no drag event. It takes the file in as an object: `Change`, and `Text` is a space |

### `Effect`

- **0 in `OLEDragOver` refuses the drop:** as the button goes up comes `State` 1 instead of `OLEDragDrop`. 1, 2, 3, 4 and even 99 allow it.
- **What `OLEDragOver` sets isn't handed on:** `Effect` is 7 in the next one and in `OLEDragDrop`.
- In `OLEDragDrop` 0, 1, 2, 4 and 99 raised no error, and **the file stayed on the desktop each time, also with 2, `vbDropEffectMove`.**

### `Data`

A `DataObject`, its `Files` a `DataObjectFiles`, each file a String: the whole path with its drive.

| | |
|---|---|
| three files chosen and dragged by the third | `Files.Count` 3, **the one under the mouse first,** then the others in their order |
| a folder; a folder and a file | among the files, like a file |
| a name with a letter outside the code page, `zz-中é.txt` | **`zz-?é.txt`,** so such a file can't be opened by it |
| `Files(1)`, `Files.Item(1)`, `For Each` | the names |
| `Files(0)`, `Files(99)`; `Files("x")` | error -2147352565 *Subscript out of range*; 13 |
| `GetFormat` | True for 15, `vbCFFiles`, and False for 1, 2, 3, 7, 8, 9, 13, 14, `vbCFRTF` and 99 |
| `GetData(15)` | **error 5** |
| `GetData` 1, 2, 13, 99 | 461 *Specified format doesn't match format of data* |
| `Files.Add "C:\x.txt"`, `Files.Remove 1`, `Files.Clear` | no error, and `Count` follows |
| `Data.Clear`, `Data.SetData "a", 1` | 425 *Invalid object use* |
| `DoEvents` in the handler | `Data` is as before |
| **`Data` kept in a variable, after the event** | **425** for `Files` and `GetFormat` |

**Not measured:** a drag within the program, by `OLEDrag` or `OLEDragMode` 1; text or a picture dragged from another program; an MDI form and a UserControl; how often `OLEDragOver` comes while the pointer stands still; the pointer's picture for each `Effect`; other code pages.
