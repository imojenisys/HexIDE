## Key events: KeyDown, KeyPress and KeyUp (2026-10-27, #2325)

**The question.** In what order do a form and its controls raise KeyDown, KeyPress and KeyUp? What do KeyPreview, a
handler's change to KeyCode or KeyAscii, and a Default or Cancel button do to them?

**The probe:**
- **The software:** VB6 SP6 (6.00.9782), on Windows 10, in the en-GB user locale.
- **The form:** Form1 holds Text1 (TabIndex 0), List1 (1) holding four items, Command1 (2, Default True) and Command2
  (3, Cancel True). Form2 holds no control.
- **The handlers:** every KeyDown, KeyPress and KeyUp is logged with KeyCode and Shift, or KeyAscii, along with Change,
  Click and GotFocus. Some handlers change their argument:

  | Handler | Change it makes |
  |---|---|
  | `Text1_KeyPress` | `a` to `b`, and `q` to 0 |
  | `Text1_KeyDown` | KeyCode 0 for W |
  | `Form_KeyDown` | KeyCode 0 for X |
  | `Form_KeyPress` | `z` to 0, and `e` to `E` |

- **Four modes, from the command line:**
  - A, as built;
  - B, with KeyPreview True;
  - D, with neither a Default nor a Cancel button;
  - C, showing the empty Form2.
- **The input:** a driver on the guest's console typed real keys with SendKeys, with Text1 focused at the start. The
  sequence was `k`, Shift+K, `a`, `q`, `w`, `x`, `z`, `e`, Backspace, Delete, Left, F2, Ctrl+A, Alt+X, Enter and Esc. It
  continued with Tab, to List1, then Down, `k`, Enter and Esc there. Then Tab, to Command1, then Space, `k`, Enter, Esc
  and Down there.
- **The builds:** native code and p-code logged the same lines in every mode. One p-code run of mode D lost SendKeys'
  Shift and typed `k` for Shift+K; a second run matched native.

### The order, with KeyPreview False

**A printable key:** KeyDown, KeyPress, then Change, then KeyUp, all on the focused control. `k` gave
`KeyDown 75`, `KeyPress 107`, `Change` with Text `"k"`, `KeyUp 75`.

**Shift, Ctrl and Alt each raise their own KeyDown and KeyUp around the key:**

| Keys | Events |
|---|---|
| Shift+K | KeyDown 16 Shift 1, KeyDown 75 Shift 1, **KeyPress 75** (`K`), Change, KeyUp 75 Shift 1, KeyUp 16 Shift 0 |
| Ctrl+A | KeyDown 17 Shift 2, KeyDown 65 Shift 2, **KeyPress 1**, KeyUp 65 Shift 2, KeyUp 17 |
| Alt+X | KeyDown 18 Shift 4, KeyDown 88 Shift 4, KeyUp 88 Shift 4, KeyUp 18. **No KeyPress** |

- **KeyCode is the key, whatever the case:** 75 for both `k` and `K`. KeyAscii is the character.
- **The modifier's own KeyUp reads Shift 0,** once it is up.

**Keys with no character have no KeyPress:**
- Delete gave KeyDown 46 and KeyUp 46, with no Change at the end of the text.
- Left gave 37 and F2 gave 113, each a KeyDown and a KeyUp.

**Backspace does have one:** KeyDown 8, **KeyPress 8**, Change, KeyUp 8.

### KeyAscii and KeyCode, changed by the control's own handler

- **`KeyAscii = 0` in KeyPress swallows the character.** `q` raised KeyDown, KeyPress and KeyUp, with no Change and no
  `q` typed.
- **Changing KeyAscii changes what is typed.** `a` set to 98 typed `b`.
- **`KeyCode = 0` in the control's own KeyDown does not stop a letter.** `w` still raised KeyPress and was typed. It does stop Delete, the arrows and the
  other keys that type nothing: [what KeyCode does to a key](#what-keycode-does-to-a-key-2026-12-26-9058-make-native-sp6-real-keys), which was measured later.

### KeyPreview True: the form first

**For every key, the form's event comes before the control's, one event at a time:** Form KeyDown, control KeyDown, Form
KeyPress, control KeyPress, then Change, Form KeyUp, control KeyUp. That held for Text1, List1 and Command1.

**What the form's handler does to the control:**
- **`KeyCode = 0` in `Form_KeyDown` stops the control's KeyDown, and for a letter only that.** For `x`, Text1 got no KeyDown, but it
  still got KeyPress and KeyUp, and `x` was typed. For Alt+X, Text1 got no KeyDown for the X.
- **`KeyAscii = 0` in `Form_KeyPress` stops the control's KeyPress and the character.** `z` was not typed, and Text1 still
  got KeyDown and KeyUp.
- **Changing KeyAscii in `Form_KeyPress` changes what the control sees and types.** `e` set to 69 reached Text1 as 69,
  and `E` was typed.

### Enter, Esc, Tab and arrows: the keys a form takes for itself

| Key | With a Default and a Cancel button (A, and B with KeyPreview) | With neither (D) |
|---|---|---|
| Enter, in Text1 or List1 | **Command1 Click, and no key event anywhere**, the form's included under KeyPreview | KeyDown 13, KeyPress 13, KeyUp 13 on the control. Text1 didn't change |
| Esc, in Text1 or List1 | **Command2 Click, and no key event anywhere** | KeyDown 27, KeyPress 27, KeyUp 27 on the control |
| Enter, on Command1 | Command1 Click, with no key event | **Command1 Click, with no key event**: a focused button takes Enter as a click |
| Esc, on Command1 | Command2 Click, with no key event | KeyDown 27, KeyPress 27, KeyUp 27 on Command1 |
| Tab | the next control's GotFocus. **No key event**, even under KeyPreview | the same |
| Down, on Command1 | **the focus moves to Command2**, with no key event | the same |

**On a CommandButton:**
- **Space raises KeyDown 32, KeyPress 32 and KeyUp 32, then Click, after the KeyUp.**
- A letter raises the three key events and no Click.

**In a ListBox:**
- Down raised KeyDown 40, then **Click with ListIndex 0**, then KeyUp.
- `k` raised KeyDown, KeyPress 107, then **Click with ListIndex 2**, the item starting with k, then KeyUp.

### A form with no controls

Form2, empty, raised its own events for every key:
- **Printable keys:** KeyDown, KeyPress, KeyUp, as for `k` and Shift+K.
- **Enter, Esc and Space:** KeyDown 13, KeyPress 13, KeyUp 13; then 27, 27, 27; then 32, 32, 32.
- **Left and F2:** KeyDown and KeyUp.
- **Ctrl+A:** KeyPress 1 between the KeyDowns and the KeyUps.
- **Alt+X:** no KeyPress.
- **Tab:** KeyDown 9 and KeyPress 9, and **no KeyUp**. **That resisted explanation.**

### CheckBox, OptionButton, ComboBox and a multi-line TextBox (2026-10-27)

**The probe:**
- **The form:** Check1, Combo1 (Style 0, a dropdown combo), Combo2 (Style 2, a dropdown list), Option1 and Option2,
  Text2 (MultiLine), then Command1 (Default) and Command2 (Cancel), in that tab order.
- **The lists:** each combo held `apple`, `banana` and `cherry`.
- **The focus:** a Timer moved it with SetFocus to the control the driver named, so no key was spent on getting there.
- **The modes:** A, as built; B, with KeyPreview True; D, with neither a Default nor a Cancel button.
- **The input:** SendKeys on the guest's console.
- **The builds:** native and p-code logged the same key events in every mode. One native run of mode D read the
  driver's focus file while it was still being written, and logged an empty name for it. The key events after it
  matched.

**Under KeyPreview, the form's event still comes first for every key,** one event at a time, as for Text1 and List1:
Form KeyDown, control KeyDown, Form KeyPress, control KeyPress, then Change or Click, Form KeyUp, control KeyUp. With
Alt+Down, each of the two keys went through that pairing in turn.

**The CheckBox and the OptionButton:**

| Key | CheckBox | OptionButton, already selected |
|---|---|---|
| Space | KeyDown 32, KeyPress 32, KeyUp 32, **then Click**, with Value 1 | KeyDown 32, KeyPress 32, KeyUp 32, **no Click** |
| `k` | KeyDown, KeyPress 107, KeyUp | the same |
| Enter, Esc, with a Default and a Cancel button | **Command1 Click; Command2 Click. No key event anywhere**, the form's included under KeyPreview | the same |
| Enter, Esc, with neither (D) | KeyDown, KeyPress and KeyUp, 13 and 27 | the same |
| Down | **the focus moved to Combo1, the next control,** and Combo1 raised **KeyUp 40**, with no KeyDown | **Option2 got the focus and was selected:** GotFocus, then Click. No key event on either |
| Up, from Option2 | | Option1: GotFocus, then Click |

- **SetFocus on an OptionButton that isn't selected selects it:** GotFocus, then Click with Value True.
- **The KeyUp after Down went to the control that took the focus** when that was a ComboBox. In the earlier probe, Down
  on Command1 moved the focus to Command2, and Command2 raised no KeyUp.

**The ComboBox, both styles:**

| Key | Style 0, dropdown combo | Style 2, dropdown list |
|---|---|---|
| a letter, list closed | KeyDown, KeyPress, **Change**, KeyUp. `k` typed | KeyDown, KeyPress, **Click**, KeyUp. `b` selected banana, ListIndex 1 |
| Down, list closed | KeyDown 40, **Click with ListIndex 0**, KeyUp. Text became `apple`, **with no Change** | KeyDown 40, Click with ListIndex 2, KeyUp |
| Alt+Down | KeyDown 18, KeyDown 40 Shift 4, **DropDown**, KeyUp 40 Shift 4, KeyUp 18 | the same |
| Down, list open | KeyDown, Click with the next item, KeyUp | the same. On the last item: KeyDown and KeyUp, no Click |
| **Enter, list open** | **KeyDown 13 and KeyPress 13, and no KeyUp.** The list closed. **Command1 wasn't clicked** | the same |
| **Esc, list open** | **KeyDown 27 and KeyPress 27, and no KeyUp.** **Command2 wasn't clicked** | the same |
| Enter, Esc, list closed | Command1 Click; Command2 Click. No key event | the same |
| F4, list closed; F4 again | KeyDown 115, DropDown, KeyUp 115; then KeyDown 115 and KeyUp 115 | |

- **With neither a Default nor a Cancel button (D), Enter and Esc in an open list did raise their KeyUp,** as did Enter
  and Esc with the list closed.
- The ComboBox has no CloseUp event, so closing the list raised nothing of its own.

**The multi-line TextBox:**

| Key | With a Default and a Cancel button | With neither (D) |
|---|---|---|
| **Enter** | **Command1 Click, and no key event. No line break** | KeyDown 13, KeyPress 13, Change with `a` vbCrLf, KeyUp 13 |
| **Ctrl+Enter** | KeyDown 17 Shift 2, KeyDown 13 Shift 2, **KeyPress 10**, Change with a line break added, KeyUp 13 Shift 2, KeyUp 17 | the same |
| Esc | Command2 Click | KeyDown 27, KeyPress 27, KeyUp 27 |
| Tab | **the focus moved to Command1.** No tab was typed | the same |

**This overturned a guess recorded here earlier,** that a multi-line TextBox takes Enter rather than the Default
button. **The Default button takes it,** and Ctrl+Enter is how a user types a line break, with KeyAscii 10.

**Can KeyAscii = 0 stop Enter reaching a Default button? No.** Whenever the Default button took Enter, in Text1, List1,
Check1, Option1, Text2, or a combo with its list closed, no KeyDown and no KeyPress was raised. That held on the control
and, under KeyPreview, on the form. There is no handler in which to set KeyCode or KeyAscii to 0. The same holds for Esc
and the Cancel button. **The only thing that kept Enter from the Default button was an open dropdown list,** which
took the key itself.

**Unmeasured:**
- a form with controls but none focusable;
- a ComboBox of Style 1, Simple, and arrows in a combo's edit part with the list closed and Text typed;
- the scroll bars and the PictureBox, since measured (2026-11-18, below);
- a UserControl's own key events;
- holding a key down for auto-repeat;
- the key events of a modal form shown from a key handler.

### An open list with one dialog button (2026-11-17, #4418)

**The question.** An open dropdown list keeps Enter and Esc from the Default and Cancel buttons. With both buttons on
the form it raised KeyDown and KeyPress and no KeyUp; with neither, the KeyUp as well (above). On a form with only one
of the two, which decides the KeyUp: that key's own holder, or any dialog button at all?

**The probe:**
- **The form:** Combo1 (Style 2, holding `apple`, `banana` and `cherry`, ListIndex 0), Command1 and Command2, in that
  tab order, with KeyPreview False.
- **The modes:** A, Command1 Default and Command2 Cancel; E, Default only; C, Cancel only; D, neither. Each was set at
  design time.
- **The input:** the program drove itself, on the guest's console. A Timer at 600 ms set the focus to Combo1, then
  sent `SendKeys "%{DOWN}"`, `"{ENTER}"`, `"%{DOWN}"` and `"{ESC}"`, one per tick. Before and after each of Enter and
  Esc it read the list's state with `SendMessage(Combo1.hWnd, CB_GETDROPPEDSTATE, 0, 0)`.
- **The builds:** native and p-code logged the same, line for line, in every mode.

| Mode | Enter, list open | Esc, list open |
|---|---|---|
| A: Default and Cancel | KeyDown 13, KeyPress 13, **no KeyUp** | KeyDown 27, KeyPress 27, **no KeyUp** |
| E: Default only | KeyDown 13, KeyPress 13, **no KeyUp** | KeyDown 27, KeyPress 27, **KeyUp 27** |
| C: Cancel only | KeyDown 13, KeyPress 13, **KeyUp 13** | KeyDown 27, KeyPress 27, **no KeyUp** |
| D: neither | KeyDown 13, KeyPress 13, KeyUp 13 | KeyDown 27, KeyPress 27, KeyUp 27 |

- **In every mode the list closed** after Enter and after Esc, ListIndex stayed 0, and **no button's Click was
  raised.** The earlier probe recorded the list closing only for Enter with both buttons.
- **The KeyUp goes missing exactly when the form has a holder for that key.** In E, Esc raised its KeyUp although the
  form had a Default button; in C, Enter raised its KeyUp although it had a Cancel button. So the key's own holder
  decides, not the presence of either button.
- Rows A and D repeat the earlier probe's, so the two probes agree where they overlap.

**Unmeasured:** a Style 0 combo with one button, a holder that is disabled or hidden, and KeyPreview True with one
button.

### The PictureBox and the scroll bars (2026-11-18, #2325)

**The question.** The sections above left the scroll bars and the PictureBox unmeasured. Do they raise KeyDown,
KeyPress and KeyUp? Where does a bar's Change fall among them? What do KeyPreview, a Default or Cancel button and a
handler's `KeyCode = 0` do?

**The probe:**
- **The form:** Picture1, a PictureBox (TabIndex 0), HScroll1 (1), VScroll1 (2) and Text1 (3). Each bar ran Min 0 to
  Max 100 with Value 50, SmallChange 1 and LargeChange 10. The form and every control logged each KeyDown, KeyPress and
  KeyUp, each control its GotFocus, and each bar its Change and Scroll.
- **The modes:**
  - A: KeyPreview False, with no Default or Cancel button.
  - B: KeyPreview True.
  - C: each bar's own KeyDown set `KeyCode = 0`, in one run for Right and Down, and in another for every KeyCode from
    33 to 40.
  - D: as A, with Command1 Default and Command2 Cancel after Text1.
  - E: as A, with Picture1's `TabStop = False`.
  - F: KeyPreview True, with `Form_KeyDown` setting `KeyCode = 0` for every key but Alt and F4.
  - R: as E, with both bars reversed: Min 100, Max 0, Value 50.
- **The input:** real keys on the guest's console, through Hyper-V's synthetic keyboard, into the running program. The
  sections above used SendKeys and SendInput. Each run ended with Alt+F4.
- **The builds:** p-code for every mode. Native code for A, and for C with every key zeroed, each logging the same
  lines as its p-code build.

**The PictureBox and both bars raise KeyDown, KeyPress and KeyUp,** with KeyPress only for a key that has a character:

| Key, on the focused control (mode A) | Logged |
|---|---|
| `a`, on each of the three | KeyDown 65, KeyPress 97, KeyUp 65 |
| Space, on each | KeyDown 32, KeyPress 32, KeyUp 32, and no Change on a bar |
| Enter, on each | KeyDown 13, KeyPress 13, KeyUp 13 |
| Esc, on each | KeyDown 27, KeyPress 27, KeyUp 27 |
| Right, on Picture1 | KeyDown 39, KeyUp 39, and the focus stayed |
| Tab, on each | nothing on the control, and the focus moved on |

**A bar's keys move it,** with the Change between the key's KeyDown and its KeyUp. No key raised Scroll.

| Key | From | To |
|---|---|---|
| Left, Up | 50 | 49: down by SmallChange |
| Right, Down | 50 | 51: up by SmallChange |
| PageUp | 100 | 90: down by LargeChange |
| PageDown | 51 | 61: up by LargeChange |
| Home | 49 | 0 |
| End | 0 | 100 |

Every row held on both bars. A horizontal bar takes Up and Down, and a vertical one Left and Right.

**A reversed bar (mode R), from 50:**

| Key | Value |
|---|---|
| Left, Up | 51 |
| Right, Down | 50 |
| Home | **0** |
| End | **100** |
| PageUp, at 100 | no Change |
| PageDown, from 100 | 90 |

- **The arrows and the page keys move toward Min or toward Max,** as on an ordinary bar: Left, Up and PageUp toward
  Min, the others toward Max.
- **Home and End don't.** Home set 0 and End 100 on the reversed bar as on the ordinary one: Max for Home and Min for
  End here. Both bars fit Home going to the lower of Min and Max, and End to the higher. Only ends of 0 and 100 were
  tried, so a rule that goes to 0 itself is not ruled out.
- **A key at the end of the range raised no Change:** PageUp at Min raised its KeyDown and KeyUp alone.

**`KeyCode = 0` in a bar's own KeyDown stops the move** (mode C). Left, Right, Up, Down, Home, End, PageUp and
PageDown, on both bars: KeyDown, then KeyUp, with no Change. The other controls do the same with such keys (below).

**KeyPreview (mode B): the form first,** as with the TextBox. For Right on HScroll1: Form KeyDown, HScroll1 KeyDown,
HScroll1 Change, Form KeyUp, HScroll1 KeyUp. For `a`, Form KeyPress came before the control's.

**`KeyCode = 0` in the form's KeyDown under KeyPreview (mode F)** stops the move too, and the control's KeyDown is not
raised. Right, PageDown and Home on HScroll1, and Down and End on VScroll1: Form KeyDown, Form KeyUp, the bar's KeyUp,
with no Change. For `a` and Space, KeyPress was still raised on the form, then on the bar.

**A Default and a Cancel button (mode D) take Enter and Esc first.** From Picture1, HScroll1 or VScroll1, Enter raised
Command1's Click and Esc Command2's, and the focused control raised no key event. Space still reached the control.

**`TabStop = False` on the PictureBox (mode E):** the focus started on HScroll1, and Tab from Text1 went to HScroll1,
past Picture1. A click on Picture1 gave it the focus, with GotFocus, and its key events then came as in mode A.

**Alt+F4, which the TextBox probe below did not run:** the focused control raised KeyDown 18 with Shift 4, then
KeyDown 115 with Shift 4, then the form unloaded, with no KeyUp for either. Under KeyPreview, the form's KeyDown came
first for each.

**A trap of this input path: Home's KeyUp read 255,** 14 times, on every control, Text1 included. The SendInput table
below gives Home 36 on the TextBox, and Home's KeyDown here read 36. So the 255 comes from the synthetic keyboard, not
from VB6. Don't read a KeyUp from Hyper-V's console keyboard without a SendInput row to check it against.

**Unmeasured:**
- holding a key down for auto-repeat;
- a bar's KeyCode changed to another key rather than to 0;
- a control inside the PictureBox;
- a bar with ends other than 0 and 100;
- Shift or Ctrl with a bar's moving keys;
- KeyPreview with the Default and Cancel buttons.

### The whole keyboard on a TextBox (2026-10-27)

**The probe.** A form holding Text1 (TabIndex 0) and Command1 (1), with no Default or Cancel button and KeyPreview
False. Both log every KeyDown and KeyUp with KeyCode and Shift, and every KeyPress with KeyAscii. The program presses
the keys itself with `SendInput` and `KEYEVENTF_SCANCODE`, so Windows maps each physical key through the guest's
keyboard layout, 00000809 (United Kingdom), as it maps a real one. The modifier goes down, then the key down and up,
then the modifier up. It ran in the guest's console session, 372 steps, and native and p-code logged the same lines.

**The order is the same for every key:** the modifier's KeyDown, the key's KeyDown, KeyPress if there is one, the key's
KeyUp, then the modifier's KeyUp. KeyCode is the same with every modifier. Shift is 1 with Shift, 2 with Ctrl and 4 with
Alt. KeyPress is "none" where a cell says so, or where there is no cell.

| Key | KeyCode | KeyAscii plain | Shift | Ctrl | Alt |
|---|---|---|---|---|---|
| A to Z | 65 to 90 | 97 to 122 | 65 to 90 | 1 to 26 | none |
| 1 to 9, 0 | 49 to 57, 48 | 49 to 57, 48 | 33 34 163 36 37 94 38 42 40 41 (`!"£$%^&*()`) | none | none |
| `-` and `=` | 189, 187 | 45, 61 | 95, 43 | none | none |
| `[` and `]` | 219, 221 | 91, 93 | 123, 125 | **27**, **29** | none |
| `;` | 186 | 59 | 58 | none | none |
| `'`, the UK key beside `;` | **192** | 39 | 64 (`@`) | none | none |
| `` ` `` | **223** | 96 | 172 (`¬`) | none | none |
| `#`, the UK key beside Enter | **222** | 35 | 126 (`~`) | 28 | none |
| `,` `.` `/` | 188, 190, 191 | 44, 46, 47 | 60, 62, 63 | none | none |
| `\`, the UK key beside left Shift | 220 | 92 | 124 | 28 | none |
| Space | 32 | 32 | 32 | 32 | not run: the window menu |
| Backspace | 8 | 8 | 8 | **127** | none |
| Enter | 13 | 13 | 13 | **10** | none |
| Esc | 27 | 27 | 27 | not run | not run |
| Insert, Delete, Home, End, PgUp, PgDn | 45, 46, 36, 35, 33, 34 | none | none | none | none |
| Left, Up, Right, Down | 37, 38, 39, 40 | none | none | none | none |
| F1 to F9, F11, F12 | 112 to 120, 122, 123 | none | none | none | none; Alt+F4 not run |

**The numeric keypad:**

| Key | NumLock on | NumLock on, with Shift | NumLock off, with or without Shift |
|---|---|---|---|
| 0 to 9 | KeyCode 96 to 105, KeyAscii 48 to 57 | the navigation key, with Shift **0**, no KeyPress | the navigation key, no KeyPress |
| `.` | 110, KeyAscii 46 | Delete, 46, Shift 0 | Delete, 46 |
| `+` `-` `*` `/` | 107, 109, 106, 111, KeyAscii 43, 45, 42, 47 | the same, Shift 1 | the same |
| Enter | 13, KeyAscii 13 | the same, Shift 1 | the same |

- **The navigation keys** for 0 to 9 are Insert 45, End 35, Down 40, PgDn 34, Left 37, **12** (Clear) for 5, Right 39,
  Home 36, Up 38 and PgUp 33.
- **With Shift held and NumLock on,** Windows releases Shift around the key and presses it again: KeyDown 16/1, KeyUp
  16/0, the key's KeyDown and KeyUp with Shift 0, KeyDown 16/1, then the real KeyUp 16/0.
- **NumLock itself** raises KeyDown and KeyUp 144.

**Tab, and the modifiers alone:**

| Input | VB6 |
|---|---|
| Tab, with Command1 next | **no key event at all**; the focus moves |
| Shift+Tab | Text1 KeyDown 16/1; the focus moves; then **Command1** KeyUp 16/0 |
| Ctrl+Tab | KeyDown 9/2, KeyUp 9/2, no KeyPress; the focus stays |
| left or right Shift | KeyDown 16/1, KeyUp 16/0: the right is 16 too |
| left or right Ctrl | KeyDown 17/2, KeyUp 17/0 |
| Alt, with each key above | KeyDown 18/4 before it, KeyUp 18/0 after it |
| Shift down, Ctrl down, Shift up, Ctrl up | KeyDown 16/1, KeyDown 17/3, KeyUp 16/2, KeyUp 17/0 |
| Ctrl, Alt and Shift down, then up in that order | KeyDown 17/2, 18/6, 16/7; KeyUp 17/5, 18/1, 16/0 |
| Shift down, A down, Shift up, A up | KeyDown 16/1, KeyDown 65/1, KeyPress 65, KeyUp 16/0, KeyUp 65/0 |

So Shift is the mask of the modifiers held after the event. A modifier's KeyDown includes its own bit, its KeyUp
leaves it out, and a key's KeyUp reports what is held when it is released.

**Not run.** Each of these enters the window's menu loop, opens a menu or leaves the form, and the probe's own code
cannot get past that:
- F10 with a modifier (alone it was run on 2026-12-27, see [the keys that were left](#the-keys-that-were-left-2026-12-27-9080-make-native-sp6-real-keys));
- Alt pressed and released alone;
- Alt+Space, Alt+F4, Alt+Tab, Alt+Esc, Ctrl+Esc and Shift+F10.

Ctrl+Alt and AltGr chords and Alt with the numeric keypad were not run either.

### A form whose controls can't take the focus (2026-12-18, #7352, `/make`, native and p-code, SP6)

**The question.** "A form with no controls", above, raised its own KeyDown, KeyPress and KeyUp. Does a form that
holds controls, none of which can take the focus, do the same?

**The probe.** VB6 SP6 `/make`, native code and p-code, run on the guest's console. **Native and p-code logged the
same lines in all seven projects.**
- **Form1, the case:**
  - kh0: no controls, as this harness's check against the section above.
  - kh1: Text1, saved with `Visible = False`.
  - kh2: th1's form (in-box-controls-the-toolbar.md, "Controls held by a bar"): a top Toolbar holding Combo1 and
    Text1. After Show, with the focus on Combo1, `Toolbar1.Visible = False`.
  - kh3: Label1 and Line1 only.
  - kh4: Text1 and Command1, both saved with `Enabled = False`.
  - kh5: Text1 only, focused at Show, then `Text1.Visible = False`.
  - kh6: Timer1 only, disabled.
- **The input:** `Sub Main` pressed `k`, Enter and F2 with `keybd_event`, each key down then up, and ran DoEvents
  for 300 ms after each. KeyPreview was set at run time: False for the first round, True for the second.
- **The reads:** after each key, `Screen.ActiveControl`, the window `GetFocus` returned, and whether
  `GetForegroundWindow` returned Form1.
- **The checks that the keys arrived:** Form1 was the foreground window throughout. In every project, Form2, holding
  Text1, was shown last, and its Text1 raised `k`'s events. Where Form1's control could take the focus again (kh1,
  kh2, kh4, kh5), it was shown or enabled and focused, and it raised `k`'s events. In kh5, Text1 raised them before
  it was hidden, too.

**The rows.** Form1 raised the same events in all seven projects, with KeyPreview False and True:

| Key | Form1's events |
|---|---|
| `k` | KeyDown 75 0, KeyPress 107, KeyUp 75 0 |
| Enter | KeyDown 13 0, KeyPress 13, KeyUp 13 0 |
| F2 | KeyDown 113 0, KeyUp 113 0 |

Each time, `Screen.ActiveControl` raised 91, and `GetFocus` returned Form1's own window.

**What the rows show:**
- **A form raises its own key events whenever no control has the focus,** whatever it holds: hidden controls,
  disabled ones, a Label and a Line, or a Timer. Hiding the control that had the focus (kh2, kh5) left the focus on
  the form.
- **KeyPreview True raised each event once,** not twice.
- **Showing the bar again in kh2 put the focus back on Combo1,** as th1 recorded. `GetFocus` returned Combo1's edit
  box. Combo1 raised `k`'s events then, and the form raised none.

**Not measured:** Tab, Esc and arrows on such a form; a form holding only a Frame, an Image or a Shape; a modal form;
an MDI child.

**A trap in the harness.** The first runs delivered no key at all, not even to Form2's Text1. A "New notification"
window of the guest's ShellExperienceHost, open since 2026-11-18, held the foreground, and `SetForegroundWindow`
returned 0. Neither an Alt press nor Esc dismissed it, whether the probe sent them or Hyper-V's keyboard did.
Stopping that process by its PID cleared it. The probe now logs which window has the foreground before it sends a
key. A probe that reads no key event should check this first.

**HexIDE on main at `13d4f7f7e`, read, not run:** `ControlKeyEvents.AttachEmptyForm` raises the form's key events
only while its `Controls.Count` is 0 (`IDE/HexIDE.Runtime/BuiltinControls/ControlKeyEvents.cs:147`). So kh0 is the
only one of these forms that raises them (#7352).

### Keys with Shift, Ctrl and Alt, a held key, a combo's arrows, and a modal form opened by a key (2026-12-25, #8372, `/make`, native and p-code, SP6)

**The questions.** What the lists of unmeasured keys above left: Enter, Esc and Tab with a modifier on an empty form; a ComboBox with `Style = 1`, and the arrows after typing in either kind; a scroll bar's keys with Shift, Ctrl or Alt; a key held down; and a modal form shown from a key handler.

**The probe.** VB6 SP6 (6.00.9782), `/make` as native code and as p-code, each EXE run unelevated on a Windows 10 guest's console on
2026-12-25 (hexide-vb6), en-GB, UK keyboard. Real keys, sent with `keybd_event` to a form in the foreground, one keystroke for each row, more than 500 rows. Native and p-code logged the same lines.

#### An empty form, with a modifier

| Key | KeyPress |
|---|---|
| Enter, Shift+Enter | 13 |
| Ctrl+Enter | **10** |
| Esc, Shift+Esc | 27 |
| Space, Shift+Space, Ctrl+Space | 32 |
| Tab, Shift+Tab | 9 |
| Ctrl+Backspace | 127 |
| Ctrl+Shift+A | 1 |
| Alt+Enter, Ctrl+Alt+Enter, Ctrl+Shift+Enter, Ctrl+Shift+Space, Ctrl+Tab, Ctrl+Shift+Tab | **none** |

- **KeyDown and KeyUp came for every one of them but Tab and Shift+Tab,** which have no KeyUp 9. Ctrl+Tab and Ctrl+Shift+Tab have one. (discriminating: Ctrl+Tab; rules out Tab never having one)
- `KeyPreview` changed nothing. Ctrl+Esc, Alt+Esc, Alt+Tab and Alt+Space weren't sent, since Windows takes them.

#### A ComboBox: `Style = 1`, and the arrows after typing

The list held `apple`, `banana`, `berry` and `cherry`. **A simple combo raised the same events and ended the same as a dropdown combo with its list closed,** in all 80 rows asked of both, and in the 105 below. With `banana` chosen:

| Key | What it does |
|---|---|
| Down, Up, with Shift or Ctrl too | the next or previous item: KeyDown, **Click**, KeyUp, and no Change, though `Text` changes |
| Page Down, Page Up | the last item, or the first, as Down |
| Home, End, Left, Right, Shift+Right | only the caret moves. KeyDown and KeyUp |
| a letter, Space, Backspace, Delete | edits the text, with Change. `ListIndex` goes to -1 |
| Alt+Down, F4, in a simple combo | KeyDown and KeyUp, and **no DropDown** |
| Enter, Esc | the Default or the Cancel button's Click, with no key event. With no such button, their three key events |
| Ctrl+Enter, Shift+Enter, with a Default button | the key events, KeyPress 10 and 13, and **no Click of the button** |

**When nothing is chosen, Down and Up both choose the same item, and which depends on how the text got there:**

| `Text`, `ListIndex` -1 | Down, or Up |
|---|---|
| `ber` typed; `BE` typed | `berry`, **the first item that starts with it,** in any case |
| `zz`, `bez` or `berries` typed: no item starts with it | `apple`, the first item |
| `ban` set by the program | **the item the list was last on.** After `berry` had been matched, `berry` |

- **So text set by code isn't looked up, and text that's typed is.** (discriminating: `cherry` set by code after `ban` had been typed, which gave `banana`; rules out matching the text) From there Down goes one item at a time.
- Shift and Ctrl make no difference to any of it. The first run looked as if they did, because the list had been typed in between.

#### A scroll bar with a modifier

- **Shift, Ctrl and both together change nothing.** An arrow still moves by `SmallChange`, Page Up and Page Down by `LargeChange`, and Home and End to the ends, on an HScrollBar and a VScrollBar alike.
- **With Alt none of them moves the bar.** The key events come, and no Change.
- **A bar moves by the `KeyCode` its KeyDown leaves.** Setting it to 39 made Left, Home and even `k` move the bar right by one. Setting it to 34 moved it by `LargeChange`, and setting it to 65 stopped it. `k`'s KeyPress still came.

#### A key held down

Four key-downs 40 ms apart, and then one key-up:

| Held | Raised |
|---|---|
| `k` in a TextBox, a ComboBox, a PictureBox, on a button or an empty form | KeyDown and KeyPress **four times**, with a Change each time where there's text, and one KeyUp |
| Right or Shift in a TextBox | KeyDown four times, and one KeyUp |
| Space on a CommandButton or a CheckBox | KeyDown and KeyPress four times, one KeyUp, and **one Click, at the end** |
| **Enter on a CommandButton, or in a TextBox with a Default button** | **Click four times,** and no key event |
| Down in a ListBox or a ComboBox | KeyDown and Click four times, one item each time |
| Right on a scroll bar; End | KeyDown and Change four times; KeyDown four times and one Change |
| Tab in a TextBox | the focus moves four times |
| Down on the first of three option buttons | the second, the third, and then out of the group to the next control in the tab order, which got the last KeyDown and the KeyUp |

- **When the program is too slow for the repeats, Windows merges them.** Four key-downs sent at once gave one KeyDown and one KeyPress. A TextBox still typed all four letters, with a Change for each. A list moved by one item, a scroll bar by one step, and Enter clicked once.

#### A modal form or a MsgBox shown from a key handler

`k` was typed in a TextBox, or Space on a CommandButton, and its handler showed a modal form with a TextBox on it, which was closed with Alt+F4:

| Shown from | What follows |
|---|---|
| KeyDown | **KeyPress and Change run on the first form while the new one is opening,** before it takes the focus. The KeyUp goes to the new form |
| KeyPress | the KeyUp goes to the new form. **Change waits until it's closed.** A button's **Click runs while it's opening** |
| KeyUp | a button's Click runs while it's opening |

- **After a modal form or MsgBox opened by a button's KeyDown, the Space clicks nothing:** its KeyUp went elsewhere. If the key is still down when the form closes, the button gets its KeyUp, and still no Click.
- **The keys that close it leave their KeyUps behind.** Alt+F4 gave the first form's control KeyUp 115 and KeyUp 18, and Enter on a MsgBox gave the TextBox KeyUp 13. The button got none after a MsgBox.

#### A control that could take the focus when none has it

**That state ends itself.** A form was shown with both its controls disabled, and none had the focus. `Enabled = True` on one of them gave it the focus there and then, and its GotFocus came at the next `DoEvents`.

**With only one control that can take the focus, Tab is that control's own key:** KeyDown 9 and KeyPress 9, with no KeyUp, on a TextBox and on a CommandButton. Shift+Tab does the same.

**Not measured:** code page 932 and the other double-byte ones; a menu opened with the mouse.

### Modal forms, MDI children, more keys, and a form's menu (2026-12-18, #7386 and #7387, `/make`, native and p-code, SP6)

**The questions.** The section above left four cases unmeasured. Does a form whose controls can't take the focus
still raise its own key events when it's shown modally, or when it's an MDI child? Does it when it holds only a
Frame, an Image or a Shape? What do Tab, Esc, Space and the arrows raise on it? And where does the keyboard focus go
after Escape closes a form's menu (#7387)?

**The probe.** The harness of the section above, with the same checks: Form1 held the foreground before the first
key, and in every project Form2's Text1, shown last, raised `k`'s events. **Native and p-code logged the same events
in all eleven projects.** In the two modal ones the logs differ only after the rows below, in window handles and
process ids.
- **Form1, the case:**
  - km0: shown with `Form1.Show vbModal` from `Sub Main`, holding only Timer1, enabled at 300 ms. Its first tick
    disabled it and sent the keys, while `Sub Main` waited in the `Show`.
  - km1: as km0, with Text1 saved `Visible = False` as well.
  - kc0: an MDI child (`MDIChild = True`) with no controls, in MDIForm1, which held none either.
  - kc1: as kc0, with Text1 saved `Visible = False` on the child.
  - kf: Frame1 only, holding nothing. ki: Image1 only. ks: Shape1 only.
  - kt1: kh1's form (Text1 saved hidden). kt6: kh6's form (a disabled Timer only).
  - kmn: a menu only, `&File` holding `E&xit`.
  - kmt: Text1, focused at Show, and the same menu.
- **The input,** with `keybd_event`, KeyPreview False for the first round and True for the second:
  - km0, km1, kc0, kc1, kf, ki, ks and kmn: `k`, Enter and F2, as above.
  - kt1 and kt6: Tab, Esc, Space, Left, Up, Right and Down.
  - kmn after its two rounds, and kmt after one `k`: Alt+F, Esc, Esc, then `k`. The menu's own loop holds the
    thread once it opens, so the first three keys went in together, before any DoEvents: Alt down, F down, F up,
    Alt up, then Esc down and up twice.

**The rows.**
1. **km0, km1, kc0, kc1, kf, ki, ks and kmn:** Form1 raised the same events as in the section above, with
   KeyPreview False and True: `k` KeyDown 75 0, KeyPress 107, KeyUp 75 0; Enter KeyDown 13 0, KeyPress 13,
   KeyUp 13 0; F2 KeyDown 113 0, KeyUp 113 0. `Screen.ActiveControl` raised 91 each time, and `GetFocus` returned
   Form1's own window. In kc0 and kc1 that was the child's window, while `GetForegroundWindow` returned MDIForm1.
2. **kt1 and kt6,** the same with KeyPreview False and True:

   | Key | Form1's events |
   |---|---|
   | Tab | KeyDown 9 0, KeyPress 9 |
   | Esc | KeyDown 27 0, KeyPress 27, KeyUp 27 0 |
   | Space | KeyDown 32 0, KeyPress 32, KeyUp 32 0 |
   | Left, Up, Right, Down | KeyDown and KeyUp, with KeyCode 37, 38, 39 and 40 and Shift 0 |

   Tab raised no KeyUp, as on the empty form in "A form with no controls", and the focus stayed on Form1.
3. **The menu.**
   - **kmt:** `k` raised Text1's three events. Alt+F, Esc, Esc then raised Text1's KeyDown 18 4 and KeyDown 70 4,
     and one KeyUp 27 0, and nothing else. After them, `Screen.ActiveControl` named Text1 and `GetFocus` returned
     Text1, and `k` raised Text1's three events.
   - **kmn:** the same keys raised Form1's KeyDown 18 4, KeyDown 70 4 and KeyUp 27 0. `Screen.ActiveControl` then
     raised 91 and `GetFocus` returned Form1, and `k` raised Form1's three events.

**What the rows show:**
- **A form raises its own key events whenever no control has the focus,** shown modally or as an MDI child too,
  and whatever it holds: a Frame, an Image, a Shape or a menu.
- **On such a form, Tab, Esc, Space and the arrows raise what they raise on an empty form.**
- **The menu never took the keyboard focus.** After Escape closed it, the next key went where the focus had been
  before Alt: to Text1 in kmt, to the form in kmn.
- **Alt's KeyDown and F's reached the focused control or the form before the menu opened.** The keys the menu used
  raised nothing. Which Esc the single KeyUp 27 belonged to wasn't read; the menu was still open for the first.

**Not measured:** a menu opened or closed with the mouse, or closed by choosing an item; Tab on a form where a
control could take the focus but none has it.

**HexIDE on main at `cfb6f4327`, read, not run:**
- `ControlKeyEvents.AttachEmptyForm` raises a form's key events only while it holds no controls
  (`IDE/HexIDE.Runtime/BuiltinControls/ControlKeyEvents.cs:147`), and never Tab's KeyUp (`:171`). Every form here
  holds a control or a menu, so none of them raises its own. PR #7388 (#7352) raises them when no control has the
  focus, except on a modal form, and except Tab on a form that holds controls.
- Only a top-level form attaches that handler (`IDE/HexIDE.Runtime/VBFormRuntime.cs:108`). An MDI child is an
  `MdiChildFrame` (`IDE/HexIDE.Runtime/MdiChildFrame.cs:23`), which attaches none.
- A running form's menu bar is an Avalonia `Menu` (`IDE/HexIDE.Runtime/VBLoader.cs:91`). In the running IDE, the
  focus stayed on its File item after Escape closed it, so the next key reached neither Text1 nor the form (#7387).

### KeyPress for characters above 127, and what a handler types by changing KeyAscii (2026-12-23, #7939, `/make`, native and p-code, SP6)

**The question.** What number does KeyPress get for £, €, é or a character the ANSI code page lacks, and what's typed when the handler leaves it, sets it to 0 or changes it?

**The probe.** VB6 SP6 `/make`, as native code and as p-code, each EXE run unelevated on the Win10 guest's console on 2026-12-23 (hexide-int). The two builds logged the same lines. The ANSI code page was 1252. Keys were pressed with `keybd_event` in the
layouts named, and "Unicode" rows were sent with `SendInput` and KEYEVENTF_UNICODE, as a touch keyboard sends them. "Upper case" is `KeyAscii = Asc(UCase$(Chr$(KeyAscii)))`.

| Layout | Typed | KeyAscii | Left as it is | Set to 0 | Upper case |
|---|---|---|---|---|---|
| UK | Shift+3 pound | 163 | `£` | nothing | `£` |
| UK | AltGr+4 euro | 128 | `€` | nothing | `€` |
| UK | AltGr+E e-acute | 233 | `é` | nothing | `É` |
| UK | AltGr+Shift+E E-acute | 201 | `É` | nothing | `É` |
| UK | Shift+backquote not-sign | 172 | `¬` | nothing | `¬` |
| UK | A | 97 | `a` | nothing | `A` |
| Polish | AltGr+O o-acute | 243 | `ó` | nothing | `Ó` |
| Polish | AltGr+L l-stroke | 179 | `³` | nothing | `³` |
| Polish | AltGr+A a-ogonek | 185 | `¹` | nothing | `¹` |
| German | u-umlaut | 252 | `ü` | nothing | `Ü` |
| German | sharp s | 223 | `ß` | nothing | `ß` |
| German | Shift+u-umlaut | 220 | `Ü` | nothing | `Ü` |
| Greek | alpha | 225 | `á` | nothing | `Á` |
| Unicode | pound | 163 | `£` | nothing | `£` |
| Unicode | euro | 128 | `€` | nothing | `€` |
| Unicode | e-acute | 233 | `é` | nothing | `É` |
| Unicode | y-diaeresis | 255 | `ÿ` | nothing | `Ÿ` |
| Unicode | dagger | 134 | `†` | nothing | `†` |
| Unicode | l-stroke | 108 | `l` | nothing | `L` |
| Unicode | alpha | 97 | `a` | nothing | `A` |
| Unicode | CJK 4e2d | 63 | `?` | nothing | `?` |
| Unicode | emoji 1f600 | 63 63 | `??` | nothing | `??` |
| Unicode | U+0081 | 129 | U+0081 | nothing | U+0081 |

A TextBox and a ComboBox with an edit box gave the same in every row.

- **KeyAscii is the character's number in the code page,** as `Asc` gives it.
- **A character the code page lacks is replaced before KeyPress sees it:** ł by `l`, α by `a`, and 中 by `?`. An emoji raises two KeyPresses of 63.
- **A layout for another code page gives that code page's number.** On the Polish one ł was 179, and `³` appeared, since 179 is `³` in 1252. On the Greek one α was 225, and `á` appeared.
- **A dead key raises nothing by itself.** On the US-International layout, the acute accent and then E raised one KeyPress, 233. The accent and then X raised 39 and 120, and typed `'x`.

**With KeyPreview,** the form's KeyPress came first and the control's second, with whatever number the form left. With 0 from the form, the control got none.

**What a handler can set,** with A typed:

| KeyAscii set to | Typed |
|---|---|
| 65 | `A` |
| 127 | U+007F |
| 128 | `€` |
| 129 | U+0081 |
| 163 | `£` |
| 201 | `É` |
| 255 | `ÿ` |
| 256 | nothing |
| 257 | nothing |
| 321 | `A` |
| 353 | `a` |
| 419 | `£` |
| 955 | `»` |
| 8364 | `¬` |
| 32767 | `ÿ` |
| -1 | `ÿ` |
| -100 | `œ` |
| -32768 | nothing |
| 13 | nothing |
| 10 | nothing |
| 9 | nothing |
| 8 | nothing |
| 27 | nothing |
| 1 | nothing |

**The low byte counts, read as `Chr` reads it.** 8364 is &H20AC, and &HAC is `¬`. The box was empty, so what 8, 9, 10 and 13 would do to text there wasn't seen.

**Other controls.** £, €, é and an injected ł raised 163, 128, 233 and 108 on a locked TextBox, one filled to its MaxLength, one with MultiLine, all three ComboBox styles, a CommandButton, CheckBox, OptionButton, ListBox, PictureBox, HScrollBar, DirListBox,
FileListBox and DriveListBox, and as the form's own KeyPress with no control to focus.

- **The locked and the full TextBox typed nothing.**
- **A ListBox with `abc`, `ét` and `£5`** selected `ét` for é and `£5` for £. A drop-down list selected `ét` for é. With `KeyAscii = 0` the selection didn't move.
- **Over a selection,** `bc` in `abcd`, é gave `aéd`, and with `KeyAscii = 0` the text stayed.

**The order,** with every event logged: for £, KeyDown 16 and 51 with Shift 1, KeyPress 163, Change, KeyUp 51 and 16. For € with AltGr, KeyDown 17 (Shift 2), 18 and 52 (Shift 6), KeyPress 128, Change, KeyUp 52 (6), 18 (2), 17 (0). An injected character has KeyDown and KeyUp 231.

**Enter, Esc, Backspace, Ctrl+A and Space** changed by the handler to 163, 128, 201 or 65 typed £, €, É or A, in a TextBox with and without MultiLine and in a Simple Combo. Each raised Change, and the key's own action didn't happen.

**In HexIDE, one deliberate difference (#7939).** KeyPress gets the same numbers. When the handler leaves the number alone, HexIDE types the character itself, ł or an emoji, where VB6 types `l` or `??`, so that no text is lost.

**Not measured:** a double-byte code page, and an emoji with only one of its two events changed.

### Characters above 127 typed in an MSFlexGrid (2026-12-25, #7866, `/make`, native and p-code, SP6)

**The question.** A TextBox and a ComboBox raise KeyPress with the code page's byte for `é` and `£`. Does a grid? PR #8074 drops them.

**The probe.** VB6 SP6 (6.00.9782), `/make` as native code and as p-code, each EXE run unelevated on a Windows 10 guest's console on
2026-12-25 (hexide-vb6), en-GB, code page 1252, MSFLXGRD.OCX. Real keys, by `keybd_event`, with the
United Kingdom keyboard, typed in a TextBox and then in an MSFlexGrid on the same form. Native and p-code logged the same lines.

| Typed | Character | KeyPress | KeyDown, code and Shift |
|---|---|---|---|
| a | a | 97 | KeyDown 65 0 |
| Shift+3 | £ | 163 | KeyDown 16 1, KeyDown 51 1 |
| AltGr+E | é | 233 | KeyDown 17 2, KeyDown 18 6, KeyDown 69 6 |
| Shift+AltGr+E | É | 201 | KeyDown 17 2, KeyDown 18 6, KeyDown 16 7, KeyDown 69 7 |
| AltGr+4 | € | 128 | KeyDown 17 2, KeyDown 18 6, KeyDown 52 6 |
| the key left of 1 | \` | 96 | KeyDown 223 0 |
| Shift and that key | ¬ | 172 | KeyDown 16 1, KeyDown 223 1 |

- **The grid raised exactly what the TextBox did** for each of the seven, KeyUp included. KeyPress gives the byte in the code page: 163 for `£`, 233 for `é`, 128 for `€`.
- **AltGr is Ctrl and Alt** to KeyDown, and KeyPress comes all the same.

**Not measured:** a dead key; a character the code page doesn't have; another code page.

### KeyPress on Japanese, Chinese and Korean Windows (2026-12-25, #8372, `/make`, native and p-code, SP6)

**The question.** `KeyAscii` is an Integer. What does a character of two bytes give, in one KeyPress or two, and what's
typed when the handler changes the number? (#8372)

**The probe.** VB6 SP6 `/make`, as native code and as p-code, each EXE run unelevated on a Windows 10 guest's console on
2026-12-25 (hexide-vb6). The two builds logged the same lines. For each code page the system locale, the user's locale and
the user's keyboard were set to that language and Windows was restarted. The program itself logged `GetACP`,
`GetUserDefaultLCID` and `GetKeyboardLayout`:

| Windows set to | Code page | User locale | Keyboard layout |
|---|---|---|---|
| Japanese | 932 | &H411 | &H4110411 |
| Chinese, PRC | 936 | &H804 | &H8040804 |
| Korean | 949 | &H412 | &H4120412 |
| Chinese, Taiwan | 950 | &H404 | &H4040404 |

Characters were sent to a TextBox with `SendInput` and KEYEVENTF_UNICODE, and again as WM_IME_CHAR, the message an input
method sends. The two gave the same KeyPress and text in every row, and WM_IME_CHAR raised no KeyDown or KeyUp.

**What KeyPress gets,** and what's typed when the handler leaves it, where that isn't the character itself:

| Typed | 932 | 936 | 949 | 950 |
|---|---|---|---|---|
| `a` | 97 | 97 | 97 | 97 |
| `あ` | -32096 (&H82A0) | -23390 (&HA4A2) | -21854 (&HAAA2) | 63, and `?` |
| `ｱ` | 177 | 63, and `?` | 63, and `?` | 63, and `?` |
| `漢` | -30017 (&H8ABF) | -25240 (&H9D68) | -1581 (&HF9D3) | -17794 (&HBA7E) |
| `ソ` | -31908 (&H835C) | -23107 (&HA5BD) | -21571 (&HABBD) | 63, and `?` |
| `中` | -28026 (&H9286) | -10544 (&HD6D0) | -3607 (&HF1E9) | -23388 (&HA4A4) |
| `가` | 63, and `?` | 63, and `?` | -20319 (&HB0A1) | 63, and `?` |
| `一` | -30486 (&H88EA) | -11589 (&HD2BB) | -4887 (&HECE9) | -23488 (&HA440) |
| `£` | -32366 (&H8192), and `￡` | -24086 (&HA1EA), and `￡` | -24116 (&HA1CC), and `￡` | -23993 (&HA247), and `￡` |
| `é` | 101, and `e` | -22362 (&HA8A6) | 101, and `e` | 101, and `e` |
| `€` | 63, and `?` | 128 | -23834 (&HA2E6) | -23583 (&HA3E1) |
| `Ａ` | -32160 (&H8260) | -23615 (&HA3C1) | -23615 (&HA3C1) | -23857 (&HA2CF) |

- **One KeyPress for each character,** with one Change after it. (discriminating: `あ` on 932 gave -32096 once; rules out one KeyPress for each byte)
- **The number is what `Asc` gives:** negative for two bytes. This held for all 48, `Asc` being asked in the same sitting.
- **Set to 0,** nothing is typed, the whole character included.
- `KeyAscii = Asc(UCase$(Chr$(KeyAscii)))` gave `A` for `a`, and left `あ`, `漢`, `ソ`, `中`, `一` and the full-width `Ａ` as they were.
- **A ComboBox, a ListBox and a CommandButton** got the same numbers. A list with `あx` and `中y` in it went to `中y` for `中`, and to `あx` for `あ`. (On 950, which has no `あ`, both were `?`.)
- **With `KeyPreview`** the form gets the same number first.

**What a handler can set,** with A typed and the number set in KeyPress:

| KeyAscii set to | 932 | 936 | 949 | 950 |
|---|---|---|---|---|
| 65 | `A` | `A` | `A` | `A` |
| 127 | U+007F | U+007F | U+007F | U+007F |
| 128 | U+0080 | `€` | U+0080 | U+0080 |
| 129 | `・`, with no Change | nothing | nothing | nothing |
| 130 | `・`, with no Change | nothing | nothing | nothing |
| 160 | U+F8F0 | nothing | nothing | nothing |
| 161 | `｡` | nothing | nothing | nothing |
| 177 | `ｱ` | nothing | nothing | nothing |
| 223 | `ﾟ` | nothing | nothing | nothing |
| 224 | `・`, with no Change | nothing | nothing | nothing |
| 252 | `・`, with no Change | nothing | nothing | nothing |
| 253 | U+F8F1 | nothing | nothing | nothing |
| 255 | U+F8F3 | U+F8F5 | U+F8F7 | U+F8F8 |
| 321 | `A` | `A` | `A` | `A` |
| -32448 (&H8140) | `　` | `丂` | nothing | U+EEB8 |
| -32096 (&H82A0) | `あ` | `偁` | `궇` | nothing |
| -30017 (&H8ABF) | `漢` | `娍` | `듌` | U+F49A |
| -31908 (&H835C) | `ソ` | `僜` | nothing | U+F00E |
| -20319 (&HB0A1) | `｡` | `啊` | `가` | `陛` |
| -23488 (&HA440) | `@` | U+E5E6 | nothing | `一` |
| -23615 (&HA3C1) | `ﾁ` | `Ａ` | `Ａ` | nothing |
| 16895 (&H41FF) | U+F8F3 | U+F8F5 | U+F8F7 | U+F8F8 |
| 16770 (&H4182) | `・`, with no Change | nothing | nothing | nothing |
| -1 | U+F8F3 | U+F8F5 | U+F8F7 | U+F8F8 |
| -100 | `・`, with no Change | nothing | nothing | nothing |
| 32767 (&H7FFF) | U+F8F3 | U+F8F5 | U+F8F7 | U+F8F8 |

256, 257, -32768, 13, 8 and 1 typed nothing on any of them.

**The rule that fits all 120 cells** (scope: the rows above). Split the number into a high and a low byte:
- **The high byte starts a two-byte character on that code page, and the two are one:** that character is typed. (discriminating: &H82A0 on 932 typed `あ`; rules out the low byte alone, which is what code page 1252 does)
- **It starts one, but the two aren't a character:** nothing is typed on 936, 949 and 950, as with &H8140 on 949. On 932 see below.
- **It doesn't start one:** the low byte is read alone, as on 1252. &HA440 typed `@` on 932, where &HA4 is a half-width character by itself, and `一` on 950.
- **A low byte that itself starts a two-byte character** types nothing on 936, 949 and 950. On 932 it leaves `・` in the box, and **no Change is raised for it.**

**On 932, a pair that isn't a character makes KeyPress run again.** Setting &H8220, &H82FF, &H8200 or &H827F raised a second KeyPress, 69, for the same key. **A handler that sets the same number each time is called again and again:** the probe stopped itself after the seventh call, and without that it was still busy when it was ended after 90 seconds.
Set once, it typed `・`, whose bytes are `81 45`, and &H45 is 69. The other three code pages type nothing for these and go on.

**Two keys, one byte each.** With A and then B typed, and the handler setting the first byte and then the second:

| Bytes | 932 | 936 | 949 | 950 |
|---|---|---|---|---|
| `&H82A0` | `あ` | nothing | nothing | nothing |
| `&H8140` | `　` | `@` | `@` | `@` |
| `&HB0A1` | `ｰ` and `｡` | nothing | nothing | nothing |
| `&HA440` | `､` and `@` | `@` | `@` | `@` |

Only 932 puts the two together.

**The keyboard layout counts, not only the code page.** On code page 932 with a UK keyboard and user, the numbers were different, and wrong for the character:

| Sent | KeyAscii | Typed |
|---|---|---|
| `a` | 97 | `a` |
| `あ` | 63 | `?` |
| `£` | 163 | `｣` |
| `é` | -5633 (&HE9FF) | `・` |
| `あ`, as WM_IME_CHAR | -32001 (&H82FF) | `・` |

- **As if the character were first converted to the layout's own code page,** 1252 there, and its first byte read back in the system's: `£` is &HA3 on 1252, and &HA3 is `｣` on 932. That fits the four `SendInput` rows, and the Polish and Greek rows of the 1252 section above. It's reasoned from them, not checked further.
- `LoadKeyboardLayout` from the program changed nothing. The user's language and a restart did.

**HexIDE:** #8372 has what it does today.

**Not measured:** a real input method composing text; half-width katakana on a Japanese keyboard in kana mode; code page 1361.

### Enter with KeyAscii changed, a list with check boxes, and the form's own KeyPress (2026-12-25, #8372, `/make`, native and p-code, SP6)

**The question.** #8585 measured Space, Ctrl+A and a letter with `KeyAscii` changed on controls other than a TextBox. What about Enter, a ListBox
with check boxes, an item that starts with a space, and a form with `KeyPreview` that makes the change? (#8372)

**The probe.** VB6 SP6 `/make`, native and p-code, real keys on a Windows 10 guest's console on 2026-12-25 (hexide-vb6), code page
1252. The two builds logged the same 208 lines, on eleven controls. The lists held `abc`, `bcd` and ` x`, which starts with a space.
#8585's rows were asked again and came out the same.

- **Enter on a CommandButton raises no key event at all,** only Click, so no handler can change it.
- **Enter on a list or a combo set to 98** went to `bcd`, or typed `b` in an editable combo. Set to 32 it went to ` x`. On a CheckBox and an OptionButton it did nothing, whatever it was set to.
- **A changed character of 32 finds an item that starts with a space** in a ListBox and a Style 2 combo. With `MultiSelect = 1`, or check boxes, it finds nothing.
  (discriminating: `a` set to 32 went to ` x` in the plain list and nowhere in the other two; rules out one search for every list)
- **A ListBox with check boxes** ticks its current item at KeyDown, before KeyPress. The changed character then moves `ListIndex` and ticks nothing, as with `MultiSelect = 1`.
- **From the form, with `KeyPreview`:** the changed number goes to the control's own KeyPress, and 0 stops that one. **The button was still clicked,** and the ListBox had already selected its item at KeyDown.
- **An HScrollBar** did nothing for any of them.

**Not measured:** a UserControl or an OCX; the file list boxes.

### KeyPress above 127 (2026-12-23, #7939, `/make`, native and p-code, SP6)

**The question.** `KeyAscii` is an Integer. For `é` and `€`, is it the code page's byte or the Unicode number? (hexide-docs,
sitting 9, for hexide-mcp. A TextBox on the Win10 console, UK keyboard, code page 1252. The two builds logged the same lines.)

| Typed | `KeyAscii` | What `Text` gained, by `AscW` |
|---|---|---|
| `£`, Shift+3; `¬`, Shift+backquote | 163; 172 | 163; 172 |
| `é`, AltGr+E | 233 | 233 |
| `€`, AltGr+4 | **128** | **8364** |
| `Ÿ`, by `SendInput` as Unicode | **159** | **376** |
| `Ł`, the same way | **76** | 76, an `L` |
| `Ω` | 79 | 79, an `O` |
| `Ж` | 63 | 63, a `?` |

- **It's the code page's byte,** and the character typed is that byte's. One the code page lacks arrives as Windows' best fit,
  or `?`, and that is what's typed.
- **A handler that sets 201 on `é`** types `É`, 201. **One that sets 0** types nothing, and there is no Change.
- **A ComboBox at Style 0** gave the same for `é` and `€`.
- **With `KeyPreview`,** the form's KeyPress gets the same number first, 233 and 128.

**Not measured:** another code page or keyboard.

## Shift+Delete, Shift+Insert and the clipboard (2026-12-26, #9064, `/make`, native, SP6, real keys)

A TextBox with one line, one with `MultiLine` and a Dropdown Combo, each with `abcdef`, and `clp` on the clipboard. All three gave the same. The caret is `SelStart`.

| Before | The key | Text, caret | Clipboard |
|---|---|---|---|
| `bc` selected | Shift+Delete | `adef`, 1 | `bc` |
| then the caret at the end | Shift+Insert | `adefbc`, 6 | `bc` |
| nothing selected, the caret at 3 | Shift+Delete | `abdef`, 2 | `clp` |
| the caret at the end, 6 | Shift+Delete | `abcde`, 5 | `clp` |
| the caret at 0 | Shift+Delete | `abcdef`, 0 | `clp` |
| `bc` selected | Ctrl+Insert | `abcdef`, `bc` still selected | `bc` |
| nothing selected | Ctrl+Insert | `abcdef` | `clp` |
| `bc` selected | Shift+Insert | `aclpdef`, 4 | `clp` |

- **Shift+Delete cuts, and with nothing selected it takes the letter before the caret,** where Delete takes the one behind it.
- **At the start of a line in a box with `MultiLine`** it takes the whole line break: `ab`, `cd` with the caret before `c` became `abcd`, the caret at 2.
- **In a TextBox with `Locked`** it does nothing, with a selection or without. The clipboard stays `clp`, and so it does with
  [Ctrl+X](#ctrl-with-a-letter-and-what-keyascii-has-a-say-in-2026-12-28-9155-8372-make-native-sp6-real-keys). A ComboBox with `Locked` is the same.
- **In a TextBox with `PasswordChar`,** `bc` selected, Shift+Delete, Ctrl+X, Ctrl+C and Ctrl+Insert do nothing at all: the text, the selection and the clipboard stay.
  With nothing selected Shift+Delete takes the letter before the caret there too. Delete and Shift+Insert work as in any box. That's the keys' side of
  [what `WM_CUT` and `WM_COPY` did there](a-textboxs-passwordchar-alignment-and-borderstyle.md) (#8898).
- **Shift+Delete raises no KeyPress.** Neither does Shift+Insert.

**Probes:** `sw28`, `sw31`, `sw34`.

### KeyAscii changed for Space, Ctrl+A and a letter, outside a TextBox (2026-12-25, #8372, `/make`, native and p-code, SP6)

**The question.** `Command1_KeyPress` sets `KeyAscii` to another key's code while Space is pressed. Does the button still click? What do a list and a combo do?

**The probe.** VB6 SP6 (6.00.9782), `/make` as native code and as p-code, each EXE run unelevated on a Windows 10 guest's console on
2026-12-25 (hexide-vb6), en-GB, with real keys. Each control's KeyPress set `KeyAscii` to 0, 65 (A),
99 (c), 32 (Space) or 13 (Enter), or left it. The lists and combos hold apple, banana, cherry and Avocado, unsorted, with apple selected. Native and p-code logged the same lines.

**A CommandButton, a CheckBox and an OptionButton: what KeyPress sets changes nothing.**

| Key | Raised, whatever `KeyAscii` was set to |
|---|---|
| Space | KeyPress 32, then Click. The CheckBox was ticked and the option selected |
| Ctrl+A | KeyPress 1, and no Click |
| b | KeyPress 98, and no Click |

- **Space clicks even with `KeyAscii = 0`, and no other key clicks by being turned into 32** (discriminating: b; rules out the click following what KeyPress leaves). Whether
  `KeyCode = 0` in its KeyDown stops the click wasn't asked here.

**A ListBox, and a ComboBox with `Style = 2`, look for the character KeyPress leaves.** Both gave these answers:

| Key | unchanged | 0 | 65 | 99 | 32 | 13 |
|---|---|---|---|---|---|---|
| Space | stays on apple | stays on apple | Avocado, Click | cherry, Click | stays on apple | stays on apple |
| Ctrl+A | Avocado, Click | stays on apple | Avocado, Click | cherry, Click | stays on apple | stays on apple |
| b | banana, Click | stays on apple | Avocado, Click | cherry, Click | stays on apple | stays on apple |

- **The change is what counts, for Space too:** set to 65 it finds the next item with an A, and to 99 the C.
- **Ctrl+A finds an A by itself,** though its `KeyAscii` is 1. Set to 0 it doesn't.
- **A ListBox with `MultiSelect = 1` moves the same way,** without selecting where it lands. Space still toggles the item it started on, and does so before KeyPress runs, so
  `KeyAscii = 0` is too late there.

**A ComboBox with `Style = 0`, empty to start with, types the character KeyPress leaves:**

| Key | unchanged | 0 | 65 | 99 | 32 | 13 |
|---|---|---|---|---|---|---|
| Space | a space | nothing | `A` | `c` | a space | nothing |
| Ctrl+A | nothing | nothing | `A` | `c` | a space | nothing |
| b | `b` | nothing | `A` | `c` | a space | nothing |

**A PictureBox** raised KeyPress for each, and nothing else.

**Not measured:** a system with a double-byte code page, such as 932; and what #8372 lists beside these: Enter, Esc and Tab with a modifier on an empty form, a ComboBox with
`Style = 1`, the arrows in a combo's edit part, a scroll bar moved with a modifier, and auto-repeat.

**In HexIDE,** by #8372, read on main on 2026-12-24: another key set for a Space or a Ctrl+A stops the program as not implemented.

## Korean typed into a ComboBox and other controls (2026-12-29, #9219, `/make`, native, SP6, real keys)

Windows 10 set to Korean, with Microsoft's input method as the only keyboard. Each program types the keys of 가나 다, with a space after each word. 29 programs, one for each way into the control.

**Every control takes it, however it got the focus.** A ComboBox of Style 0 and 1 ended with `가나 다 ` as the form's first control, by Tab and Shift+Tab, by an arrow key from a button, by
`SetFocus`, by a click into its text, disabled and enabled again in one handler or in two, after a `MsgBox`, after its list was opened with F4 and closed with Esc, and once more after Tab and Shift+Tab.
So did a TextBox, a text box that a program shows over an MSFlexGrid, a MaskEdBox without a mask, a RichTextBox and an `InputBox`.

**A control without a text hears `KeyPress` for each syllable,** with its two-byte code in code page 949 as an Integer. An MSFlexGrid, a ListBox, and a form whose only control is disabled each heard
-20319, -19542, 32, -19239 and 32. A program that adds `Chr$(KeyAscii)` to a text gets the same `가나 다 ` from that.

**HexIDE until 0.12.0** switched the input method off in a ComboBox that didn't get the focus by a click or from another window, and typed `rksk ek ` there. Since then it's as in VB6.
Still otherwise: a RichTextBox has no input method, and the grid, the list and the form hear only the spaces (#9181).

**Probe:** `sw96`.

## What KeyCode does to a key (2026-12-26, #9058, `/make`, native, SP6, real keys)

**A control does its own work on a key after KeyDown, and by the code KeyDown leaves.** In a TextBox with one line or several, a ListBox and the three kinds
of combo box:

| In KeyDown | The key | What happens |
|---|---|---|
| `KeyCode = 0` | Delete, the arrows, Home, End, Page Up, Page Down, Insert, F4 in a combo box, with Shift, Ctrl or Alt as well | nothing, only KeyUp |
| `KeyCode = 0` | a letter, Space in a text, Backspace | KeyPress and its effect, as without it |
| `KeyCode = 0` | Space on a CommandButton or a CheckBox | KeyPress 32 and KeyUp, no Click |
| `If KeyCode = 37 Then KeyCode = 39` | Left | the caret goes right, or a list to its next item |
| `If KeyCode = 65 Then KeyCode = 37` | `a` | the caret goes left, and then the `a` is typed there |
| `If KeyCode = 8 Then KeyCode = 46` | Backspace, the caret at the end | Delete finds nothing, and then the letter before the caret goes |

- **`Text`, `SelStart` and `ListIndex` in KeyDown are as they were before the key,** and in KeyPress as well but for what a changed code did.
- **With KeyPreview the form's KeyDown counts the same.** At 0 the control hears no KeyDown and does nothing on the key; a letter is still typed. The code
  it's changed to is what the control's own KeyDown hears, and what the control does. KeyUp has the key's own code in both.

**A KeyDown that does more than answer.** Delete, `x`, Left and Backspace, typed into a TextBox and a Dropdown Combo with `abcdef` and the caret at 3, whose KeyDown
does this the first time:

| In KeyDown | What becomes of the key |
|---|---|
| `other.SetFocus`, `Enabled = False` or `Visible = False` | the control it was typed into still does its work, and KeyPress and Change are its own; KeyUp and the next key go to the control that has the focus now, or to the form where no other can have it. The form's KeyDown doesn't come for the first key. A combo box whose focus has gone has its caret at 0 by then |
| `Unload Me` | nothing more |
| `MsgBox` | the work is done once the box is answered; KeyUp never comes |
| `Text = "new text": SelStart = 2` | the work is done in the new text |
| `SSTab1.SetFocus`, the box standing on its page | Right moves the box's caret and leaves the tab; the next Right goes to the next tab |

The same for lists, the other combo boxes and a button, and with a handler that takes long or doesn't: [SetFocus in KeyDown](setfocus-in-keydown-a-held-key-and-undo-by-the-keyboard.md).

**Probes:** `sw31`, `sw36`, and `sw19`, `sw21` and `sw27`: nine controls, up to 19 keys each, with KeyDown empty, setting 0, changing codes, and the form's doing the same.

## The keys that were left (2026-12-27, #9080, `/make`, native, SP6, real keys)

In a TextBox, a CommandButton, a ListBox and on a form without controls, all alike. With `KeyPreview` the form hears each of them first. None raises KeyPress.

| Key | Events |
|---|---|
| F10 | KeyDown 121, KeyUp 121 |
| F10 again | KeyUp 121 only: the first one has taken the window into its menu, and the second takes it out |
| F13, F16, F24 | KeyDown and KeyUp 124, 127, 135 |
| Caps Lock, Scroll Lock, Pause, Help | KeyDown and KeyUp 20, 145, 19, 47 |
| Print Screen | KeyUp 44, and no KeyDown |
| Clear, the 5 of the numeric keypad with NumLock off | KeyDown and KeyUp 12 |
| Caps Lock and F13 with Shift, Scroll Lock with Ctrl | the same, Shift 1 and 2 |

HexIDE raises both events for the second F10 as well, on a form without a menu.

**Probe:** `sw38`.

## Ctrl with a letter, and what KeyAscii has a say in (2026-12-28, #9155, #8372, `/make`, native, SP6, real keys)

**Each letter with Ctrl, one after the other,** in a box with `abc`, the `b` selected and `clp` on the clipboard, set up anew for each key; in a list with twelve items and none chosen; and with
`KeyPress` leaving `KeyAscii` alone, setting it to 0, or to 98, a `b`.

**Every letter raises KeyPress with 1 to 26** in a TextBox, with one line and with several, a ListBox, the three combo boxes, a CommandButton, a CheckBox, an OptionButton, a PictureBox, both scroll
bars, a DirListBox, a DriveListBox, a FileListBox and on a form. With Shift as well.

**A text box goes by the character that KeyPress leaves, whichever key it came from:**

| KeyAscii after KeyPress | TextBox, and a combo box's text | TextBox with `MultiLine` |
|---|---|---|
| 0 | nothing: no copy, no cut, no paste, no undo | the same |
| 3 | copies | copies |
| 8 | deletes the selection, or the letter before the caret. So does Ctrl+H | the same |
| 9 | nothing | a tab. So does Ctrl+I |
| 10, 13 | nothing | a line's end. So do Ctrl+J and Ctrl+M |
| 22 | pastes | pastes |
| 24 | cuts | cuts |
| 26 | takes back what was typed, and brings it back the second time | the same |
| another one up to 27 | nothing, 1 among them: Ctrl+A selects nothing | the same |
| 98 | types `b`, whichever letter was pressed | the same |

- **So `KeyAscii = 0` keeps a box from being pasted into,** and the usual line that lets only digits and Backspace through does it by itself. `Form_KeyPress` with KeyPreview does it too.
- **And `KeyAscii = 22` for a typed `a`, or for Enter, pastes.** 3 for a typed `a` copies, 24 cuts, 26 takes back.
- **Odd, and not explained:** in a box with `MultiLine`, Ctrl+Z after `xy` raised KeyPress 26 and then KeyPress 8, and after them one Change. The next Ctrl+Z, which brought `xy` back, raised only
  26, and the third both again. A box with one line raises 26 alone each time. HexIDE raises no 8.
- **What's pasted is what the clipboard has after KeyPress:** a handler that puts `CLP` there for `clp` gets `CLP`.
- **`KeyCode = 0` in KeyDown changes nothing** about Ctrl+C, Ctrl+V and Ctrl+X.
- **With nothing to paste, Ctrl+V deletes the selection** in a box with one line and in a combo box, with a Change: with an empty clipboard, with a picture on it, and while another program holds it open
  (sw72, sw78). A box with `MultiLine` stays as it is.
- **While another program holds the clipboard** Ctrl+C and Ctrl+X do nothing, no error comes, and the box takes the next key at once.
- **With `MaxLength`** a paste brings what still fits, one Change for all of it, and a `Change` that sets `Text` again gets one Change for that. Into a full box with one line it raises Change though
  nothing goes in, and with `MultiLine` none.
- **A box with `Locked`** copies on Ctrl+C and does nothing on Ctrl+X, Ctrl+V, Ctrl+H, Ctrl+Z, and in one with several lines Ctrl+I, Ctrl+J and Ctrl+M. The same in a combo box. **Ctrl+X was
  thought to [copy there](a-textboxs-maxlength-and-locked.md).** With another text on the clipboard than the box's it's plain that it doesn't.
- **With `PasswordChar`** Ctrl+C and Ctrl+X do nothing, and Ctrl+V and Ctrl+H work.
- **With `SetFocus` to another box in KeyPress** the text still goes into the box where the key was pressed.

**A ListBox and a Dropdown List look for the letter,** as without Ctrl: Ctrl+A chooses `apple`, Ctrl+B `banana`, with a Click after the KeyPress. The same as for a letter without Ctrl:

- With 98 for any of them it's `banana`, with 2 as well, and with 0 nothing.
- In a sorted list with abbey, ant, bat and cat, Ctrl+A and then Ctrl+B look for `AB` and stay at abbey, with a second Click. So does `a` and then Ctrl+B.
- With `MultiSelect` 1 the item with the focus moves and nothing is chosen, and with 2 the item is chosen alone.
- A DirListBox and a FileListBox find a name by it too, and **they look as a list with `Sorted` does** (sw77): letters within two seconds of each other make one beginning, so `a`, `p`, `r` goes to apricot,
  one that finds nothing is forgotten, the same letter twice goes on to the next item, and each one that finds something raises Click, for the item that's chosen already too. In a DirListBox the folders
  above the list's own count as well.
- **Only with Ctrl down is 1 an A:** `KeyAscii = 1` for a typed `b` finds nothing.

**In a CommandButton, a CheckBox, an OptionButton, a PictureBox and the scroll bars** the letters do nothing but raise their events, and 98 doesn't either.

**`KeyAscii` has no say in a button's Space.** With 0, 8, 13 or 65 left in KeyPress, the control's or the form's, a CommandButton and a CheckBox raise their Click after KeyUp all the same.

**The obvious guess was the other one,** and HexIDE had it: 0 swallowed the Click.

**HexIDE** does all that, but for a few things: Ctrl+A in a text box selects everything, Ctrl+Y brings back what was taken back, Ctrl+Z takes back
[one letter at a time](https://github.com/hexide-io/HexIDE/issues/7850), a paste into a full box raises no Change, and Ctrl+V with nothing to paste leaves the selection where it is, on purpose: in VB6 a
word is gone because somebody had copied a picture. On a Mac, Cmd with A, C, V, X and Z raises the KeyPress of Ctrl with that letter in a text box, but no KeyDown, so that a
program can keep pasting out there too.

**Not measured:** p-code, the layouts of other countries, and AltGr. In a box with `MultiLine` and an untouched `KeyAscii` only A, B, C, H, I, J, M, V, X and Z were asked.

**Probes:** `sw64`, `sw65`, `sw67` to `sw73`, `sw78`.

## Tab where there's no other control to go to (2026-12-28, #9146, `/make`, native, SP6, real keys)

**In a form's only control Tab raises KeyDown 9 and KeyPress 9, and no KeyUp.** The focus stays, and no LostFocus is raised.

| Pressed | Events |
|---|---|
| Tab | KeyDown 9, KeyPress 9 |
| Shift+Tab | KeyDown 16 with Shift 1, KeyDown 9 with Shift 1, KeyPress 9, KeyUp 16 |
| Ctrl+Tab, in a TextBox | KeyDown 9 with Shift 2, KeyUp 9 |

- **The same in** a TextBox with one line and with several, a ListBox, a ComboBox of style 0 and 2, a CheckBox, a CommandButton and an OptionButton.
- **Others don't count** where they're disabled, hidden or have `TabStop = False`.
- **`KeyCode = 0`, `KeyAscii = 0` and `KeyAscii = 90` change nothing.** No tab is typed, in a box with several lines neither.
- With another control to go to, Tab raises none of these, as [measured before](#key-events-keydown-keypress-and-keyup-2026-10-27-2325).

A form without any control that can take the focus hears them [itself](#a-form-whose-controls-cant-take-the-focus-2026-12-18-7352-make-native-and-p-code-sp6).

**Probe:** `sw62`.

## Typing with the Korean input method (2026-12-28, #9181, `/make`, native, SP6, real keys)

Windows 10 set to Korean (code page 949), with Microsoft's input method on. `R` `K` make 가, `S` `K` 나, `E` `K` 다, and the next consonant, a space, a digit, Tab or Enter ends a syllable. One text box:

| Key | What it hears |
|---|---|
| `R` | KeyDown 229, Change with ㄱ in Text, KeyUp 82 |
| `K` | KeyDown 229, Change with 가, KeyUp 75 |
| `S`, which could still belong to it | KeyDown 229, Change with 간, KeyUp 83 |
| `K`, which shows that it doesn't | KeyDown 229, Change without the syllable, **KeyPress -20319**, Change with 가, Change with 가나, KeyUp 75 |
| `1` | KeyDown 229, Change without the syllable, KeyPress -19542, Change with 가나, and then the digit's own KeyDown 49, KeyPress 49, Change and KeyUp 49 |
| Tab | KeyDown 229, Change without the syllable, its KeyPress, Change with it, LostFocus, the next box's GotFocus |

- **KeyDown is 229 for every key that the input method takes,** and KeyUp has the key itself.
- **KeyPress comes once for a finished syllable,** with its two bytes in code page 949 as an Integer: 가 is `B0A1`, so -20319.
- **Text has the unfinished syllable,** and Change comes for each step.
- **A KeyDown that sends the focus on for each letter leaves nothing of it:** Change with ㄱ, Change with nothing, LostFocus. So does a Change that does.
- **A space, a digit or Enter whose KeyDown sends the focus on** ends the syllable first, and goes into the same box, as without an input method. So 24 programs that were typed into fast, at 35, 60 and 90 ms a key and
  with a busy timer.

HexIDE has no KeyDown and no KeyPress for these keys, and Text has the syllable once it's finished (#9181). The texts are VB6's in all 24. 0.12.0 lost nearly every space and digit whose KeyDown sent the focus on.
Japanese isn't measured: Windows' input method for it wants a dictionary that has to be downloaded.

## Keys in a list and in a combo box (2026-12-26, #9060, #9045, `/make`, native, SP6, real keys)

**30 items, the chosen one 14 (counted from 0), or none.** Each move raises one Click, and a key that finds no other item raises none.

| Key | ListBox | Dropdown List (Style 2) | Dropdown Combo (0) and Simple Combo (1) |
|---|---|---|---|
| Up, Down | the item before, the next | the same | the same |
| Left, Right | the item before, the next | the same | the caret in the text |
| Home, End | the first, the last | the same | the caret in the text |
| Page Up, Page Down | as many as are shown less one | 7 | 7, and in a Simple Combo as many as are shown less one |
| Space | looks for an item that starts with a blank; the first item if none is chosen | the same | typed |
| a letter, a digit or a sign | the next item that starts with it, and round | the same | typed |
| Backspace | nothing | nothing | the letter before the caret |
| Delete, Insert | nothing | nothing | the text's own |

- **None chosen in a list that's just been filled counts as the first:** Up, Down, Left, Right, Home, Page Up and Space choose item 0, and Page Down item 7 in a combo box and
  item 5 in a list that shows six. Where an item was chosen before, it's [that one](#text-typed-into-a-combo-box-and-its-list-2026-12-26-9060-make-native-sp6-real-keys) (`sw39`).
- **A letter goes on from there too** (`sw40`): in apple, banana, avocado, apricot, just filled and none chosen, `a` finds avocado, not apple. With `MultiSelect` as well.
- **Shift and Ctrl change nothing** in a ListBox without `MultiSelect` and in a combo box. Alt+Down opens a combo box's list and does nothing in a ListBox.
- **Every key raises KeyDown and KeyUp, and Backspace and Space a KeyPress** (8 and 32), in a Simple Combo too and in an empty list. The Click of a move comes
  between KeyDown and KeyUp, that of Space before its KeyPress, and a letter's after it.
- **In a combo box with a text, Click sees the new item's text with the caret at 0,** after a pick with the mouse too. After Click all of it is selected.

**Letters in a sorted list** (`sw26`, `sw29`), added to [what was measured before](a-listboxs-scroll-event.md#what-letters-and-digits-typed-into-a-list-find-sorted-or-not-2026-12-23-8139-make-native-and-p-code-sp6):

- **A letter that finds nothing is forgotten, and the ones before it stay.** With Apex, apple and avocado, `a`, `z`, `v` finds Apex, nothing, avocado: `v` is looked
  for as `av`. So is it after `a`, `z`, `z`.
- **The same letter again goes on only where it's the only one so far.** With aardvark in the list `a`, `a`, `a` finds aardvark, aardvark, and nothing: `aa` was found,
  so the third looks for `aaa`.
- **Backspace** looks once more for what's typed so far, with a Click, and then takes its last letter back.
- **The search ends** after two seconds, after Esc, after a key that moves the item, and when the focus leaves, for a moment too. `a`, Down, `v` finds nothing, and so does `a`, Down, Up, `v`.
- **Nothing else ends it** (`sw36`, `sw37`): not Up or Home on the first item, which move nothing, nor Insert, Delete, Enter, F9, Caps Lock, Ctrl+R or a blank; not `ListIndex = 3`,
  `AddItem`, `RemoveItem` or `Clear` and a new list from code; not a click on another item. In a list with `MultiSelect` Down doesn't end it either. The obvious guess, that
  each key which isn't a letter starts afresh, was ours too.
- These fit all 49 of the random cases with a sorted list whose KeyPress takes no letter away.
- **A blank and a sign are letters like the others:** `-` finds `-dash`, a blank ` space`, `.` `.net`.

**In a list with `MultiSelect = 2`** Space chooses the item with the focus where none is chosen. Shift with a move, and none chosen, chooses none, and still raises Click.

**Signs** (`sw29`): the twelve keys 186 to 192 and 219 to 223, alone, `>` and `_` with Shift, and Ctrl with `[`, `]` and a backslash, raise KeyDown, KeyPress and KeyUp in a CommandButton,
a CheckBox, an OptionButton, a PictureBox, a scroll bar, a ListBox, the three combo boxes and on a form without controls, all as in a TextBox. KeyAscii is 27, 29 and 28 for
the last three. Ctrl with a dot raises no KeyPress.

**Ctrl and Shift together** (`sw32`) raise KeyDown and KeyUp with Shift 3 in a TextBox with one line and with several, a ListBox and a Dropdown Combo, for 44 of the 45 keys tried. `0` raised only KeyUp; Windows
may take that one for itself. Letters raise KeyPress 1 to 26 too. Ctrl+Shift+Delete and Ctrl+Shift+Backspace do nothing, and the latter raises no KeyPress.

**Every key with two and with all three of Shift, Ctrl and Alt** (#9082, 688 steps in a TextBox with `abc` and the caret at 1, sent with `keybd_event`, native and p-code alike, British
keyboard): letters, digits, F1 to F9, F11 and F12, the arrows and their neighbours, the number pad and the signs.

| Held | KeyDown and KeyUp | KeyPress |
|---|---|---|
| Ctrl+Shift, 3 | all, but for `0`: only KeyUp | letters 1 to 26, Ctrl+Shift+6 30, with `-` 31, and with the key beside Enter 0. None for Enter, Backspace, Space and the other signs |
| Ctrl+Alt, 6 | all | what AltGr types: 225, 233, 237, 243 and 250 for a, e, i, o and u, 128 for 4 |
| Shift+Alt, 5 | all | none; with the number pad 63 after KeyUp, from Windows' own Alt codes |
| all three, 7 | all | AltGr's capitals |

F10, NumLock and Esc weren't asked, nor Tab, Space and F4 with Alt, which Windows takes. HexIDE raises no KeyPress 0 and leaves Alt codes to the system.

## Text typed into a combo box, and its list (2026-12-26, #9060, `/make`, native, SP6, real keys)

**Nothing chosen, or an item chosen before the typing; either way typed text makes `ListIndex` -1.** The items: banana, apple, avocado, Apex, cherry, zebra, 42, apple pie, kiwi.

| Typed | Then | Click | Text, ListIndex |
|---|---|---|---|
| `z` | Down, or Up | 5 | zebra, 5. The next Down goes to 6, the next Up to 4 |
| `z` | Page Down | 8 | kiwi, 8 |
| `apple` | Down, or Up | 1 | apple, 1 |
| `q`, which begins no item | Down, or Up | 0 | banana, 0 |
| `z` | F4 | none, only DropDown | zebra, 5, all selected |
| `q` | F4 | none, only DropDown | `q`, -1, the caret after it |
| F4, then `z` | Down | 5 | zebra, 5 |
| F4, then `z` | Enter, Esc or Tab | none | zebra, and the ListIndex from before, 4 or -1 |
| F4, then `bb`, which begins none | Enter | none | `bb`, and the ListIndex from before, 4 |
| F4, then `z` | F4, or Alt+Up | -1 | **nothing, -1** |
| `z`, the list closed | Enter, or Tab | none | `z`, -1 |

**A combo box has a place in its list, also while no item is chosen** (`sw36`, `sw37`, `sw39`). The first arrow chooses the item at that place, up or down, and a page key and a letter
start from it. A ListBox without `MultiSelect` has one too, sorted or not, and Space chooses its item.

| What happens | The place |
|---|---|
| an item is chosen, by hand or by `ListIndex = 3` | that item. It stays there after `ListIndex = -1` |
| somebody changes the text, or `SelText` does | the first item that begins with it, whatever its case, or item 0 |
| `Text = "cherry"` from code, or in the form file | **stays where it was.** So Down goes to item 0 in a box that was just filled, and to `z`'s item after somebody typed `z` |
| `Change` changes the text or the list | what fits the text after `Change`, as with a list filled there |
| `RemoveItem` of an item above it, or of its own, while that's chosen | one less |
| `RemoveItem` of an item above it while none is chosen | stays, so it's another item now |
| `AddItem` above it | stays, so it's another item now |
| `Clear` | 0 |
| the list opens | the first item that begins with the text, or item 0; in a Dropdown List with none chosen item 0 |

- **The list's opening looks for the text itself,** whoever put it there: `Text = "che"` from code and then F4 or a click on the button makes it `cherry`, all selected. So it does as a key closes
  the list, and in a [Locked](a-comboboxs-keys-and-wheel-locked-and-with-nothing-chosen.md) box too.
- **A click on the button leaves what's selected in the text** where the box has the focus.
- **Closing the list by a key selects all of an item's text,** wherever the caret was.
- **Measured, but not explained:** a Dropdown List with `ListIndex = 3: ListIndex = -1`, opened with F4, and then Down. It chose item 0 in one run (`sw39`) and item 2 in another (`sw37`). The mouse
  pointer may have lain over the list in one of them.
- **Once a Dropdown List has opened with none chosen, a letter looks from its start:** in apple, Banana, cherry, apricot F4, Enter and `a` choose apple, where `a` alone, in a list just filled, chooses
  apricot (one of the random cases).
- **Not copied:** the ListIndex that stays at another item than the text's, and the text that F4 empties. HexIDE's ListIndex goes with the text, and F4 closes the list as
  Enter does.

**Probes:** `sw26`, `sw29`, `sw30`, `sw36`, `sw37`, `sw39`, `sw40`.

## A caret and a selection by keys (2026-12-26, #9058, #9061, `/make`, native, SP6, real keys)

- **With one line, Up goes a letter to the left and Down one to the right,** with Shift and Ctrl as Left and Right do. Page Up and Page Down do nothing, and what's
  selected stays selected.
- **Left and Right go on from the caret, not from the selection's edge.** `abc`, Shift+Home and then Right: the caret is at 1. Shift+Right twice from the start and
  then Left: at 1. `SelStart = 4`, `SelLength = 3` and then Left: at 6.
- **After Home or End the next arrow starts there,** whatever was selected before.
- **Ctrl+A selects nothing.** HexIDE selects all, and keeps that.
- **Alt with an arrow** does nothing in a TextBox.

**Ctrl+Left and Ctrl+Right** (#9066). `foo.bar, baz  qux-1 (a) x_y`, from the start: 9, 14, 18, 20, 24, 27, and back over the same places.

- **They stop at the start of a word, at each end of a line and at both ends of the text.** A word begins after a blank or a tab, and after a hyphen: `a-b` is two. A dot, a comma, a
  colon, a bracket, an underscore, an apostrophe and most other signs are part of the word.
- **A few signs part words:** before `\` and `+`, before and after an em dash, after an en dash, and after `!`, `?` and `|` where a letter follows. A hyphen between two digits has a stop before it as
  well: `1-2` stops at 1 and 2.
- **From among blanks Ctrl+Right passes the next word by:** from the start of `  two  lead` it goes to `lead`. HexIDE stops at the next word.
- **With Shift** the same places, and the selection goes there from where it began.
- **Ctrl+Up and Ctrl+Down** do nothing in a box with `MultiLine`, with Shift too.
- **Ctrl+Delete** deletes to the end of the line, and at the end of a line nothing. HexIDE deletes a word. **Ctrl+Backspace** puts a character 127 in the text; HexIDE deletes a word.

**Page Up and Page Down in a box with `MultiLine`** (#9066). The view goes on by the lines it shows less one, as far as there are lines, and the caret goes along by as many, to the
same place in its line. 13 lines, four shown, the caret in line 2: lines 5, 8, 11, and then it stays; back up 8, 5, 2 and it stays. With the caret in the last line and the view at the end,
Page Down does nothing. With Shift the selection goes along. With Ctrl they do nothing.

**Up and Down in a box with `MultiLine`** go to the place nearest below or above the caret, each time anew: down over a short line and on, the caret stays that far left. HexIDE goes back to the
column it came from.

**Probes:** `sw25`, 11 rows of keys each in a TextBox with one line, one with several, and a Dropdown Combo; `sw28`, `sw30`, `sw31` and `sw35`.

## Space on a button, and a handler that hides, disables or leaves it (2026-12-28, #9108, `/make`, native and p-code, SP6)

A CheckBox and a CommandButton with the focus, Space down and up. First with posted messages, native and p-code, then with real keys, native: tapped, held for 60 ms and held for
250 ms. All alike.

| Handler | `Visible = False` | `Enabled = False` | `other.SetFocus` |
|---|---|---|---|
| KeyDown | KeyPress, KeyUp, **Click** | KeyPress, **no Click**; the next control hears the KeyUp | KeyPress, KeyUp, **Click, and the focus is back on the button** |
| KeyPress | **Click at once**; the next control hears the KeyUp | the same | the same |
| KeyUp | Click after it | the same | the same |

- **The CheckBox is ticked wherever a Click comes.**
- KeyDown with SetFocus, in full: KeyDown, KeyPress, LostFocus, the other's GotFocus and LostFocus, GotFocus, KeyUp, Click.
- With `Visible = False` in KeyDown the focus goes to the next control and back again too, before the KeyUp.
- An OptionButton that isn't chosen yet does the same. One that is chosen has no Click.

**Space held down, and then something else,** with real keys:

| Then | |
|---|---|
| Tab, or an arrow key | Click at once, then LostFocus. The next control hears the KeyUp |
| Shift+Tab | no Click, the focus goes back. The Shift key alone ends it |
| a click into another control | no Click, and the focus stays: the mouse click is lost |
| a click on the form, Escape, a letter | no Click |
| Enter | a CheckBox: no Click. A CommandButton: Click at once, and another when Space goes up |
| held until it repeats | KeyDown and KeyPress each time, one Click at the end |

**Space tapped, and up again before its KeyDown is through** (2026-12-29, with real keys, native). The same for a CommandButton, a CheckBox and an OptionButton that isn't chosen.

| KeyDown | The key goes up | |
|---|---|---|
| 0.3 s of `DoEvents`, with or without `KeyCode = 0` after it | inside it | KeyPress, KeyUp, **no Click** |
| 0.2 s of `DoEvents` | after it | KeyPress, KeyUp, Click |
| `KeyCode = 0` | before it begins: a loop of the program's own works for 0.4 s between one `DoEvents` and the next | KeyPress, KeyUp, **no Click** |
| nothing | the same | KeyPress, KeyUp, Click |
| `other.SetFocus` | the same | KeyPress, the button's LostFocus, the other's GotFocus and LostFocus, the button's GotFocus, KeyUp, Click |

In KeyUp, `DoEvents` or 200 ms of waiting changes nothing. HexIDE does the same as the table, but in the last row the four focus events come after the KeyUp.

HexIDE raises no KeyUp for a button that KeyDown has hidden, since a control that can't be seen can't have the focus there. The second table isn't built.

**The other controls,** with posted messages: a ListBox, a FileListBox, a combo box, a scroll bar and a TextBox do their own work on the key wherever KeyDown hides, disables or leaves them,
and KeyUp then goes to the control that has the focus.

**F4 on a combo box** raises DropDown even so, but the list is closed at the end. The same where DropDown itself hides, disables or leaves the box; after a `Clear` or an `AddItem` there it
stays open. A program without the focus, run in the background, had said that the list stays open: that holds only where no window has the focus. A DriveListBox leaves its list open in all of these.
HexIDE raises no DropDown for a box that KeyDown has disabled or hidden, and closes a DriveListBox's list as a combo box's.

The 210 rows are in `TestData/OwnWorkAfterHandlers/vb6.txt`.
