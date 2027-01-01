## A click with real input: where Click and DblClick fall (2026-10-22, #1364)

*Mouse events* above measured with synthetic messages, which raised no Click for a windowless Label, an Image, a
PictureBox or the form. So where Click falls for those, and whether the form raises one at all, needed real input.

Two `/make` probes, each built native and p-code, all four builds agreeing line for line. Each ran in the guest's
interactive console session and was driven with real input, `SetCursorPos` and `mouse_event`, so Windows did its own
hit-testing, capture and double-click detection.
- The double-click time was 500 ms, and the rectangle 4 by 4 pixels.
- A press lasted 40 to 50 ms, the two clicks of a double click were 80 ms apart, and sequences 800 ms apart.

The first probe is a twips form holding Command1. The second adds a windowless Label, an Image with no picture, a
PictureBox, a TextBox and a ListBox with three items. Every handler appends its name and arguments to a file.

**The form**, pressed on its own area, over no control, unless the row says otherwise:

| Input | VB6 |
|---|---|
| left click | MouseDown `1`, MouseUp `1`, **Click** |
| right click, and middle click | the same with Button `2`, and `4`: **Click** both times |
| left double click | MouseDown, MouseUp, Click, **DblClick**, MouseUp |
| right double click | the same, with Button `2` |
| triple click | as the double click, then MouseDown, MouseUp, Click |
| press, move 50 pixels across the form, release | MouseDown, MouseUp at the release point, Click |
| press, release outside the window | MouseDown, MouseUp at X `7800`, past the client's 6000; no Click |
| press, release over Command1 | MouseDown, MouseUp in the form's coordinates (`600 360`); no Click, and nothing on Command1 |
| press, release over the windowless Label1 | MouseDown, MouseUp in the form's coordinates (`600 1050`); no Click, and nothing on Label1 |
| press on Command1, release on the form | Command1 MouseDown and MouseUp; no Click anywhere, and nothing on the form |

**The controls:**

| Input | VB6 |
|---|---|
| click on Label1, on Image1, on Picture1, on Text1 | MouseDown, MouseUp, Click |
| click on List1's first item | MouseDown, **Click**, MouseUp |
| double click on Label1, on Image1, on Picture1, on Text1 | MouseDown, MouseUp, Click, DblClick, MouseUp |
| double click on List1 | MouseDown, Click, MouseUp, DblClick, MouseUp |
| press on Label1, release on the form | Label1 MouseDown, MouseUp from Label1's corner (`4380 900`); no Click on either |
| press on Picture1, release on the form | Picture1 MouseDown, MouseUp; no Click on either |

What these show:
- **A form raises Click on the release, after MouseUp, for every button.** A CommandButton raises it for the left
  button alone (*Mouse events*), so the form does not follow it.
- **A click has to start and end on one object's own area.** MouseUp goes to the object the press was on, in its
  coordinates, wherever the release is. Click comes only when the release is over that object again: over a control
  on it, windowless or not, or outside the window, there is none. A move within the object does not matter.
- **In a double click, Click comes with the first release and DblClick with the second press.** That press raises no
  MouseDown, and its release no Click. A third press starts a new click.
- **A ListBox raises Click before MouseUp,** as a CommandButton and a CheckBox do. A TextBox, a PictureBox, a Label, an
  Image and the form raise it after.
- **This answers the question *Mouse events* left open.** Synthetic messages raised no Click on a windowless Label, an
  Image, a PictureBox or the form because VB6 raises their Click from real input, and from where the cursor is, not
  from the message.

**And the controls with no DblClick, or a different one** (2026-10-22, #1031). Two more probes the same way, both
built native and p-code, all four builds agreeing line for line. The third holds Command1, an empty Frame1, Option1 and
Check1. The fourth holds Option1 and Option2, neither selected when the form loads.

| Input | VB6 |
|---|---|
| click on Frame1, inside it | MouseDown, MouseUp, Click |
| double click on Frame1 | MouseDown, MouseUp, Click, DblClick, MouseUp |
| double click on Command1 | MouseDown, Click, MouseUp, then the same again: two clicks, no DblClick |
| double click on Check1 | MouseDown, Click, MouseUp, twice; `Value` 1, then 0, then 1 |
| click on Option1, not selected | MouseDown, **Click** (`Value` True), MouseUp |
| double click on Option1, not selected | MouseDown, Click, MouseUp, **MouseDown, DblClick**, MouseUp |
| double click on Option1, already selected | MouseDown, MouseUp, MouseDown, DblClick, MouseUp: no Click |

What these add:
- **A CommandButton and a CheckBox have no DblClick,** and a double click on either is two whole clicks, as VB6.OLB's
  event lists say.
- **A Frame double-clicks as a Label does.**
- **An OptionButton's second press raises MouseDown, then DblClick.** Every other control with a DblClick raises it in
  place of that MouseDown.
- **An OptionButton raises Click only when it becomes selected,** before MouseUp, as a CheckBox does. A click on one
  already selected raises none.

**And a press released somewhere else** (2026-10-22, #1373). One more probe the same way, native and p-code agreeing
line for line, holding a windowless Label1, an Image1 with no picture, a TextBox Text1, a Frame1, a PictureBox Picture1
and a ListBox List1 with three items. Each was clicked, then pressed and released on the form's empty area:

| Input | VB6 |
|---|---|
| click on Label1, Image1, Text1, Frame1, Picture1 | MouseDown, MouseUp, Click |
| press on Label1, Image1, Frame1 or Picture1, release on the form | MouseDown, MouseUp from the control's origin (Label1 `5580 2430`); **no Click** |
| press on Text1, release on the form | MouseDown, MouseUp (`5550 1080`), **Click** |
| press on List1's first item, release on the form | MouseDown, **Click**, MouseUp (`2070 2400`) |
| press on Label1, move onto the form, back onto Label1, release | MouseDown, MouseUp, Click |
| press on Text1, move onto the form, back onto Text1, release | MouseDown, MouseUp, Click |
| press on Label1, release on Text1 | Label1 MouseDown, Label1 MouseUp (`480 1470`); no Click, and nothing on Text1 |

What these add:
- **A Label, an Image, a Frame and a PictureBox raise Click only for a release over them**, whether or not the pointer
  left them on the way, as the form does.
- **A TextBox and a ListBox raise Click wherever the release lands.** The obvious guess, that a TextBox checks as a
  Label does, was wrong. Both are controls that keep the pointer for a drag of their own, a text selection or a
  list selection, which may be why, but that is a guess.
- **MouseUp always goes to the pressed control,** in its own coordinates.

### HexIDE

Before #1364, nothing raised the form's own Click.

Since #1364, the form raises Click on the release, after MouseUp, for the left, right and middle buttons.
- **Where:** only when the press was on the form's own area and the release is over it again. The release is
  hit-tested where it is, since the pointer stays captured by the form. So a release over a control, or outside the
  client, gives the form its MouseUp and no Click.
- **Double click:** the press's click count leaves out the Click VB6 does not raise on a double click's second release.
  A third click is a new Click.
- **Pinned** in `MouseEventTests`, with real headless pointer input, from the form's rows above.

Since #1031, DblClick is raised on a double click's second press, by the press's click count, on the form and on each
control VB6 gives one: a Label, an Image, a PictureBox, a TextBox, a Frame, a ListBox and an OptionButton.
- **In place of that press's MouseDown,** and its release raises no Click. An OptionButton raises MouseDown, then
  DblClick, as measured.
- **A CommandButton and a CheckBox** raise none, so a double click on either stays two clicks.
- **The code window** offers DblClick wherever it is declared.
- **Pinned** in `MouseEventTests`: the form with a third click after, a Label, a TextBox, a Frame, an OptionButton, a
  CommandButton, and a control array's Index.

What it still does not do:
- **A ComboBox and a FileListBox** have a DblClick in VB6, and HexIDE has neither control's events yet.
- **A press on a Label, an Image, a PictureBox or a TextBox** raises that control's Click wherever the release lands.
  Only a CommandButton, through Avalonia's own Button, checks (#1373). Since #1373, a Label, an Image, a Frame and a
  PictureBox raise it only for a release over them: `AttachClick` with `ClickRelease.OverTheControl` hit-tests the
  release through the window, since the pressed control has the pointer. A TextBox keeps `Anywhere`, as measured, and
  so does a ListBox (*A ListBox's Click* below). Pinned in `MouseEventTests`, one case per row of *And a press released
  somewhere else*.
- **A ListBox raises Click after MouseUp** (#1374). Since #1374 it raises it before: *A ListBox's Click* below.

### An Image's Click across its whole rectangle, and inside a Frame (2026-10-27, #861)

**The probe.** A twips form holding:
- Image1, with no picture, at Left 300, Top 300, 1500 x 900;
- a windowless Label1;
- Frame1, holding Image2, also with no picture.

The program moved the cursor with `SetCursorPos` and pressed with `mouse_event`, 900 ms between sequences, in the
guest's console session at 15 twips a pixel. Every handler logged its name and arguments. Built native and p-code, and
the two logged the same lines.

| Pressed | VB6 |
|---|---|
| Image1's centre | Image1 MouseDown `1 750 450`, MouseUp, **Click** |
| one pixel in from Image1's far corner | Image1 MouseDown `1 1485 885`, MouseUp, **Click** |
| one pixel past Image1's right edge | the form's MouseDown `1 1815 750`, MouseUp, Click |
| Label1's centre | Label1 MouseDown `1 750 300`, MouseUp, Click |
| Image2's centre, inside Frame1 | Image2 MouseDown `1 600 450`, MouseUp, **Click**, and nothing on Frame1 |
| Frame1, away from Image2 | Frame1 MouseDown `1 1995 1200`, MouseUp, Click |
| a double click on Image1's centre | MouseDown, MouseUp, Click, DblClick, MouseUp |

So an Image with no picture takes Click, as it takes the mouse events, across its whole rectangle and no further. A Click
in an Image inside a Frame goes to the Image alone. X and Y are in the control's own coordinates. The order is the one
`mouse-events.md` and the rows above measured for the Image.

### MouseMove around a click (2026-10-27, #2412)

**The question.** None of the probes above logged MouseMove. Does a real click raise one on arrival? Does one come after
the release, or between the two clicks of a double click? Does any of this differ by control?

**The probe.** A twips form holding Command1, a windowless Label1 and Image1 with no picture. Every one of the four,
the form included, has a handler for each mouse event, logging its arguments. The program parks the cursor off the
form, moves it with `SetCursorPos`, waits 400 ms, and presses with `mouse_event`: 40 ms down, 40 ms up, then 900 ms
before the next step. Run in the guest's console session, built native and p-code, and the two logged the same lines.

| Step | VB6 |
|---|---|
| The cursor arrives on Command1 from off the form | Command1 MouseMove `0 750 300`, once |
| A click on Command1, the cursor at rest | MouseDown `1`, Click, MouseUp `1`, **MouseMove `0`**: all at the same point |
| A second click there, still at rest | the same four, **no MouseMove before the MouseDown** |
| A double click on Command1, at rest | the four, twice: a CommandButton has no DblClick |
| `SetCursorPos` to the point the cursor is already at | **MouseMove `0`**, once, though nothing moved |
| One pixel to the right | MouseMove `0 765 300` |
| The cursor arrives on the form | Form MouseMove `0 3600 2400` |
| A click on the form, at rest | MouseDown, MouseUp, Click, **MouseMove `0`** |
| A double click on the form, at rest | MouseDown, MouseUp, Click, MouseMove `0`, DblClick, MouseUp: no MouseMove after the second release |
| Press on the form, three steps of 10 pixels, release | MouseDown, MouseMove `1` at each step, MouseUp at the last point, Click, MouseMove `0` |
| Label1 and Image1: arrival, a click, a double click | as the form: one MouseMove on arrival, MouseMove `0` after Click, none after a double click's second release |
| Press on Command1, the cursor to the form, release | Command1 MouseDown, Command1 MouseMove `1 3300 2100` in Command1's coordinates, Command1 MouseUp there, no Click; then **Form MouseMove `0`** |

**What it says.**
- **A MouseMove comes once on arrival**, with Button 0. It does not come again for a press with the cursor at rest.
- **Every single click ends with a MouseMove**, Button 0, at the release point: after MouseUp on a CommandButton, and
  after Click elsewhere. That fits Windows sending one when the press's capture is released. A double click's second
  release is not followed by one.
- **So does a right and a middle click** (2026-12-23, #7936, a probe of its own, native and p-code alike): on the form's own area, a PictureBox and a Label, MouseDown, MouseUp, Click, MouseMove
  `0`. In their double clicks it comes after the first Click too, and none after the second release. The right double click row in the first table has none because that probe didn't log MouseMove.
- **The control that took the press owns the moves until the release,** and the next move goes to whatever is under the
  cursor.
- **`SetCursorPos` raises a MouseMove even when the cursor does not move.**
- When the program moved its own form under a resting cursor at start-up, the form and Command1 each logged a
  MouseMove before the first step. That depends on where the cursor happened to be, so no row is drawn from it.

### A right and a middle click on a control (2026-11-20, #4965, SP6)

**The question.** The rows above measured the right and the middle button on the form only. Does a control raise Click
for them too? A program that turns something on a right-button MouseUp and acts on Click gets both from one right
click if it does.

**The probe:**
- **The software:** VB6 SP6 (6.00.9782), in the Win10 oracle guest. Built with `/make`, native code and p-code, run in
  the guest's console session.
- **The form:** an opaque Label `lblCell(0)`, element 0 of a control array; a transparent Label `LblClear`; an Image
  with no picture; a PictureBox; a Frame; and the form's own area.
- **The input:** real, from the program itself. A Timer moved the cursor with `SetCursorPos`, then pressed and released
  with `mouse_event`, with `DoEvents` between. Each handler wrote its name and `Button` to a file.
- **The builds:** both logged the same lines.

| Input | VB6 |
|---|---|
| right click on `lblCell(0)` | MouseDown `2`, MouseUp `2`, **Click** |
| left click on `lblCell(0)` | MouseDown `1`, MouseUp `1`, Click |
| middle click on `lblCell(0)` | MouseDown `4`, MouseUp `4`, **Click** |
| right click on the transparent `LblClear` | MouseDown `2`, MouseUp `2`, **Click** |
| right click on Image1, on Picture1, on Frame1 | MouseDown `2`, MouseUp `2`, **Click**, on each |
| right click on the form | MouseDown `2`, MouseUp `2`, **Click**, as in the first table |

**What it says.** A Label, an Image, a PictureBox and a Frame raise Click for every button, as the form does. A
CommandButton, by contrast, raises it for the left button alone (*Mouse events*). A TextBox, a ListBox, a CheckBox and
an OptionButton weren't tried with the right or middle button.

**What it means for a program.** Click carries no Button argument. So a program that turns a piece on a right-button
MouseUp and places it on Click does both on one right click: MouseUp comes first, so it places the piece already
turned. The Naval Battle demo's board does this: on HexIDE, a right click on a cell turned the ship and placed it. The
demo wasn't run in VB6.

**HexIDE** raises Click on release for any button on these controls: `AttachClick` has no button filter. A right click
on a Label was seen raising Click, live, on 2026-11-20.

## Three buttons, letting go elsewhere and clicking twice, on 20 controls (2026-12-30, `/make`, native and p-code, SP6)

**The question.** The rows above are of VB6's own controls. What does a click raise on the library's: in what order, with which button does it take the focus, and what if the button is let go somewhere else?

**The probe:** VB6 SP6 (6.00.9782) in the Windows 10 guest, on its console. Twenty forms, one for each control (the twentieth, an UpDown, raised nothing: see the end), with a TextBox `Text1` that has the focus. A second process moved the mouse with `SetCursorPos` and pressed with `mouse_event`, so nothing the program does holds the mouse up. Each handler wrote its name, and after each action came the control's value and the active control. 22 actions on each control, some 430 in all. Native code and p-code gave the same.

**A left click, with the focus on Text1.** First comes `Text1_Validate`, on every control here, also one that can't take the focus.

| Control | then |
|---|---|
| TextBox, PictureBox, TabStrip on the chosen tab, DTPicker | MouseDown, LostFocus, GotFocus, MouseUp, Click |
| CommandButton; ListBox | MouseDown, LostFocus, GotFocus, **Click, MouseUp** |
| ListView | MouseDown, **ItemClick**, LostFocus, GotFocus, MouseUp, Click |
| TreeView | MouseDown, LostFocus, GotFocus, **NodeClick**, MouseUp, Click |
| SSTab, on another tab | MouseDown, **Click**, LostFocus, GotFocus, MouseUp |
| TabStrip, on another tab | MouseDown, **BeforeClick**, LostFocus, GotFocus, MouseUp, Click |
| MSFlexGrid | **LeaveCell, EnterCell, RowColChange,** MouseDown, LostFocus, GotFocus, SelChange, MouseUp, Click |
| Slider, on the channel | MouseDown, Scroll, LostFocus, GotFocus, MouseUp, Click, Change |
| MonthView | MouseDown, LostFocus, GotFocus, MouseUp, Click, SelChange, DateClick |
| RichTextBox | MouseDown, LostFocus, GotFocus, MouseUp, Click, SelChange |
| MaskEdBox, ImageCombo | LostFocus, GotFocus. They have no MouseDown, MouseUp or Click |
| Toolbar, on a button | MouseDown, MouseUp, Click, ButtonClick |
| StatusBar, on a panel | MouseDown, PanelClick, MouseUp, Click |
| ProgressBar | MouseDown, MouseUp, Click |

**Who takes the focus:**

| Button | Takes it | Doesn't |
|---|---|---|
| left | all the others above | Toolbar, StatusBar, ProgressBar, **and an SSTab clicked on its page** |
| right | TextBox, PictureBox, ListView, TreeView, MaskEdBox, RichTextBox (after its Click) | CommandButton, ListBox, TabStrip, SSTab, Slider, MSFlexGrid, MonthView, DTPicker, ImageCombo |
| middle | PictureBox, ListView, TreeView, TabStrip, Slider, RichTextBox | TextBox, CommandButton, ListBox, SSTab, MSFlexGrid, MonthView, DTPicker, MaskEdBox, ImageCombo |

- **The right button chooses** a ListView's item (ItemClick) and a TreeView's node (NodeClick), and nothing in a ListBox, a TabStrip, a grid or a MonthView. The middle one chooses nothing anywhere.
- **Click comes for all three buttons** in a PictureBox, ListView, TreeView, TabStrip, Slider, MSFlexGrid, MonthView, DTPicker, RichTextBox, Toolbar, StatusBar and ProgressBar. A CommandButton and a ListBox raise it for the left one only. A TextBox raises it for the left one and the middle one; for the right one it opens its menu, and what comes after that wasn't logged.

**The button goes down on the first item and up somewhere else:**

| Control | up on the form | up on another item |
|---|---|---|
| Toolbar | MouseUp, **no Click and no ButtonClick** | MouseUp, Click, **no ButtonClick** |
| TabStrip, MSFlexGrid, Slider, PictureBox, CommandButton, StatusBar, ProgressBar | MouseUp, no Click | MouseUp, Click. In the grid the cells between are selected |
| ListView | **the form's MouseUp**, no Click | MouseUp, Click. The first item stays chosen |
| TreeView | **the form's MouseUp**, no NodeClick, and nothing is chosen | **NodeClick of the node it's let go on.** No MouseUp, no Click |
| SSTab; DTPicker | the form's MouseUp | |
| MonthView | MouseUp. The date stays | MouseUp, Click, **DateClick of the day it's let go on** |
| ListBox | Click, MouseUp, and the last item in sight is chosen | Click, MouseUp, the item it's let go on |
| TextBox, RichTextBox | MouseUp, **Click** | |

**Off the item and back on it** is a click in the Toolbar, ListView, TabStrip, MSFlexGrid, MonthView and ListBox. A TreeView raises NodeClick alone, without MouseUp and Click. (discriminating: with the row before it, a Toolbar goes by where the button is let go, not by whether the mouse left.)

**A TreeView's NodeClick comes when the button is let go,** not when it goes down. Both buttons alike:

| | VB6 |
|---|---|
| pressed on a node and held | MouseDown, LostFocus, GotFocus, and nothing more |
| let go, moved by 0 or 2 pixels | NodeClick, MouseUp, Click |
| moved by 6 pixels, let go on the same node | NodeClick alone |
| let go on another node | NodeClick of that one alone |
| let go on the tree's empty part | nothing |

A ListView's ItemClick, a TabStrip's BeforeClick and a grid's LeaveCell, EnterCell and RowColChange come at the press. A MonthView's date, a ListBox's Click and a Toolbar's ButtonClick wait for the release.

**Two clicks:**

| Where | VB6 |
|---|---|
| TextBox, ListBox, PictureBox, ListView, MSFlexGrid, RichTextBox, SSTab, StatusBar, on an item | the events of one click, DblClick, MouseUp. **The second press raises no MouseDown** |
| CommandButton, Slider, ProgressBar, which have no DblClick | two whole clicks, each with its MouseDown |
| TabStrip | MouseDown, MouseUp, Click, **MouseUp, Click** |
| DTPicker | MouseDown, MouseUp, Click, DblClick, and no MouseUp |
| a Toolbar's button | MouseDown, MouseUp, Click, ButtonClick, **ButtonClick**. No DblClick |
| beside a Toolbar's buttons | MouseDown, MouseUp, Click, DblClick, MouseUp |
| a ListBox, below its items; an item, with the right button | MouseDown, MouseUp, MouseUp. **No DblClick** |
| a TreeView's or ListView's empty part | MouseDown, MouseUp, Click, **DblClick**, MouseUp |
| a TreeView's node with children | NodeClick, MouseUp, Click, **Expand**, DblClick, MouseUp |
| the same, without children | no Expand |
| a MonthView's day | Click, SelChange, DateClick, DblClick, **DateDblClick**, MouseUp, SelChange, DateClick |

- **A third click** at once is a new single one, with its MouseDown.
- **A MonthView's SelChange comes only where the date changes,** or with the second of two clicks. A click on the day it shows gives DateClick alone.

**Both buttons,** right pressed and let go while the left is down: each has its MouseDown, MouseUp and Click where the control raises them for that button. A ListView raises no MouseDown for the second.

**Not measured:** an UpDown, which heard nothing here, most likely because its form lacked the lines VB6 saves ([its page](in-box-controls-the-updown.md#events-with-real-input) has its clicks); a TextBox's right click after its menu; the order with a `Validate` that keeps the focus.

### Five programs that live by GotFocus and LostFocus (2026-12-30, #8035)

Real keys, native code and p-code alike. Each form has a TextBox with the focus, then the control, then another TextBox.

| Program | VB6 |
|---|---|
| a TextBox over a grid's cell: Enter calls `Grid.SetFocus`, and `Grid_GotFocus` writes the text into the cell and hides the TextBox | the cell has the new text, the TextBox is gone |
| `GotFocus` and `LostFocus` of a ListView turn something on and off, two Tabs | on, then off |
| `RichTextBox_GotFocus` selects all, `LostFocus` keeps the text | what's typed takes the old text's place, and is kept |
| `GotFocus` and `LostFocus` of a Slider | both |
| `MaskEdBox_GotFocus` selects all, `LostFocus` checks the text | checked |

**Editing a label isn't a change of the focus.** A form with a TextBox `T1`, a ListView and a TreeView, real keys, native and p-code:

| Step | ListView | TreeView |
|---|---|---|
| `StartLabelEdit`, with the focus on it | BeforeLabelEdit | BeforeLabelEdit |
| a letter; Enter | nothing; AfterLabelEdit | the same |
| `StartLabelEdit`; Escape | BeforeLabelEdit; nothing | the same |
| `T1.SetFocus` while the label is edited | **AfterLabelEdit, LostFocus, `T1_GotFocus`** | the same |
| `StartLabelEdit` while `T1` has the focus | nothing at all | BeforeLabelEdit. After Enter `T1_LostFocus` and its GotFocus, and no AfterLabelEdit |

**HexIDE** on main at `9d754067d`:
- a ListView, Slider, MSFlexGrid and RichTextBox raise neither GotFocus nor LostFocus, so the first four programs do nothing (#8035). A MaskEdBox gets them with #1098;
- a Toolbar, TabStrip, ListView, TreeView, MSFlexGrid and MonthView count a click that was let go elsewhere (#9302);
- double clicks on an empty part, and Expand of a node without children (#9303);
- a right click gives a TabStrip and an SSTab the focus, a middle one an SSTab. A right or middle one doesn't give it to a PictureBox and a RichTextBox, a middle one not to a TreeView, TabStrip and Slider (#7982);
- a TabStrip and a MonthView raise nothing for the middle button;
- the rest is as in VB6, in the same order, but that a TreeView's NodeClick comes before the focus moves, and an MSFlexGrid's rows as well.

## A control or its Frame, disabled or hidden while the button is down (2027-01-01, #9157, `/make`, native and p-code, SP6)

**The question.** A `MouseDown` handler that disables its control keeps the `Click` away. And if it disables the Frame the control stands in, or switches it back on at once?

**The probe:** VB6 SP6 (6.00.9782) in the Windows 10 guest, on its console. Ten controls in a Frame, 80 left clicks with `mouse_event`, 120 ms between down and up, the focus on another TextBox before each. Both builds logged the same lines. What came after `MouseDown`, without the focus events:

| `MouseDown` does | ListBox, FileListBox | TextBox | PictureBox | CommandButton, CheckBox, OptionButton | Label, Image |
|---|---|---|---|---|---|
| nothing | Click, MouseUp | MouseUp, Click | MouseUp, Click | Click, MouseUp | MouseUp, Click |
| `Enabled = False` for itself | **the Frame's MouseUp** | **the Frame's MouseUp** | **the Frame's MouseUp** | **the Frame's MouseUp** | **MouseUp** |
| the same, and True again | **MouseUp** | **MouseUp** | **MouseUp** | **MouseUp** | MouseUp, Click |
| the Frame's `Enabled = False` | Click, the form's MouseUp | MouseUp, Click | **MouseUp** | **the form's MouseUp** | **the form's MouseUp** |
| the same, and True again | Click, MouseUp | MouseUp, Click | MouseUp, Click | **MouseUp** | **MouseUp** |
| the form's False and True again | Click, MouseUp | MouseUp, Click | MouseUp, Click | Click, MouseUp | MouseUp, Click |
| `Visible` False and True again | Click, MouseUp | MouseUp, Click | MouseUp, Click | **MouseUp** | MouseUp, Click |
| the Frame's `Visible` False and True again | Click, MouseUp | MouseUp, Click | MouseUp, Click | **MouseUp** | MouseUp, Click |

- **Off and on again isn't the same as never off:** for a control with a window of its own the `Click` is gone. A Label and an Image, which the form draws, keep theirs.
- **A ListBox and a FileListBox raise `Click` although their Frame is disabled,** and a TextBox as well. The other controls don't.
- **With a real mouse the `MouseUp` of a disabled control goes to what it stands in,** the Frame, or the form if it's the Frame that's off. A Label and an Image, disabled themselves, keep it. (#9157 has the control's own `MouseUp`, from posted messages, which go to the window they're sent to.)
- **A CheckBox and an OptionButton change with their `Click`:** without it the value stays as it was. A ListBox has chosen its item in every row.
- Hiding and showing takes the `Click` from the three buttons only.

**Not measured:** the right button.
