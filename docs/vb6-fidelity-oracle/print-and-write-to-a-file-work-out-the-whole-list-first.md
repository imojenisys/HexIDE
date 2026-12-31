## `Print #` and `Write #` work out the whole list before they write (2026-12-29, `/make`, native and p-code, SP6)

**The question.** `Print #1, "a"; 1 / z; 7` with `z` at 0 raises 11. Is the `a` in the file by then? And `Write #1, obj` puts the object's default value in quotes: whatever its type?

**The probe.** 170 rows, each statement once as `Print #` with semicolons and once as `Write #` with commas. A trace notes which functions and `Property Get`s ran, in order, and the file is read back afterwards. `m` is a class whose default member `Value`, a Currency, stands at 12.5. 40 more rows write a second line after an error, and 52 have a function later in the list that changes something earlier. Native and p-code gave the same in all of them.

### Two steps

1. **Every item is worked out, from left to right,** the numbers in `Spc(n)` and `Tab(n)` too. An object stays an object. An error here means that nothing is written.
2. **Then the items are written one after the other,** and an object's default member is read when its turn comes. An error here leaves what stood before it.

| Statement | In the file | Error | Trace |
|---|---|---|---|
| `Print #1, "a"; 1 / z; 7` | **nothing** | 11 | |
| `Print #1, "a"; m; 1 / z` | **nothing** | 11 | `Value` isn't read |
| `Print #1, "a"; Spc(1 / z); 7` | nothing | 11 | |
| `Print #1, m; FSet(m)`, where `FSet` sets `m.Value` to 99 and gives 1 | ` 99  1 ` | | `FSet`, then `Value` |
| `Print #1, m; Fn(1); Fn(2)` | ` 12.5  1  2 ` | | both functions, then `Value` |
| `Print #1, "a"; p; 7`, `p` without a default member | `a` | 438 | |
| **`Print #1, "a"; (p); 7`** | **nothing** | 438 | |
| `Print #1, "a"; bad; 7`, whose default raises 1234 | `a` | 1234 | |
| `Print #1, "a"; (bad); 7` | nothing | 1234 | |

`Write #` does the same in every row, with its comma: `"a",` and the error.

- **In parentheses an object is a value,** so its default member is read in step 1. (discriminating: `p` and `(p)` raise the same error and leave a different file.)
- **A function in the list that prints to the same file writes first:** `Print #1, "a"; PrintsB(); "c"` puts the line `b` before the line `a 1 c`.
- **After an error in step 2 there's no line break.** A `Write #1, "z"` that follows goes on in the same line: `"a","z"`.
- **Variables are read after all the functions have run.** `Print #1, gI; SetsGI()`, with `gI` at 1 and a function that sets it to 9 and gives 1, writes ` 9  1 `. That held for a Long, a String, a Double, a Boolean, a Variant, an array's element, a Type's field and `Text1`.

### What `Write #` puts in quotes

The obvious reading of `"12.5"`, "an object's default value is always in quotes", is too wide:

| The default member gives | `Write #1, 1, g, 2` |
|---|---|
| a number, of any type | its text in quotes: `1,"5",2`, `".25"`, `"-.5"`, `"1E-20"`, `"1E+20"` |
| a String | in quotes, as ever: `"q""r"`, `""` |
| **True or False, Null, an Error, a Date** | **without quotes:** `#FALSE#`, `#NULL#`, `#ERROR 5#`, `#2000-01-02 03:04:05#` |
| Empty | nothing between the commas |
| another object, whatever it is, or Nothing | `1,` and error 13 |

`Print #` has error 13 for another object as well. It writes the values as it writes a Variant: ` 5 `, ` 2.5 `, `Null`, and ` 0.5 ` for the Decimal 0.5.

### Objects of VB6's own

| Item | `Print #` | `Write #` |
|---|---|---|
| `Form1.Text1`, `Check1`, `Option1`, `Label1` in one list | `t1 0 FalseL1` | `"t1","0",#FALSE#,"L1"` |
| `Form1.Command1` | `False` | `#FALSE#` |
| `Form1.List1` with nothing selected | nothing, no error | `""` |
| `Err`; `Form1.Font` | ` 0 `; `MS Sans Serif` | `"0"`; `"MS Sans Serif"` |
| `Form1`, `Form1.Controls`, a Collection | 450 | 450 |
| `Nothing`, or a variable that is Nothing | 91 | 91 |

`(c)` with a Collection doesn't compile: "Argument not optional".

[The same statements with an object from nine places](print-and-write-an-object-to-a-file.md) have a page of their own.

**Not measured:** a form's `Print`; `Debug.Print` is [below](#debugprint-works-out-its-list-the-same-way-2026-12-31-the-ides-immediate-window-and-print--in-the-ide-native-and-as-p-code-sp6); a file opened For Random or Binary.

### When Spc and Tab read an object's default member (2026-12-30, #9233, `/make`, native and p-code, SP6)

**The question.** In `Print #1, "x"; Spc(o); f()`, with `o` an object whose default member gives 3: is that member read before `f` runs, after it, or as the spaces are written?

**The probe:** 69 rows, VB6 SP6, native and p-code alike, each once as `Print #` and once as `Write #`. The functions and the default members wrote down when they ran, and the file was read back.

| Statement, `o` and `p` As Object, `u` a Variant with one | Order | In the file |
|---|---|---|
| `Print #1, e(); Spc(o); f()` | e, **o**, f | `e   f` |
| `Print #1, Spc(o); f(); Spc(p); g()` | o, f, p, g | |
| `Print #1, "x"; Tab(o); f()` | **o**, f | |
| `Print #1, "x"; Spc(u); f()` | f, **u** | `x    f` |
| `Print #1, e(); o; f(); p` | e, f, o, p | |
| `Print #1, o; Spc(p); f()` | p, f, o | |
| `o`'s default member gives "a": `"x"; Spc(o); f()` | o, f, then 13 | nothing |
| `o` without a default member: `"x"; Spc(o); f()` | 438, `f` doesn't run | nothing |
| `"x"; Spc(v); f()`, `v` a Variant with Nothing | f, then 91 | nothing |
| `"x"; Spc("a"); f()`; Null; 100000 | f, then 13; 94; 6 | nothing |

- **An object in `Spc` or `Tab` declared As Object is read in step 1, at its place among the calls.** One in a Variant is read after the last call. (discriminating: `Spc(o)` and `Spc(u)` with the same object; rules out one rule for both)
- **The counts are turned into numbers after the last call and before anything is written.** So an error there leaves the file empty, also for the items in front.
- An object that's an item is read as it's written, as above.

## `Debug.Print` works out its list the same way (2026-12-31, the IDE's Immediate window, and `Print #` in the IDE, native and as p-code, SP6)

**The question.** `Debug.Print (p = 0), p.Type` with a new StdPicture: its `Type` is -1 the first time something is read of it, and 0 after that ([a page of its own](new-stdpicture-extracticon-and-a-saved-icon.md)). So the line shows which item is worked out first (asked by hexide-read).

**From left to right, as with `Print #`.** 13 lists, each with `Dim p As New StdPicture` and with `Set p = New StdPicture`; `Debug.Print` and `Print #1` gave the same in all 26:

| List | Prints |
|---|---|
| `(p = 0), p.Type`, also with `;` and with `CStr` | True 0 |
| `p.Type, (p = 0)`; `(p.Type), (p = 0)` | -1 True |
| `p.Type, p.Type` | -1 0 |
| `"a", p.Type, (p = 0), p.Type` | a -1 True 0 |
| `p.Handle, p.Type`; `p.Type, p.Handle` | 0 0; -1 0 |
| **`p, p.Type`** | **0 -1**: a bare object is read when its turn to be printed comes, after all the rest |
| `p.Type, p` | -1 0 |

A joined text, `(p = 0) & " " & p.Type`, goes from left to right as well.
