## The name VB6's designer gives a new control (2026-10-23, #540, design-time, IDE, release build)

**The question.** HexIDE named the first CommandButton on a form Command0, and a pasted control took its number from
the count of controls on the canvas. The common recollection is that VB6 starts at 1, and #929's probe saw Command1.
Still open: whether VB6 fills a gap or counts on from the highest number, whether a number freed by a delete comes
back, and whether a paste follows the same rule.

**The probe.** A form saved holding Command1, Command3 and Text5, opened in VB6's IDE. Each step below was saved, and
the names are VB6's file. To add a control, I clicked an empty part of the form, then double-clicked the tool. To
paste, I selected the control, used Edit > Copy and Edit > Paste, and answered **No** to "You already have a control
named 'Command3'. Do you want to create a control array?".

| Form before | Step | New name |
|---|---|---|
| Command1, Command3, Text5 | add a CommandButton | **Command2** |
| Command1, Command2, Command3, Text5 | add a TextBox | **Text1** |
| Command1, Command3, Text5 | paste Command3 | **Command2**, caption still "Command3" |
| Command1, Command2, Command3, Text5 | paste Text5 | **Text1**, Text still "Text5" |
| Command1, Command2, Command3, Text1, Text5, after Command4 was pasted and deleted | add a CommandButton | **Command4** |
| Command1, Command3, Text5, after Command2 was added and deleted | add a CommandButton | **Command2** |

**What it shows:**
- **A new or pasted control takes its class's prefix and the lowest number from 1 that no control on the form has.**
  It fills a gap a file left (Command2 beside Command1 and Command3), and it does not count on from the highest
  number (Text1 beside Text5).
- **A number freed by a delete comes back**, in the middle (Command2) and at the top (Command4). So VB6 doesn't keep a
  per-session counter, which would have given Command5. The name depends only on what is on the form.
- **A paste answered No follows the same rule, and keeps the copied caption or text.** Only the name is new.

**In HexIDE (#540):**
- Both routes now name a control the same way, from 1. A new control used to start at 0, and a paste at the number of
  controls on the canvas.
- A name a preserved control holds still counts as taken (#854).
- HexIDE's paste never asks the array question. It does what VB6's No does.

**Not measured:**
- A paste answered **Yes**, several controls at once and a gap in the indexes: measured since, [in the next section](#pasting-a-control-whose-name-is-taken-2027-01-01-8661-ide-sp6).

## Pasting a control whose name is taken (2027-01-01, #8661, IDE, SP6)

**The question.** On a paste VB6 asks "You already have a control named 'Command1'.  Do you want to create a control array?". What if the name is an array already, with several controls at once, with a Frame and what it holds, and on another form?

**The probe:** VB6 SP6 (6.00.9782), 21 projects, each opened anew: a control selected with a click or Ctrl+A, Ctrl+C, a click on an empty place of the form, Ctrl+V, the boxes read and answered, Ctrl+S, and the saved form read.

| On the form | Copied | VB6 asks | Saved |
|---|---|---|---|
| `Command1`, answered Yes | it | the question | the old one gets Index 0, the new one 1 |
| `Command1(0)` and `(1)` | `(1)`, pasted twice | **nothing** | `(2)` and `(3)` |
| `Command1(0)` and `(5)` | `(0)`, pasted twice | nothing | **`(1)` and `(2)`** |
| `Command1(3)` alone | it | nothing | **`(0)`** |
| `Command1` and `Text1` | both | **the question for each,** Command1 first | each as it was answered: Yes and No in any mixture |
| `Command1(0)` and `(1)` | both | nothing | `(2)` and `(3)` |
| `Frame1` with `Command1` in it | the Frame | the question for the Frame, **then for the button in it** | the new button in the new Frame, each as it was answered |
| `Command1` and `Command2`, answered No | `Command1` | the question | `Command3`, caption still "Command1" |
| `Command1`, cut | | nothing | `Command1` |
| `Command1(2)`, cut, with `(4)` left | | nothing | `Command1(2)` again |

**Onto a second form:**

| `Form2` has | Pasted `Command1`, a CommandButton |
|---|---|
| no `Command1` | `Command1`, no question |
| no `Command1`, and the copy is `Command1(2)` | `Command1(2)`: **it keeps its index** |
| a CommandButton `Command1` | the question; Yes makes `(0)` and `(1)` |
| **a TextBox `Command1`** | no question: "'Command1' is a control name", then "Error loading '&lt;CLIPBOARD&gt;'.  A control could not be loaded due to load error.  Continue?". After Yes there's **a PictureBox `Picture1`** in its place, and what else was copied comes as usual |
| a TextBox `Command1(0)` | "Control must be same type as rest of array", and nothing is pasted |

- **An array's element gets the lowest index that's free,** on the form it came from. (discriminating: 0 and 5, which gives 1)
- **The question comes once for each control,** in the order of their TabIndex where that was seen, and for those in a container after the container.
- A copy keeps the caption and the text, whatever it's called. Copied together, the controls keep their places to each other; the group's top left corner goes to 0, 0.
