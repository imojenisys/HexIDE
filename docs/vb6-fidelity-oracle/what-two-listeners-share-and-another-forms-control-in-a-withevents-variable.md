## An argument two listeners share, and a control of another form in a `WithEvents` variable (2026-12-25, #8018, `/make`, native and p-code, SP6)

**The questions.** Two listeners hear one event, and the first sets its object argument to Nothing. What does the second get? And which controls can be `Set`, from outside, into another form's `Public WithEvents` variable? PR #8537 left both open.

**The probe.** VB6 SP6 (6.00.9782), `/make` as native code and as p-code, each EXE run unelevated on a Windows 10 guest's console on
2026-12-25 (hexide-vb6), en-GB, one project for each row. Native and p-code logged the same lines.

**The argument.** Each handler logs what it got, and then changes it:

| The event's argument | The first listener | The second gets |
|---|---|---|
| `ByVal o As K1` | gets the object, `Set o = Nothing` | **the object,** still alive |
| `o As K1`, ByRef | gets the object, `Set o = Nothing` | **Nothing.** The object went as the first let it go, and the raiser's own variable was Nothing afterwards |
| `ByVal n As Integer`, raised with 1 | gets 1, `n = n + 1` | 1 |

- **Each listener has a ByVal argument of its own, and they share a ByRef one** with each other and with the raiser.

**A control of `Form2` or `Form1` into `Form3`'s variable:**

| Statement | VB6 |
|---|---|
| `Set Form3.t = Form2.Text1`, `t As TextBox` | works; `Form3` hears `t_Change` |
| the same through an `Object` | works |
| `Set Form3.lv = Form2.L1`, `lv As MSComctlLib.ListView` | works |
| `Set Form3.t = Form2.C1`, a CommandButton; the same through an `Object` | 13 |
| `Set Form3.u = Form2.Text1`, `u As U1`, a project UserControl | 13 |
| `Set Form3.u = Form1.x`, `x` a `U1`, **with `Form1` loaded** | works; `Form1`'s `x_Ping` runs first, and then `Form3`'s `u_Ping` |
| the same with `Form1` **not loaded** | **13,** and `Form1` still isn't loaded |

- **The class decides,** and a wrong one is 13.
- **A UserControl on a form that isn't loaded can't be put in a variable of its class.** `Dim y As U1: Set y = Form1.x` is 13 as well, with no `WithEvents`. `Set o = Form1.x` into an `Object` works and `TypeName(o)` is `U1`, and then `Set Form3.u = o` is 13.
  Whether `Form3` is loaded doesn't matter. (discriminating: the last two rows; rules out the kind of variable)
- **A TextBox and a ListView don't need the form loaded first:** `Form2` hadn't been named before in those rows.
- **With `Form1` loaded, each of 20 spellings worked:** from the form itself, a module or `Form3`; through `Me`, `Controls("x")`, an `Object`, `.Object` and a Function returning `Me`; and by a Property Set or a Sub's argument, ByVal and ByRef.
- **`y Is x` is False after `Set y = x`.** `x` is the control with what the form adds to it, and `y` the control's own object.

**Not measured:** an element of a UserControl array; the IDE; a form of its own class as the receiver.

### Three handlers of one control's event (2026-12-30, #8338, #8405)

The form has handlers of its own, and a class with `Private WithEvents` variables for a TextBox, PictureBox, CommandButton, Timer, MonthView, TabStrip, TreeView and RichTextBox has two instances, A set first and B after it. Real keys and mouse, 56 steps, native and p-code alike. The order is always form, B, A.

| What the handlers do | The form | B | A | And then |
|---|---|---|---|---|
| TextBox `KeyDown`, `KeyUp`: each adds 1 to `KeyCode` and `Shift` | 65, 0 | 66, 1 | 67, 2 | |
| only B adds | 65, 0 | 65, 0 | 66, 1 | |
| the form sets `KeyCode = 0` | 65 | 0 | 0 | |
| `KeyPress`: each adds 1 to `KeyAscii` | 97 | 98 | 99 | |
| `KeyPress`: the form sets 0 | 97 | 0 | 0 | nothing is typed, no `Change` |
| RichTextBox `KeyDown`: each adds 1 | 65, 0 | 66, 1 | 67, 2 | `KeyPress` 100: the key counts as D |
| PictureBox `MouseDown`, `MouseMove`, `MouseUp`: each adds 1 to `Button` and `Shift` and 15 to `X` and `Y` | 1, 0 at 8,8 | 2, 1 at 9,9 | 3, 2 at 10,10 | |
| `Validate`: the form sets `Cancel = True` | False | True | True | the focus stays; `ValidateControls` is error 380 |
| only B, or only A | False | False | True, or False | the same |
| the form sets True, B or A sets it back to False | False | True | False, or True | the focus moves on; `ValidateControls` gives no error |
| MonthView `SelChange`, a day clicked: the same six ways | | | as above | the selection goes back where `Cancel` ends as True. `DateClick` comes to all three either way |
| TabStrip `BeforeClick` by `Set SelectedItem =`: each adds 1 | 0 | 1 | 2 | tab 2 is chosen and `Click` comes, whatever `Cancel` ends as |
| TreeView `AfterLabelEdit`: each adds its name to `NewString` | x | xform | xformB | the node is called xformBA |

- **All three always hear the event,** also after one has cancelled or set 0. **Each gets what the one before left, and the last value counts.**
- **`MonthView.Value =` raises no `SelChange`.**

**While one of them is busy** for 300 ms in a loop with `DoEvents`, whichever of the three it is:

| Meanwhile | |
|---|---|
| a Timer of 50 ms | **no second tick, for none of them.** The rest of the three run when the busy one is done, and the next tick comes after that |
| another press of the button | `Click` runs for all three, inside the busy handler's `DoEvents`. Then the rest of the first `Click` |
| two more moves of the mouse, 60 ms apart | each comes to all three, inside the busy handler's `DoEvents`. Then the rest of the first move, with the place it had |

So a tick, a click or a move is one event for all its handlers: a later one runs whole, or not at all.

### The form unloaded meanwhile, menus, a UserControl, an ImageCombo, more keys, and a modal form (2026-12-30, #8338)

A form K1 with its own handlers; two instances of a class, **A set first, then B**, each with `WithEvents` variables for K1's controls; and a form K2 whose variable for the same button was set last. K3 is a third form. Real keys and clicks, 73 rows, native and p-code alike.

**1. `Unload` in one of the button's `Click` handlers.** Every listener still hears that `Click`: the form, K2, B, A, whichever of the four unloads K1, by a real click and by `Value = True`. The same with `Unload` and `Load` after each other. The form loaded again and shown, all four hear the next click: the variables hold on.

**2. Menus.** A class's `As Menu` variable hears `Click`, in the order form, B, A.

| | |
|---|---|
| Alt+F, Escape | `mnuFile_Click` |
| Alt+F, O | `mnuFile_Click`, then `mnuOpen_Click` |
| **Ctrl+O, the item's shortcut** | **`mnuFile_Click` too,** then `mnuOpen_Click` |
| `PopupMenu mnuFile`, Escape | `mnuFile_Click` |
| Alt+F, X, one of the three unloads the form | the others still hear it |

**3. A project's UserControl that raises an event of its own: the form, then A, then B.** So the listeners come **in the order they were set**, the other way round than for a control's event. K2 set last comes last. With B set anew and then A it's B, A, and the button's click in that same program goes A, B. An argument `n As Long` that each raises by 1: 1, 2, 3, and 4 is back in the control. **A class has no `GotFocus` or `LostFocus` of it:** a `Sub u_GotFocus` compiles and is never called. The form's `x_GotFocus` is.

After `Unload` and `Load` of the form (8 rows more) **the classes hear nothing of `Ping` any more, only the form does,** though a variable that held the control before is still the same object. Their variables for the button, the menu and a grid go on hearing, also after two reloads. Set anew in A only, A hears `Ping` again, and for the button A comes first of the classes.

**4. An ImageCombo** in a class raises `Change` for `Text =`, `Set SelectedItem =` and a typed letter, `Click` for Down, and `Dropdown` for F4.

**5. Keys on an MSFlexGrid, a Slider, a TreeView, a MonthView and an ImageCombo:** as on a TextBox. The next listener gets `KeyCode`, `Shift` and `KeyAscii` as the one before left them, in `KeyDown`, `KeyPress` and `KeyUp`. With 0 left by the form the others are still called, with 0.

**6. `K2.Show vbModal` in the button's `Click`.** K2's owner is **the form whose control raised the event, K1,** whoever shows it, the form or either class. That's the rule of `several-forms-load-show-hide-modal-and-when-the-run-ends.md` for a form's own code.

| | Owner | In front afterwards |
|---|---|---|
| A real click on K1's button | K1 | K1. The button hears `GotFocus` again |
| **`K1.Command1.Value = True` with K3 in front** | **K1** | **K3** |
| `K2.Show vbModal, K3` | K3 | the form that was in front before, K1 |
| Shown by a module outside any event, K3 in front | K3 | K3 |

K1 and K3 are both disabled as long as K2 is open. The next listener is called only when K2 has closed.

### An event that a handler causes: who hears it is settled when it's raised (2026-12-31, #8338, `/make`, native and p-code, SP6)

**The question.** A handler of `KeyPress` does `List1.SetFocus`. A later handler of the same `KeyPress` sets a class's variable once more, `Set lst = Form1.List1`, to the control it held already. Does the class hear this `List1_GotFocus`?

**The answer: yes, and before the others.** `LostFocus` and `GotFocus` come when every handler of the `KeyPress` has run. Whoever listens then is called: the form first, then the classes, the variable set last first.

**The probe:** 296 rows, native and p-code alike. The form and two classes, A set first and then B, listen to a TextBox, a button and a ListBox. One of the three moves the focus to the ListBox, one of the three sets the ListBox variable of A or of B: to the same control, to Nothing, to Nothing and back, or to another ListBox. That in `KeyPress` and `KeyDown` by a real key, in the `Click` that `Command1.Value = True` raises, in the TextBox's `LostFocus`, in `GotFocus` itself, and in plain code behind `SetFocus`.

| The variable is set | Who hears `List1_GotFocus` |
|---|---|
| not at all | form, B, A |
| **A's, to the same control again** (or to Nothing and back), in `KeyPress`, `KeyDown`, `Click` or `LostFocus`, before or after `SetFocus`, by any of the three | **form, A, B** |
| B's, to the same control again | form, B, A |
| A's, to Nothing or to another ListBox | form, B |
| A's, which held nothing until then, to the ListBox | form, A, B |
| A's, in the line behind `SetFocus`, outside any event | form, A, B |

**While `GotFocus` is being called it's different: then a variable that's set before its turn misses it,** also when it gets the same control again.

| Set in `List1_GotFocus` | Who hears it |
|---|---|
| A's, by the form or by B: the same, Nothing, Nothing and back, another | form, B |
| B's, by the form | form, A |
| B's, by B or by A, whose turn comes after B's | form, B, A |
| A's, by A | form, B, A |
| A's, which held nothing until then, by the form or by B | form, B |

- (discriminating: A set to the same control again in `KeyPress` is called, and set again in `GotFocus` isn't; rules out "the list is made at `SetFocus`" and "a variable set again always misses the event")

## A UserControl of the project that listens to a control, inside it and on the form (2027-01-01, #9325, `/make`, native and p-code, SP6)

**The question.** A UserControl has `WithEvents` variables of its own, on a TextBox inside it and on one of the form. In which order do the handlers run, what does it hear in `UserControl_Terminate`, and does listening keep it alive?

**The probe:** VB6 SP6 (6.00.9782), native and p-code alike, four programs that differ only in where the UserControl sets its two inner variables. `U` stands in a control array on the form. `T` listens to the TextBox inside it, `FT` to the form's. A class and the form listen as well.

| What happens | What runs, in order |
|---|---|
| the inner TextBox changes, from inside or from the form | `Text1_Change`, `T_Change` |
| the same, after a class was set to it | `Text1_Change`, the class's, `T_Change` |
| the form's TextBox changes | the form's `TF_Change`, then `FT_Change` |
| the same, after the form's own `WithEvents` was set to it | `TF_Change`, the form's listener, `FT_Change` |
| two of the array listen to it | the one set last, then the other; setting the other again brings it to the front |

- **The control's own handler first, then the listeners, the newest `Set` first,** wherever they live. A CommandButton's `Click` does the same.
- **In `UserControl_Terminate` everything is heard still:** a change to the inner TextBox there runs `Text1_Change` and `T_Change`, and one to the form's runs every listener, the ending one's too.

**What `Unload U(1)` does:**

| `Set T = Text1` was | `UserControl_Terminate` |
|---|---|
| in `UserControl_Initialize`, or never | runs |
| in `UserControl_ReadProperties`, or later in a Sub | **doesn't run, and the unloaded control still hears the form's TextBox** |
| the same, and set to Nothing before the `Unload` | runs |

- **So a UserControl that listens to its own control keeps itself alive, unless it began in `Initialize`.** Measured, no rule known for why `Initialize` is different.

**Not measured:** the designer, where a UserControl's code runs too, and a UserControl in an OCX.
