## The control a shown form focuses (2026-10-28, #2436)

**The question.** When a form is shown, which of its controls gets the focus, and when, against `Form_Load` and
`Form_Activate`? HexIDE gives none of them the focus (#2436).

**The probe.** Eight projects, built native and p-code, run in the guest's console session. In most, Form1 holds Text1
(TabIndex 0), Text2 (1) and Command1 (2). Each logs `Form_Load`, `Form_Activate` and every control's `GotFocus`. A
Timer then reads `Screen.ActiveControl` and `Me.ActiveControl` and unloads the form. Native and p-code logged the same
lines in every case.

| Case | Logged |
|---|---|
| Form1 the startup form | `Form_Load`, `Form_Activate`, `Text1_GotFocus`; ActiveControl Text1 |
| Text1 `Enabled = False` | `Form_Load`, `Form_Activate`, **`Text2_GotFocus`**; Text2 |
| Text1 `Visible = False` | the same: Text2 |
| Text1 `TabStop = False` | the same: Text2 |
| A Label at TabIndex 0, Text1 at 1, Text2 at 2 | `Text1_GotFocus`; Text1 |
| `Text2.SetFocus` in `Form_Load` | **5**, "Invalid procedure call or argument", then `Form_Activate`, `Text1_GotFocus`; Text1 |
| `Me.Show` then `Text2.SetFocus` in `Form_Load` | `Form_Activate`, `Text1_GotFocus`, `Text2_GotFocus`; Text2. **Not inside `Form_Load`, as this page said until 2026-12-23,** from this probe, which didn't log where Load ended: [they come once it has ended](a-forms-resize-activate-and-deactivate.md#a-form-shown-or-hidden-inside-its-own-load-2026-12-23-8066-make-native-and-p-code-sp6) (#8066) |
| Sub Main: `Form1.Show vbModal` | `Form_Load`, `Form_Activate`, `Text1_GotFocus`; Text1; then the line after the Show |

`Me.ActiveControl` read the same as `Screen.ActiveControl` in every case.

So:
- **The first control in tab order that can take the focus gets it:** enabled, visible, with TabStop True, and not a
  Label.
- **Its `GotFocus` comes after `Form_Activate`,** for a modal form too.
- **`SetFocus` before the form is visible is error 5.** After `Me.Show` in the same `Form_Load` it works at once, and the events, the first
  control's `GotFocus` included, come once Load has ended (#8066).

### Containers, and a form without a tab stop (2026-12-28, `/make`, native and p-code, SP6)

**The probe.** 60 forms with one to several controls each, random in kind, `TabIndex`, `Enabled`, `Visible` and `TabStop`, some inside a Frame or a PictureBox, 20 of the forms MDI children. Shown one after the other on the VM's desktop, two `DoEvents`, then `ActiveControl`. Native and p-code gave the same, and **one rule gives all 60 answers:**

1. The controls in the order of `TabIndex` over the whole form, **those inside a Frame or a PictureBox among them.** A Frame and a Label never count, a PictureBox does.
2. Without those that are disabled or hidden, or whose container is.
3. The first with `TabStop` True.
4. **If none has `TabStop` True, the first of them all the same.** Four forms showed it, with a PictureBox and with a ListBox as the first.
5. `ActiveControl` is Nothing only where step 2 leaves nothing: nine forms.

In seven forms the control was inside a Frame, in one inside a PictureBox.

## The first control in a Frame, and a form without a tab stop (2026-12-28, #9159, `/make`, native, SP6)

**The question.** Do the controls in a Frame or a PictureBox count for the first focus, and who gets it if no control has TabStop True?

**The probes.**
- **60 forms made at random,** 20 of them MDI children: TextBoxes, CheckBoxes, CommandButtons, OptionButtons, ListBoxes and Labels, on the form and in Frames and PictureBoxes, some disabled, hidden or with
  TabStop False. A module shows each and writes down its ActiveControl. The rows are in `IDE/HexIDE.Runtime.Integration.Tests/TestData/FirstFocus/forms.txt`.
- **21 forms made for the purpose** (sw76), with real keys on Windows 10: X, Tab, Y, Tab, Z, and a log of every event. The rows are in `keys.txt` beside it.

| The form, by TabIndex | Has the focus first | Tab goes on to |
|---|---|---|
| Frame, Text1 in it, Text2 | Text1 | Text2, then Text1 |
| the same with the Frame disabled, hidden, or disabled in `Form_Load` | Text2 | nowhere: Text2 hears KeyDown 9 and KeyPress 9 |
| only the disabled Frame with Text1 | the form, with its GotFocus | the form hears 9 |
| Text1 in Picture1, Picture1, Text2 | Text1 | Picture1, then Text2 |
| Picture1 disabled with Text1 in it, Text2 | Text2 | nowhere |
| Text1 and Text2, both TabStop False | **Text1** | nowhere: Text1 hears 9 |
| the same with Text1 disabled | Text2 | nowhere |
| Text1 TabStop False, Text2, Text3 | Text2 | Text3, then Text2 |
| Option1 and Option2 in a Frame, Text3 | Option1, GotFocus and then Click: it's selected | Text3, then Option1 |
| the same with Option2 selected | Option2, no Click | Text3, then Option2 |
| Option1 and Option2, both TabStop False | Option1, GotFocus and Click | nowhere |
| Text1, Text2, and `Text2.TabIndex = 0` in `Form_Load` | Text2 | Text1 |

**`SetFocus` from another text box** (sw80): 5, and nothing moves, to Picture1 hidden or disabled, and to a text box in a Frame or a PictureBox that is. 0, and it has the focus, where the box is shown and
enabled.

**So:**
- **The order is the whole form's.** What's in a Frame or a PictureBox counts by its own TabIndex, before the box itself if that comes later. A Frame never gets the focus, a PictureBox does.
- **What's disabled or hidden doesn't count, nor what's in something that is.**
- **If no control has TabStop True, the first that can have the focus gets it all the same.** This overturns "with TabStop True" above, which only holds while there is one.

**In HexIDE (#9159)** all 81 do as VB6 does. Before, what was in a Frame or a PictureBox never came first, 12 of the 60 forms had another control or none, and Tab went into a hidden Frame.
