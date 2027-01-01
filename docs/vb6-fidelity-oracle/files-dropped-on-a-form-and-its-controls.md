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

A drag within the program and text from another program have [their own section](#a-drag-inside-a-program-oledragmode-oledrag-olestartdrag-and-what-follows-2026-12-31-make-native-and-p-code-sp6).

**Not measured:** an MDI form and a UserControl; how often `OLEDragOver` comes while the pointer stands still; the pointer's picture for each `Effect`; other code pages.

## A drag inside a program: `OLEDragMode`, `OLEDrag`, `OLEStartDrag` and what follows (2026-12-31, `/make`, native and p-code, SP6)

**The question.** Which events does the source of a drag get, in which order beside the target's, what does `Data` hold when VB6 fills it by itself, and which `Effect` arrives where?

**The probe:** 156 drags with the real mouse between the controls of one form, and between that form and WordPad. The program wrote down every event of source and target. A second process moved the mouse, as a program that drags doesn't get its own timers. Native and p-code gave the same.

### The order

`P.OLEDrag` in `P_MouseDown`, with `Data.SetData "hello", vbCFText` and `AllowedEffects = 3` in `P_OLEStartDrag`, dropped on a TextBox with `OLEDropMode` 1:

1. `P_MouseDown`, `P_OLEStartDrag` (`AllowedEffects` **0**, `Data` empty);
2. `U_OLEDragOver` with `State` 0 and `Effect` 3, then `P_OLEGiveFeedback` with what the target left in `Effect`, `DefaultCursors` True;
3. `U_OLEDragOver` with `State` 2, and so on;
4. `U_OLEDragDrop` with `Effect` 3, `P_OLECompleteDrag` with what the target left in it;
5. **the line after `P.OLEDrag`.** It doesn't return before. No `P_MouseUp` comes, and none for the target.

- **`AllowedEffects` starts at 0 for `OLEDrag`, and with 0 nothing is dragged:** no event after `OLEStartDrag`, no `OLECompleteDrag`, and the next line runs at once. The same without any data.
- **The target's `Effect` comes in as `AllowedEffects`,** 1, 2, 3 or 7, whichever keys are held.
- `Effect = 0` in `OLEDragOver`: `P_OLEGiveFeedback` 0, no `OLEDragDrop`, `P_OLECompleteDrag` 0. Esc the same, and a click without a move.
- **What `OLEDragDrop` leaves in `Effect` is what `OLECompleteDrag` gets,** 0, 1, 2 and 4, also when it wasn't allowed: 2 with `AllowedEffects` 1.

### `Data` in `OLEStartDrag`

| | |
|---|---|
| `SetData "hello", 1`, `SetData "hello"`, `SetData 5, 1` | text; the last one is "5" |
| `SetData picture, 2`; `SetData picture` | format 2 alone; **format 8 alone** |
| text and a picture | both |
| `SetData , vbCFText` | promised: `GetFormat(1)` is True, and **`P_OLESetData` comes when the target calls `GetData`,** with `DataFormat` 1. `SetData` there gives it |
| `SetData , vbCFFiles` and `Files.Add` | the files; `Files.Add` alone gives nothing to drag, and no error |
| `SetData b, n`, a Byte array and a format from `RegisterClipboardFormat` | taken when `Data` is declared as `DataObject`; **675 through an Object** |
| `SetData "a", 99`; `SetData picture, 1`, `SetData "a", 2`, `SetData Null, 1`; `SetData` with nothing | 675; 461; 673 *Expected at least one argument* |
| **`GetData`, of any format** | **425** there. `GetFormat` and `Files` can be read |
| `Clear` | no error |

### `OLEDragMode` 1, automatic

**No `MouseDown` comes while VB6 waits to see whether it's a drag.** For a mere click it comes, and for a drag it never does.

| Source | `Data` | `AllowedEffects` | |
|---|---|---|---|
| TextBox, from its chosen text | text | 3 | without chosen text it's an ordinary mouse: `MouseDown`, `MouseUp` |
| ComboBox, from its chosen text | text | 3 | |
| ListBox | the item's text | **1** | in one of eight ways I tried, see below |
| PictureBox, Image, with a bitmap | formats 2, 8 and 9 | 3 | |
| PictureBox with an enhanced metafile | 14 | 3 | |
| PictureBox with an icon, or empty | nothing | 3 | `OLEStartDrag`, and no drag |

`OLEStartDrag` can change both: `Data.Clear` and other text, `AllowedEffects = 1`.

### `OLEDropMode` 2, automatic

No `OLEDragOver` and no `OLEDragDrop`.

| Target | Takes | |
|---|---|---|
| TextBox, RichTextBox | text | `Change`. The TextBox gets the focus after the drop |
| PictureBox | a picture | `Change` |
| a kind it can't take | | `OLEGiveFeedback` 0, `OLECompleteDrag` 0 |

- **It's a move when that's allowed.** `Effect` is 2, and **an automatic source loses what was dragged:** the chosen text, the whole picture. With `AllowedEffects` 1 it's a copy. With `OLEDrag` nothing is taken away; that's the program's to do in `OLECompleteDrag`.
- **With Ctrl it said 1, copy,** in `OLEGiveFeedback` as long as Ctrl was down.
- A TextBox can be both: "hello" dragged behind "world" in the same one gave " worldhello", with two `Change`.

### From WordPad, and to it

"hello" of "hello **world**":

| | |
|---|---|
| `GetFormat` | True for 1, 3, 13, 14 and `vbCFRTF` |
| `GetData(1)`; `vbCFRTF`; 14 | "hello " with the blank WordPad takes along; RTF; a picture of `Type` 4 |
| `Effect` | 3 |
| **the drop leaves `Effect` alone, at 3, or sets 2** | **the word is gone in WordPad** |
| the drop sets 1 or 0 | it stays |
| a TextBox and a RichTextBox with `OLEDropMode` 2 | take the text, and it's gone in WordPad |
| a PictureBox with `OLEDropMode` 2 | takes the metafile, and it's gone in WordPad |
| text, a promised text or a bitmap dragged to WordPad | `OLEGiveFeedback` 1, `OLECompleteDrag` 1, also from an automatic source; it's copied |

So a program that only wants to read what's dropped has to set `Effect = 1`.

**Not measured, or measured without a rule:**
- **The lists and the RichTextBox as automatic sources.** A ListBox began a drag, in both builds, when it had the focus and the pointer moved in steps of 3 pixels and more after 800 ms. It didn't without the focus, after a click, or in steps of one pixel after 0, 80, 240 and 1000 ms. A ListBox with `MultiSelect` 1, a FileListBox and a RichTextBox never did, in any of these ways. In all of them no `MouseDown` came either, but in the RichTextBox. VB6's help lists all four as able to, so something was missing in my way of dragging.
- **Ctrl or Shift held until the drop.** In this guest a key sent by a program was up again before the button was.
- A drag onto another form, an MDI form or a UserControl, `DefaultCursors = False` with a pointer of the program's own, and the ListView's and TreeView's own `OLEDrag`.
