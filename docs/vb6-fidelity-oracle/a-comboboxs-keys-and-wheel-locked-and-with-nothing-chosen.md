## A ComboBox's keys and wheel: Locked, with nothing chosen, and at the ends (2026-12-27, native and p-code, SP6)

**The question.** Which events does a combo box raise for the mouse wheel and for the keys, what does `Locked` take away, and which item does the first arrow key choose when `ListIndex` is -1?

**The probe.** Six combo boxes with six items, one of each Style, unlocked and `Locked`. Real key strokes, wheel turns and mouse clicks, each from `ListIndex` 1 where the row says nothing else. 179 rows, the same in both builds. A second program did the rows with nothing chosen, 140 of them. 480 cases of random keys on lists, combo boxes and text boxes, answered twice alike, agree with every rule here.

### Locked

| | Style 0 and 2, not Locked | Locked, any Style |
|---|---|---|
| Down, Up, PgDn, PgUp | KeyDown, Click, KeyUp | **KeyUp only**; the item stays |
| Home, End, Left, Right | KeyDown, KeyUp; Style 2 also moves, with Click | KeyDown, KeyUp; the item stays |
| Enter | KeyDown, KeyPress 13, KeyUp | the same; **Style 2: KeyPress 13 and KeyUp, no KeyDown** |
| Esc | KeyDown, KeyPress 27, KeyUp | the same |
| A letter, Space | KeyDown, KeyPress, then Change (Style 0) or Click (Style 2), KeyUp | KeyDown, KeyPress, KeyUp; nothing changes |
| F4, Alt+Down | KeyDown, DropDown, KeyUp: **the list opens** | the same: **the list opens** |
| A click on the arrow | DropDown | the same |
| Then a click on an item | Click, and the list closes | **nothing: the list stays open** |
| The wheel | see below | nothing |

- **`Locked` doesn't keep the list shut.** The user may look at it and not choose.
- **The four keys that would move the item have no KeyDown in a Locked box,** also with the list open, and only KeyUp tells of them. (discriminating: Home and End, which do have one, also in Style 2, where they'd move the item as well; and Alt+Down, which is a Down with Alt and has its KeyDown)

- **Code changes a Locked box as any other** (`sw35`): `Text`, `SelText`, `ListIndex`, `AddItem` and `RemoveItem`, with their events. `Locked` reads as a Boolean, 2 sets True, `"abc"` is error 13
  and `Null` 94.
- **The clipboard's keys** change nothing in it (`sw33`).
- **Its opening list completes a text of code's** (`sw37`): `Text = "che"` and F4 make it `cherry`, as in one that isn't Locked.

- **Space in a Locked Dropdown List with nothing chosen** puts the first item in, without a Click (2 of 2 in the random cases). It's the one key that gets round `Locked`, and HexIDE doesn't copy
  it.

### The wheel

| Not Locked, Style 0 and 2 | Events |
|---|---|
| one notch down, from 1 | **KeyDown 40**, Click; `ListIndex` 2 |
| one notch up, from 1 | **KeyDown 38**, Click; `ListIndex` 0 |
| two notches in one message | KeyDown 40, Click, KeyDown 40, Click |
| a third of a notch | nothing; the third such turn moves by one |
| down on the last item, up on the first | KeyDown only |
| down, and the handler sets `KeyCode = 0` | KeyDown; **the item stays** |
| with the list open | nothing |

- **A wheel turn is a KeyDown without a KeyUp.** A program that counts on a KeyUp for each KeyDown doesn't get one.
- **Style 1 and Locked boxes raise nothing** and don't move.
- **The box under the mouse gets the wheel,** whether or not it has the focus. That's a setting of Windows 10, on by default.

### Nothing chosen

`ListIndex` is -1, and then one key or one notch:

| Before | Down, Up, wheel down, wheel up | PgDn | PgUp | Down twice |
|---|---|---|---|---|
| filled afresh | 0 | 5 | 0 | 1 |
| `ListIndex` 2, then -1 | **2** | 5 | 0 | 3 |
| `ListIndex` 5, then -1 | **5** | 5 | 0 | 5 |
| 3 by keys, then -1 | **3** | 5 | 0 | 4 |
| `ListIndex` 3, then `RemoveItem 3` | **2** | 4 | 0 | 3 |
| Style 0: `ListIndex` 3, then `Text = "zz"` | **3** | 5 | 0 | 4 |

**A combo box remembers the item that was chosen last. The first arrow key, up or down, chooses that one again and doesn't move.** Without one it's the first item. `Clear` forgets it. (discriminating: Up and Down give the same item) So a program that sets `ListIndex = -1` to empty the box, and whose user then presses Down, gets the old item back, not the first.

In Style 1 it's the same for the keys. PgDn there goes by the lines one sees: 3 from a list filled afresh, in a box with four lines. PgUp gave 2 after 5, else 0.

### Not measured

A real touchpad, the wheel with Ctrl or Shift, and sorted boxes with nothing chosen. A text typed before the first arrow key is in
[Text typed into a combo box, and its list](key-events-keydown-keypress-and-keyup.md#text-typed-into-a-combo-box-and-its-list-2026-12-26-9060-make-native-sp6-real-keys).
