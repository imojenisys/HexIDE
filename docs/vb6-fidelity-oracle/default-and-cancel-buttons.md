## Default and Cancel buttons (2026-11-17, #4371)

**The question.** How do a CommandButton's `Default` and `Cancel` behave at run time? Can a program read and set them,
can more than one button hold them, and what do Enter and Esc do when the button that holds one is disabled or hidden?
Which button wins when a `.frm` names two? Where does the thick default border sit as the focus moves?

The key routing with a Default and a Cancel button present, and with neither, is on
[the key-events page](key-events-keydown-keypress-and-keyup.md). This page adds the property's own behaviour.

**The probe:**
- **The software:** VB6 SP6 (6.00.9782), on Windows 10, in the en-GB user locale.
- **The form:** Text1 (TabIndex 0), then Command1 "OK" (1, `Default = -1 'True` in the `.frm`), Command2 "Cancel"
  (2, `Cancel = -1 'True`) and Command3 "Three" (3, neither), and a Timer that ends the program after four seconds.
- **The log:** Text1's KeyDown, KeyPress, KeyUp and Change, and each button's Click, written to a file. `St` writes
  every button's `Default` and `Cancel`.
- **The modes**, from `Trim$(Command$)` in `Form_Load`, under `On Error Resume Next` with `Err.Number` logged:

  | Mode | What `Form_Load` does |
  |---|---|
  | read | nothing |
  | move | `Command3.Default = True`, then `Command3.Cancel = True` |
  | off | `Command1.Default = False` and `Command2.Cancel = False` |
  | disabled | `Command1.Enabled = False` and `Command2.Enabled = False` |
  | hidden | `Command1.Visible = False` and `Command2.Visible = False` |
  | both | `Command1.Cancel = True` |

- **The input:** a driver on the guest's console started the program, activated it, and typed Enter, then Esc, with
  SendKeys, Text1 holding the focus.
- **The builds:** native code and p-code logged the same lines in every mode.

**Results:**

| Mode | `Default`/`Cancel` after `Form_Load` | Enter | Esc |
|---|---|---|---|
| read | Command1 Default, Command2 Cancel | Command1 Click | Command2 Click |
| move | **Command3 Default and Cancel; Command1's Default and Command2's Cancel are now False**, err 0 | Command3 Click | Command3 Click |
| off | none, err 0 | Text1 KeyDown 13, KeyPress 13, KeyUp 13 | Text1 KeyDown 27, KeyPress 27, KeyUp 27 |
| disabled | **still Command1 Default, Command2 Cancel** | Text1 KeyDown 13, KeyPress 13, KeyUp 13 | Text1 KeyDown 27, KeyPress 27, KeyUp 27 |
| hidden | **still Command1 Default, Command2 Cancel** | Text1 KeyDown 13, KeyPress 13, KeyUp 13 | Text1 KeyDown 27, KeyPress 27, KeyUp 27 |
| both | **Command1 Default and Cancel; Command2's Cancel is now False**, err 0 | Command1 Click | Command1 Click |

So:
- **A program reads and sets both properties** with no error.
- **Each is held by at most one button.** Setting it on one button clears it on whichever held it before.
- **One button may hold both.** Enter and Esc then both click it.
- **A disabled or hidden holder keeps the property but doesn't take the key.** Enter or Esc then goes to the focused
  control as ordinary key events, exactly as on a form with neither button.

### Two buttons that both say `Default` in the `.frm`

**The probe:** a form with Text1 and two CommandButtons, CmdA (TabIndex 1) and CmdB (TabIndex 2), each with both
`Default = -1 'True` and `Cancel = -1 'True` in the `.frm`. `/make` built it with no message. Two builds of each,
native and p-code, which agreed:

| `.frm` order | After loading | Enter | Esc |
|---|---|---|---|
| CmdB, then CmdA | **CmdA** Default and Cancel, CmdB neither | CmdA Click | CmdA Click |
| CmdA, then CmdB | **CmdB** Default and Cancel, CmdA neither | CmdB Click | CmdB Click |

**The later one in the file wins.** The first row alone couldn't tell "later in the file" from "lower TabIndex" or
"first by name", since CmdA was all three; the second row swapped only the file order, and the winner followed it.
This is what the run-time exclusivity above predicts if the loader sets the properties in file order.

### The default border, as the focus moves

**The probe:** the same form, the timer disabled, a screenshot after each Tab from Text1.

| Focus | Thick dark border |
|---|---|
| Text1 | on OK, the Default button |
| OK | on OK, with the focus rectangle |
| Cancel | **on Cancel, and OK loses it** |
| Three | **on Three, and OK loses it** |

The border marks the button Enter would click: the Default button while a control that isn't a button has the focus,
and otherwise the focused button, which Enter clicks whatever `Default` says (key-events page).

**Not measured:**
- the Properties window: whether setting `Default` on a second button at design time clears it on the first, or saves
  both and leaves the load to pick the later one;
- a Default button on a frame or other container, or inside a UserControl;
- changing `Default` while a button has the focus;
- whether `Cancel` on a disabled or hidden button behaves differently from `Default` in any case other than Esc.

### The default border's pixels (2026-11-18, #4391)

**The probe:** a form from #2325's key-events probe (`key-events-keydown-keypress-and-keyup.md`, mode D), holding
Command1 `OK`, the Default button, and Command2 `Cancel`, the Cancel button. Each was 975 by 375 twips, one above the
other. A PictureBox had the focus. One screenshot of the guest's console at 100%, before any key was pressed, read pixel
by pixel. **That screenshot is 16-bit colour,** so a grey of 100 reads (99,101,99) and a grey of 105 reads
(107,105,107).

| From the outside in | OK, the Default button | Cancel |
|---|---|---|
| Left and top, 1st pixel | **the frame**, (99,101,99) | white (255,255,255) |
| 2nd | white | light grey (231,227,231) |
| 3rd | the face | the face |
| Right and bottom, 1st pixel | **the frame**, (99,101,99) | dark shadow (107,105,107) |
| 2nd | dark shadow | shadow (165,162,165) |
| 3rd | shadow | the face |

- **The default border is a one-pixel frame on the button's outermost pixels,** and the usual 3D edge moves in by one
  pixel inside it. Both buttons span the same 65 by 25 pixels, so the frame doesn't change the button's size.
- **The frame is Windows' window-frame colour, 100 grey, not the dark shadow of 105.** Both appear on OK, and they
  quantise differently: the frame to (99,101,99), the shadow inside it to (107,105,107).

**Not measured:** the frame on a focused button in pixels (the section above saw it by eye), and a display above 100%.

## Enter and Escape in the library's controls: a RichTextBox and an SSTab keep Enter (2026-12-30, #9305, `/make`, native and p-code, SP6)

**The question.** With a Default and a Cancel button on the form, which of the library's controls hand Enter and Escape on to them, and which keep them?

**The probe:** a form with the control, a TextBox, `&OK` (`Default`), `Cancel` (`Cancel`), `&Go` and a Label `&Name` in front of the control in the tab order. Real keys from the program itself, 17 controls and nine keys, once with `KeyPreview` and once without, 306 in all, and 64 more on a RichTextBox and a TextBox in eight shapes. Native code and p-code gave the same.

| Key, in | VB6 |
|---|---|
| Enter in a ListView, TreeView, TabStrip, Slider, MSFlexGrid, MonthView, DTPicker, UpDown, ImageCombo, MaskEdBox, ListBox | **OK's Click.** No key event, neither the control's nor the form's |
| **Enter in a RichTextBox,** `MultiLine` True or without the line | **KeyDown 13, KeyPress 13, KeyUp 13, a new line, and no Click** |
| the same, `ReadOnly`, or `Locked` by code | the same three events, no new line, no Click |
| Enter in a RichTextBox with `MultiLine` False | KeyDown 13, **OK's Click**, KeyUp 13 |
| **Enter in an SSTab** | **KeyDown, KeyPress, KeyUp, and no Click** |
| Enter in a TextBox, also with `MultiLine` True, also locked | OK's Click, no key event |
| Escape in a RichTextBox and an SSTab | KeyDown 27, **Cancel's Click**, KeyUp 27. No KeyPress |
| Escape in all the others | Cancel's Click, no key event |
| Shift+Enter and Ctrl+Enter, everywhere | the control's own: KeyDown, KeyPress 13 and 10, KeyUp, no Click. A DTPicker raises no KeyPress. An UpDown has no key events, the form hears them with `KeyPreview` |

- **The obvious guess, that it's about several lines, is wrong.** (discriminating: a TextBox with `MultiLine` True gives Enter away, a RichTextBox with several lines doesn't, and one with a single line does.)
- **With `KeyPreview`** the form hears an SSTab's Enter, each event twice, and not a RichTextBox's.
- **Enter in a TreeView also opens or closes the selected node,** besides clicking OK.

**Alt and a letter:**

| Pressed in | VB6 |
|---|---|
| a ListView, TreeView, TabStrip, Slider, MonthView, DTPicker, TextBox, ListBox, CommandButton | the button's Click, and it has the focus. The control hears nothing of the letter |
| an SSTab, RichTextBox, MSFlexGrid, MaskEdBox | **the control's KeyDown with the letter and `Shift` 4,** then the button's Click |

A Label's letter gives the focus to the control behind it in the tab order, every one of them. That control then hears the letter's KeyUp.

**HexIDE** on main at `9d754067d` clicks OK for Enter in a RichTextBox and an SSTab, and raises none of their events for Enter and Escape. A TreeView's node stays as it is, and Alt with a letter raises no KeyDown in the four (#9305).
