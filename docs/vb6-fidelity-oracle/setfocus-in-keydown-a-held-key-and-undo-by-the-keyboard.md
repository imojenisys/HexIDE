## SetFocus in KeyDown, a key held down, Ctrl with the arrows in a password box, Columns, and Undo by the keyboard (2026-12-27, #9058, `/make`, p-code, SP6)

**The probe.** One program with text boxes, lists, combo boxes and a button, each with handlers that log every event, the control's state, and whether the key is physically still down. The keys were typed from outside with real key events, at VB6's own message loop. 356 cases. 294 of them ran again in a second program without any `Declare`, whose slow handler loops on `Timer`: 293 gave the same events. In the other one, Backspace held down with a slow handler, the repeats fell on the KeyDowns differently. A list has ten items, and six fit into a column.

**The rule: VB6 finishes a key in the control where it was pressed.** Where the focus goes in the meantime doesn't matter, nor how long a handler takes.

### SetFocus to another control in KeyDown

| Key in the first control | What happens |
|---|---|
| a letter in a TextBox, combo box, ListBox | **KeyPress and the letter in the first,** Change or Click there, then LostFocus, GotFocus, and KeyUp in the second |
| an arrow or page key in a ListBox (also with `Columns`) or in a combo box of any Style | **the item of the first moves,** Click there, then the focus goes to the second |
| Right, Backspace, Delete in a TextBox | done in the first, then the same |

- **It makes no difference how long the handler takes:** `SetFocus` alone, 200 ms of `Sleep` or of a loop before it, or `Sleep` after it give the same events in the same order, in all 23 cases each. The second control has the focus at the end.
- With `SetFocus: DoEvents` the focus moves first. **The key still works on the first control,** and its Click or Change comes after the second one's KeyUp. A letter is as above.
- **`Enabled = False` and `Visible = False` in KeyDown:** the same. The letter or the arrow is still done, then the focus goes on to the next control in tab order.
- **`SetFocus` in KeyPress:** the letter goes into the first as well. Here KeyUp comes to the second before LostFocus and GotFocus.
- **A `MsgBox` in KeyDown,** closed with Enter: the letter goes into the box, and the arrow moves the item, once it's closed. The first control then gets the KeyUp of the Enter.
- **Space on a button:** the focus goes to the second and comes back, and the button's Click is raised. With `DoEvents` it comes back without a Click. Measured, no rule that I'd defend.

### A key held down

One press, 300 ms, then 25 repeats at 33 ms, then the key is let go: 26 in all, in 1.1 seconds.

| | Quick handler | KeyDown takes 200 ms |
|---|---|---|
| an arrow in a TextBox, ListBox or dropdown list | 26 moves, in the list 16 | **6 KeyDowns, 6 moves. The others are lost** |
| a letter, Backspace in a TextBox | 26 | **6 KeyDowns, 6 KeyPresses, and yet 26 letters,** each with its Change |

- **After the key is let go, one KeyDown still comes** from a slow handler, in all 8 cases. For an arrow that's one more move, never more. (With a quick handler the log shows one as well, but there it's the typer's doing: its last repeat and the release were sent together.)
- **For a letter that last KeyDown can bring many:** Windows counts the repeats that nobody fetched, and the box puts them all in. With `Change` taking 200 ms, 18 of 26 Backspaces were done after the key was let go, 3.6 seconds of them.
- So an arrow counts once for each KeyDown, however many repeats are in it, and a letter as often as it was repeated.
- The list's 16 is probably the probe's doing, as its handler reads 60 items each time. Reasoned, not checked.

### Ctrl with Left and Right in a box with PasswordChar

`my secret-one two  three`:

| | A plain box | With `PasswordChar` |
|---|---|---|
| Ctrl+Right from 0 | 3, 10, 14, 19, 24 | **24 at once** |
| Ctrl+Left from 24 | 19, 14, 10, 3, 0 | **0 at once** |
| from 5, Ctrl+Right, Ctrl+Left | 10, 3 | 24, 0 |
| from 5, Ctrl+Shift+Right, Ctrl+Shift+Left | selects 5 to 10, 3 to 5 | selects 5 to 24, 0 to 5 |

**The words behind the stars don't show.** Ctrl+Delete deletes to the end in both, and Ctrl+Backspace types character 127 in both.

### Left and Right in a ListBox

| | `Columns = 0`, any `MultiSelect` | `Columns = 3`, `MultiSelect = 0` | `Columns = 3`, `MultiSelect` 1 or 2 |
|---|---|---|---|
| Right from 1 | 2 | **7, the next column** | **7** |
| Right in the last column | the next item, as everywhere | nothing, no Click | stays, **with a Click** |
| Left from 7 | 6 | 1 | 1 |
| Left in the first column | the item before | nothing, no Click | stays, with a Click |
| Right from 6, where the next column has no such item | 7 | nothing | stays, with a Click |
| Shift or Ctrl with them | the same item | the same | the same |

- **By columns with every `MultiSelect`.** In `MultiSelect = 1` only the outline moves, in 2 the item is chosen.
- With nothing chosen, Right goes to 6 with `MultiSelect = 0` and to 5 with 1 and 2. Left goes to 0.

### Undo by the keyboard, and the other Backspaces

| | One-line TextBox, combo box with a text | `MultiLine` | ListBox, dropdown list, button |
|---|---|---|---|
| **Alt+Backspace** | **Undo:** KeyDown with Shift 4, Change, KeyUp. **No KeyPress** | **nothing** but KeyDown and KeyUp | KeyDown and KeyUp |
| Ctrl+Z | Undo: KeyDown, KeyPress 26, Change, KeyUp | Undo: KeyPress 26, **then KeyPress 8**, Change | not asked |
| **Ctrl+Shift+Backspace** | KeyDown, KeyUp, **no KeyPress**, nothing done | the same | the same |
| Ctrl+Backspace | KeyPress 127, and the character goes in | the same | KeyPress 127 |
| Shift+Backspace | as Backspace, KeyPress 8 | the same | KeyPress 8 |
| Alt+Delete, Ctrl+Shift+Delete | KeyDown, KeyUp, nothing done | the same | the same |

- **All letters typed in a row are undone together.** A second Undo brings them back, selected.
- **In a one-line box the caret then stands at 0,** in a `MultiLine` one where the letters began.
- `KeyAscii = 0` for the 26 stops the Undo. `KeyCode = 0` in KeyDown doesn't.
- **Ctrl+Backspace's 127 is an ordinary character for the handler:** `KeyAscii = 0` stops it, 65 types `A`, and 8 deletes one character. A Locked box raises the KeyPress and takes nothing in.
- A Locked box undoes nothing.
- **`Text =` from code doesn't clear what Undo knows.** A box had typed `abcxx` and undone it. Then code set `abc`, and Backspace and Ctrl+Z gave `abcxx`: the letters from before came back.

**HexIDE differs on purpose in Ctrl+Backspace** (decided 2026-12-27): it deletes the word to the left, as every current text box does. A character 127 in somebody's text is nobody's intention. A program hears the same as in VB6: KeyPress comes with 127, and `KeyAscii = 0` stops it, the deleting too.

### The same with a RichTextBox and a MaskEdBox (native code)

`x` is pressed in the box, and its KeyDown does this:

| | RichTextBox | MaskEdBox |
|---|---|---|
| `Text3.SetFocus` | KeyDown, LostFocus, Text3's GotFocus, **and then KeyPress and Change in the box** | KeyDown, KeyPress, Change, LostFocus, Text3's GotFocus, as in a TextBox |
| `Form2.Show` | KeyDown, LostFocus, Deactivate, Activate, Text9's GotFocus, and then KeyPress and Change | KeyPress and Change, and then the others |
| `Form2.Show vbModal` | KeyPress and Change **once the form has closed** | KeyPress and Change before the LostFocus |
| `MsgBox` | KeyPress and Change once the box has closed | the same |

- **The x stays in the box where it was pressed,** in the RichTextBox. The MaskEdBox raises KeyPress and Change and yet has no x afterwards, in all four rows. Without anything in KeyDown it has it.
- **A MaskEdBox by itself:** digits, Backspace, Tab, Shift+Tab, Enter with a Default button and Esc raise what a TextBox raises. Tab and Shift+Tab have no KeyDown.

### Sixty letters, and each sends the focus on (2026-12-28, `/make`, native, SP6, real keys)

Three text boxes, each with `SetFocus` to the next one in KeyDown, and 60 letters at 25, 60 and 110 ms, while a Timer's handler is busy for 0, 4, 12 or 25 ms of every 20 to 100. 24 programs in all. **VB6 loses none
of the 1,440 letters, and each goes into the box where its key was pressed.**

HexIDE 0.11.0 and 0.12.0 lost up to four of sixty and put others into the next box, in all eight of these programs that were tried. The losses were Avalonia's: as the focus goes to another text box it resets the input
method in a job of its own, which tells the window to ignore the next character, and that may run between a key and its letter. `DroppedLetters` takes it back. Avalonia 12.2 loses none by itself. Since then the 24 programs hear what VB6's hear.

### A key with two letters (2026-12-29, `/make`, native, SP6, real keys, the US-International layout)

The accent and then X type `'x`: two letters of one key. What X's KeyDown does counts for both.

| | VB6 |
|---|---|
| KeyDown of X: `Text2.SetFocus`, also from `Form_KeyDown`, and in a combo box | KeyPress 39, Change, KeyPress 120 and Change in the first control, and then LostFocus and GotFocus |
| KeyDown of X: a `MsgBox` | both in the first box, once the message box has closed |
| KeyDown of X: `KeyCode = 0`, or 200 ms of `DoEvents` | both in the first box |
| KeyPress 39: `Text2.SetFocus` | both in the first box, then the focus events |
| KeyPress 39: `KeyAscii = 0` | the x alone |
| KeyPress 39: a `MsgBox` | KeyPress 120 comes while the message box is open, and the text is `x'` |
| KeyDown of the accent: `Text2.SetFocus` | the accent has no letter yet. X, and also E, belong to the second box: `'x`, `é` |

HexIDE does the same but for the last row but one, where the x waits for the message box and the text is `'x`.

### What HexIDE does otherwise

- A MaskEdBox keeps the letter, whatever its KeyDown does. A letter that's lost is no use to anybody.
- A RichTextBox has its letter's KeyPress before the focus events if its KeyDown takes longer than a few milliseconds, and while a modal form is open. It raises no GotFocus and LostFocus of its own yet (#8035).

- After `SetFocus` in KeyPress, LostFocus and GotFocus come before the KeyUp.
- After a `MsgBox` in KeyDown, the KeyUp of the Enter that closed it doesn't come. A combo box selects its text again only after an arrow or Delete has done its work; in VB6 it's
  before, so Delete empties it.
- A letter or Backspace held down over a slow handler counts once for each KeyDown, as an arrow does.
- Ctrl+Backspace and Ctrl+Delete delete a word, as nearly everywhere today. A program hears the KeyPress 127 as in VB6, and `KeyAscii = 0` stops it.
- Ctrl+Z takes back one letter at a time and has no KeyPress yet (#7850).

### Not measured

Native code. A real keyboard's own repeat: these came from `keybd_event`, at 33 ms. A RichTextBox and a MaskEdBox with other keys than a letter.
