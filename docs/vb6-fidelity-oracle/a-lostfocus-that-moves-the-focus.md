## A LostFocus that moves the focus: by Tab, by a click and by code (2026-12-27, #9092, `/make`, SP6, real keys and clicks)

**The question.** `Text1_LostFocus` checks what was typed and gives the focus back with `Text1.SetFocus`. Which events come, in which order, does the control that was clicked still have its Click, and does the
check hold when Tab is pressed again and again?

**The probe.** A form with Text1, a control B behind it and Text3. Every handler logs its name and `ActiveControl`. B is a TextBox, CommandButton, CheckBox, OptionButton, ListBox, Dropdown List or PictureBox in turn.
Real Tabs and clicks on Windows 10. Native code; the 34 programs with a click as p-code too, all alike.

### The order

Text1's LostFocus calls `Text1.SetFocus`. In brackets what `ActiveControl` is:

| | Events |
|---|---|
| Tab | Text1 LostFocus (B); B GotFocus (Text1); B LostFocus (Text1); Text1 GotFocus (Text1) |
| a click on B | B MouseDown (B); Text1 LostFocus (B); B GotFocus (Text1); B LostFocus (Text1); Text1 GotFocus (Text1); B MouseUp (Text1) |
| `B.SetFocus` in Text1's KeyDown or KeyPress | the same four as with Tab |

- **Every event of the move comes before any that the check causes.** B has its GotFocus though it has lost the focus again by then.
- **`Text3.SetFocus` in the check:** the same, and Text3 is the one that has the focus at the end.
- **With `MsgBox "…": Text1.SetFocus`** B has its GotFocus while the box is open, with `ActiveControl` B. A click has no MouseUp then, and Text1 gets the KeyUp of the Enter that closed the box.
- **An OptionButton** has its Click behind its GotFocus, by Tab as well: it's selected though the focus goes back.

### Does the click still count?

| B | Click, with `SetFocus` in Text1's LostFocus | with a `MsgBox` before it |
|---|---|---|
| CommandButton, also with `CausesValidation = False` or `Cancel = True` | **no** | no |
| CheckBox | no | no |
| OptionButton | no | yes |
| ListBox | yes, between B's GotFocus and its LostFocus | yes |
| TextBox, PictureBox | yes, after MouseUp | no |

A button loses the focus while it's held down, and then it has no Click.

### Does the check hold?

`If Not IsNumeric(Text1.Text) Then Text1.SetFocus`, a letter in Text1, and ten Tabs, or seven with a `MsgBox` in the check, each followed by Enter. **Text1 has the focus after each of them, and LostFocus runs once for each Tab.** The same with
a ComboBox of any Style as B, with Enter that calls `B.SetFocus`, with a click, and with `Cancel = True` in Text1's Validate.

### What else the LostFocus may do to B

By Tab, by Shift+Tab and by a click, B being the element 1 of a control array that was loaded at run time:

| In Text1's LostFocus | What follows |
|---|---|
| `Unload B` | **B has no GotFocus.** The next control in the tab order has the focus and its GotFocus |
| `B.Enabled = False` or `B.Visible = False` | B GotFocus, B LostFocus, and then the GotFocus of the next control |
| `Unload B: Text3.SetFocus` | the next control's GotFocus and LostFocus, and then Text3's GotFocus |

### An open list, and the focus goes on

A ComboBox of Style 0 and 2, its list opened with F4, and `CB_GETDROPPEDSTATE` in each handler:

| | Open during the handler | Afterwards |
|---|---|---|
| Down, and `Text3.SetFocus` in its Click | yes | **closed** |
| `Text3.SetFocus` in a Timer, 300 ms after the Click | yes | **closed** |
| `Text3.SetFocus` in DropDown | not asked | **closed** |
| Down, and nothing in its Click | yes | open |

### Forms shown by a key or a click

`Form2.Show`, `Form2.Show vbModal` and `Form2.Show: Me.Hide`, called from KeyDown, KeyPress, a list's or a ComboBox's Click by an arrow, and a button's Click: **Form2's Load, the old control's LostFocus, Form1's Deactivate, Form2's Activate,
and the GotFocus in Form2**, in each of them. An arrow in a ComboBox's open list is no exception.

- **A letter whose KeyDown shows a form** still goes into the box it was pressed in, with its KeyPress and Change, before that box's LostFocus. With a modal form too. The KeyUp is the new form's.
- **A button's MouseUp** comes before its LostFocus if its Click shows a form, and after the modal form has closed if that form is modal.
- **By an access key:** a CommandButton's and a CheckBox's Click comes first, and then Text1's LostFocus, the button's GotFocus and LostFocus, Form1's Deactivate and so on. An OptionButton's Click comes behind its GotFocus. A Label's letter
  raises no Click, and the control behind it can show the form in its GotFocus.
- **A form without a control that can have the focus** hears the key itself, and its letter: `Form_KeyDown`, Form2's Load, `Form_KeyPress`, `Form_LostFocus`, Form1's Deactivate, Form2's Activate. With `Text1.Enabled = True: Text1.SetFocus` in
  `Form_KeyDown` the letter is still the form's, and `Form_LostFocus` and Text1's GotFocus follow. Text1 stays empty.

### Between two MDI children (2026-12-28, native code)

Form1 with Text1 and Text3, and Form2 with Text9, both MDI children. Real keys and clicks:

| | Events |
|---|---|
| a click on Text9 | Text1 LostFocus; Form1 Deactivate; Form2 Activate; Text9 GotFocus |
| the same, and Text1's LostFocus calls `Text1.SetFocus` or `Me.SetFocus` | these four, then Text9 LostFocus; Form2 Deactivate; Form1 Activate; Text1 GotFocus. The letter typed next goes into Text1 |
| the same with `Text3.SetFocus` | these eight, then Text1 LostFocus and Text3 GotFocus |
| `Form2.Show` in Text1's KeyDown | Form2's Load, the letter's KeyPress and Change in Text1, and the four. The KeyUp is Text9's |
| `Text3.SetFocus` in Text1's KeyDown | KeyPress and Change in Text1, Text1 LostFocus, Text3 GotFocus |
| a modal form shown in Text1's KeyDown | KeyPress and Change in Text1, Text1 LostFocus, the modal form's Activate and GotFocus. **Form1 has no Deactivate, and no Activate afterwards.** Text1's GotFocus comes behind the statement after the Show |
| Ctrl+Tab | Text1 KeyDown 17, and the four. Tab's KeyDown isn't heard. The two KeyUps are Text9's |

- **A check in the LostFocus holds for a click on another child, each time.**
- **With a `MsgBox` in front of the `SetFocus`** the same eight, and the KeyUp of the Enter that closed the box is Text1's.
- **`ActiveControl` of Form1 reads Text1 throughout** where only the child changes, since each form has its own.

### A Validate with a MsgBox in it, and then a LostFocus that gives the focus back

Text1's Validate shows a box, closed with Enter, and its LostFocus calls `Text1.SetFocus`. By Tab, by the next control's access key and by a click:

- **Without `Cancel`** the events are the ones above, as if there had been no box. A CommandButton's access key raises its Click first. An OptionButton has a Click by Tab and by its letter, and none by a click.
- **With `Cancel = True`** nothing follows the Validate. Neither control has a focus event, and Text1 keeps the focus.

### Option buttons

`Option1_LostFocus` after an arrow reads `Option2.Value` as **True** and its own as False. After a click on Option2 it still reads its own as True.

### In HexIDE

`FocusFrameTests` pins the order, the ten Tabs and the unloaded element, and `KeysThatMoveOnTests` the forms shown by a key, from the logs themselves. **Every move of the focus waits for its events until it's through,** whether a key, a press, a tap or a
screen reader has begun it, unless a handler did (#9096). A tap and a screen reader weren't tried in VB6. HexIDE differs in these:

- **The KeyUp of the Enter that closes a `MsgBox`** doesn't come.
- **B's GotFocus waits for the box to close,** as a handler's own events do. So it reads Text1 as `ActiveControl`, and an OptionButton's Click does too.
- **A ListBox's Click** comes behind the focus events that the check causes.
- **An OptionButton that's clicked, with a box in Text1's Validate,** has its Click.
- **A KeyDown that sends the focus on, and a LostFocus that brings it back:** the KeyUp is raised by the control that had the focus as the key was let go, the second one. In VB6 it's the first one's.
- **Ctrl+Tab** doesn't go to the next MDI child (#9113). The control hears both keys.
