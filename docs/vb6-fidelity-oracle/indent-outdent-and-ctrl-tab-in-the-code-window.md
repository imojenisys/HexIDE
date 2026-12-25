## Indent, Outdent and Ctrl+Tab in the code window (2026-11-21, #709, design-time, IDE, SP6)

**The question.** Which keys indent and outdent in VB6's code window, and what does each do with and without a
selection? HexIDE bound Indent to Ctrl+Tab, and its Documents switcher took that key first (#709). The issue's mapping,
Indent on Tab and Outdent on Shift+Tab, was from memory.

**The obvious guess, Ctrl+Tab for Indent, was HexIDE's. In VB6, Ctrl+Tab moves to the next window.** Tab is Indent,
and Shift+Tab is Outdent.

### The probe

VB6's IDE, SP6 (VB6.EXE 6.00.9782), in the console session of a clone of the oracle guest, driven through the agent
with SendKeys. The editor options were the guest's own, and were not read. Each case started a fresh vb6.exe on a
Standard EXE project whose module was this:

```vb
Attribute VB_Name = "Module1"
Option Explicit

Sub Main()
    Dim a As Long
    a = 1
    a = 2
End Sub
```

Down 3 and Home put the caret on the `Dim` line, at its first character, column 5: Home goes to the first character
that isn't a space. After the keys under test, Ctrl+A and Ctrl+C copied the module.

| Keys | What changed |
|---|---|
| Tab, nothing selected | the `Dim` line now starts at column 9: four spaces went in at the caret |
| Shift+Down twice, then Tab | `Dim a As Long`, `a = 1` and `a = 2` each moved right by four spaces |
| Shift+Down twice, then Shift+Tab | the same three lines each moved left by four spaces, to column 1 |
| End, then Shift+Tab, nothing selected | nothing |
| Shift+Down twice, then Ctrl+Tab, with Form1's designer also open | the active window went from `Module1 (Code)` to `Form1 (Form)`. A second Ctrl+Tab went back. The text didn't change |

The selection in the second and third rows ran from column 5 of the `Dim` line to column 5 of the `a = 2` line. So a
line the selection only reaches into is indented with the rest.

**The Edit menu** lists `Indent` with `Tab` and `Outdent` with `Shift+Tab`, as a screenshot shows.

### Readings

- **Tab and Shift+Tab are Indent and Outdent.** With a selection, each moves every line the selection touches by one
  indent.
- **Ctrl+Tab switches between the IDE's windows, as in other MDI applications.** It doesn't indent.
- **The first row can't tell typing at the caret from indenting the line.** The caret was at the line's first
  character, where both give the same text.

**Not measured:**
- Tab in the middle of a line's text;
- a selection within one line;
- Indent and Outdent from the Edit menu;
- the Tab Width option's value, which the four spaces suggest is 4.

**In HexIDE.** #709 tracks the keys.

## What one Undo takes back in the code window (2026-12-25, #8549, design-time, IDE, SP6)

**The question.** How much typing does one Ctrl+Z take back? HexIDE's code window takes back one letter.

**The probe** (hexide-docs). A module holding `Sub Main()`, `Debug.Print 1` and `End Sub`, opened in a fresh `vb6.exe` on
the Win10 guest's console. The caret went to the end with Ctrl+End, onto an empty line. The text was typed with real keys,
then Ctrl+Z, and the whole window was copied after each.

| Typed | After one Ctrl+Z | After a second | After a third |
|---|---|---|---|
| `' note` | all of it gone | no change | |
| `' one two three` | all of it gone | no change | |
| `' one`, 2.5 seconds' wait, ` two` | all of it gone, both parts | no change | |
| `' one`, Enter, `' two` | `' two` gone; `' one` and an empty line left | `' one` and its line break gone | no change |

**What it shows.**
- **A run of typing on one line is one step.** Spaces don't end it, and nor does a pause. (discriminating: the 2.5
  seconds' wait; rules out steps by time)
- **Enter ends the step,** so each line typed goes by itself. The line break went together with the line before it.

**What it overturned.** The obvious guess was a step a letter, or a step a word as in later editors.

**In HexIDE** (main 1dad63d10): typing `' note` and pressing Undo leaves `' not`.

**Not measured:** typing in the middle of a line, typing after the caret has moved, Backspace and Delete, a paste, and what
Redo brings back in one press.
