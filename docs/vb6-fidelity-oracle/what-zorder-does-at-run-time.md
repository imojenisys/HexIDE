## What ZOrder does at run time (2026-10-23, #1503, p-code, IDE, release build)

**The question.** Where `ZOrder` moves a control, and whether it can move one across the windowless plane that "How a
running form stacks its controls" measured.

**The probe.** F5 in VB6's IDE, so this is p-code, on a form whose pairs overlap, each written first-named first.
`Form_Load` made the calls below, and a screenshot of the running form gave the result. A lone PictureBox then took
the out-of-range positions under `On Error Resume Next`, and `Err.Number` after each went to a file.

| Pair, in file order | Call | Result |
|---|---|---|
| LabelA (red), CmdA | `LabelA.ZOrder 0` | CmdA still over LabelA |
| PicR (red), PicB (blue) | `PicB.ZOrder` | blue over red |
| PicG (green), PicY (yellow) | `PicG.ZOrder 1` | yellow over green |
| PicC (cyan), Frame1 holding PicIn (magenta) | `Frame1.ZOrder 0` | Frame1 and PicIn over cyan |
| LabelE (yellow), ShapeE (green) | `ShapeE.ZOrder 0` | green over yellow |
| LineF (blue), LabelF (yellow) | `LineF.ZOrder 1` | the Label over the Line |
| PicK (orange), LabelK (yellow) | `PicK.ZOrder 1` | orange still over the Label |
| CmdArr(0) "Zero", CmdArr(1) "One" | `CmdArr(1).ZOrder 0` | One over Zero |

| Position | Err.Number |
|---|---|
| 2, -1 | 5 |
| 0.6, "1", -0.5, Empty | 0 |
| 1.5 | 5 |
| "x" | 13 |
| 32768 | 6 |
| Null | 13 |

**What it shows:**
- **`ZOrder` stays within its plane.** `ZOrder 0` (or no argument) puts a control over every control of its plane in
  its container, and `ZOrder 1` under them. A Label brought to the front stays under a windowed control, and a
  windowed control sent to the back stays over a Label.
- **A container takes its contents with it, and an array element moves alone.**
- **The position is an Integer, 0 or 1.** A half goes to the even number: 1.5 is 2, so 5, and -0.5 is 0.
  32768 overflows (6), and a string that is no number is 13. **Null is 13**, where `CInt(Null)` is 94.

**In HexIDE (#1503):** all of the above. A z-index change alone did not redraw the container: the control brought
forward stayed under the other in the next frame. So a restack now invalidates the container.

**Not measured:**
- ~~`ZOrder` on a form.~~ Measured on 2026-12-31, [below](#a-forms-zorder-2026-12-31-9378-make-native-and-p-code-sp6).
- `ZOrder` on a Timer.
- `ZOrder` with two arguments.
- `ZOrder` on a control of a form that is loaded but not shown. `Form_Load` runs before the form is shown, and the
  calls there took effect.
- Native code.

## ZOrder in a loaded element's own Resize (2026-12-22, #7641, `/make`, native and p-code, SP6)

**Asked because** HexIDE's `Load` of a control-array element runs the element's Initialize, ReadProperties and Resize,
and only then places it under every control of its plane. So a `ZOrder` the element makes in its own Resize is undone.
Reviews of PR #7628 asked whether VB6 does the same.

**The probe.** za, VB6 SP6 `/make`, native code and p-code, each EXE run on the Win10 guest's console at 96 dpi.
- **The UserControls.** Two project UserControls, UserControl1 windowed and UserControl2 windowless, each hold a Label
  whose Click logs the element. Each one's Resize logs itself. When a flag set around `Load` is on, element 1's Resize
  calls `Extender.ZOrder 0`.
- **The click.** After `Load uc1(1)` and `uc1(1).Visible = True`, the EXE clicks 5 by 3 pixels inside the template's
  top-left corner, where the element overlaps it, with `SetCursorPos` and `mouse_event`. The form was in the foreground
  each time.

| Form | Saved | During `Load` | The click went to |
|---|---|---|---|
| FormP | windowed uc1(0) | uc1(1)'s Resize ran and called `ZOrder 0`, err 0 | **uc1(0)** |
| FormQ | LabelF (a form Label), then windowless uc1(0) | the same | **uc1(1)** |
| FormR | as FormQ | Resize ran, no `ZOrder` | **LabelF** |
| FormS | CommandButton `Command1(0)` | none; then `Command1(1).ZOrder 0` from code after `Load` | Command1(1) |

**Native and p-code logged the same lines,** apart from window handles.

**What it shows:**
- **A loaded element's Resize runs during `Load`,** and a `ZOrder` there raises no error.
- **A windowed element's `ZOrder 0` in its own Resize doesn't stand.** It still ends under its template, as an element
  loaded without one does.
- **A windowless element's does stand.** Without it, the element went under LabelF, which was saved before its template.
  With it, the element came above LabelF and took the click.
- **`ZOrder 0` from code after `Load` stands,** as the section above measured for other controls.

Why the two planes differ is not measured. A reading that fits: VB6 places a new window at the bottom after its first
Resize, and places a windowless element before it.

**HexIDE.** Main's `ControlArrayGroup.Load` places the element after its events
(`IDE/HexIDE.Runtime/BuiltinControls/ControlArrayGroup.cs:177`, `:198`). So it matches VB6 for a windowed element, and
undoes a windowless element's `ZOrder` that VB6 keeps.

## An OLE container between a Label and a CommandButton (2026-12-23, #7943, the IDE and F5, SP6)

**The question.** Is the OLE container drawn with the controls that have a window, above every Label, or with the ones that don't?
(hexide-docs, sitting 9, for hexide-frm. `Label1`, `OLE1` and `Command1`, each overlapping the next, saved in three orders, opened in the
designer, saved again and run.)

| In the file | On top, of the Label and the OLE container |
|---|---|
| `Label1`, `OLE1`, `Command1` | `Label1` |
| `OLE1`, `Label1`, `Command1` | `OLE1` |
| `Command1`, `Label1`, `OLE1` | `Label1` |

- **It stacks with the windowless controls:** between it and a Label, the first in the file is on top. `Command1` was above both every time.
- **VB6's save writes `Command1` first,** and keeps the other two as they were. The designer and the running form agreed.

The obvious guess from its window was that it stacks with the CommandButton.

## A form's `ZOrder` (2026-12-31, #9378, `/make`, native and p-code, SP6)

**The question.** `ZOrder` moves a control within its plane, as above. What does it do to a form: does the form come to the front, does it become the active one, and does it get its events?

**The probe:** 51 cases with up to four forms, and with an MDI form and three children. Before and after each call the program wrote down the order of its windows as Windows had them, the window in front, `Screen.ActiveForm`, whose text box had the focus, and every `Activate`, `Deactivate`, `GotFocus` and `LostFocus`. Native and p-code gave the same.

**`ZOrder` and `ZOrder 0` bring the form to the front and make it the active one,** as `SetFocus` does. The events come after the statement has returned, at the next `DoEvents`: the old form's text box `LostFocus`, its `Deactivate`, the new one's `Activate`, its text box `GotFocus`. The others keep their order. On the form that is in front already nothing happens.

**`ZOrder 1` sends it behind the program's other forms.** If it was the active one, the next in the order becomes active, with the same events. If not, nobody is told.

| Position | |
|---|---|
| `"0"`, 0.4 | 0 |
| 2, -1, True | error 5 |
| "a", Null | error 13 |
| two arguments, late-bound | error 450 |
| `v = o.ZOrder(0)` | error 438 |

| The form is | `ZOrder` |
|---|---|
| **not loaded** | loads it, `Form_Load` runs, and it stays hidden. Nothing is activated |
| loaded or hidden | takes its new place in the order and stays hidden, without an event. `Show` or `Visible = True` afterwards brings it to the front, also after `ZOrder 1` |
| minimised | first in the order and active, `Activate` comes, and it stays minimised |
| maximised | as any other |
| disabled | to the front, but another form stays the active one. No event |
| shown with an owner, `FB.Show , FA` | the owned form stays before its owner: `FA.ZOrder` changes nothing while FB is there, and `FB.ZOrder 1` sends both behind the third |

**With a modal form open,** the call was made from a Windows timer. There was no error, the modal form stayed the active one, and there was no event. `ZOrder` on another form did put that form before the modal one on the screen when it was the last in the order. `ZOrder 1` on the modal form changed nothing.

**An MDI child** does the same among the children: 0 makes it the active child, 1 sends it behind them, and a minimised one stays minimised. With a form of the program before the MDI form, a child's `ZOrder` brings the MDI form to the front as well: `MDIForm_Activate`, the old child's `Deactivate`, the new one's `Activate`. The MDI form itself does what any form does.

**Not measured:** another program's window in front; what VB6's IDE does.
