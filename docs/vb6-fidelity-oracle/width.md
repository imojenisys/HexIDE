## Width # (2026-10-28, #2554)

Measured on vb6.exe SP6, every probe built native and as p-code, which logged the same lines. Each probe is a Standard EXE `Sub Main` under `On Error Resume Next`, logging each statement with `Err.Number`; `Show(v)` logs a value as `[value] TypeName/VarType`.

**What the rows say:**
- The width is converted as CInt converts: 3.6 is 4, 3.4 is 3, **4.5 is 4 and 5.5 is 6**. A numeric String is taken. 0 means no limit. 0 to 255 are taken; **256 and -1 are 5.** A file number not open is 52. A Binary or Input file takes it without error (its effect there is unmeasured).
- **`Print #` breaks the line before an item that would pass the width**, so at 5, `"ab"; "cd"; "ef"` writes `abcd` and then `ef`.
- **An item longer than the width is written whole**, on a line of its own if anything is before it: `"abcdefghijkl"` stays one line, and `"abcdefg"; "h"` is `abcdefg`, then `h`.
- A number's leading and trailing spaces count: `1; 2; 3` at 5 writes ` 1 `, ` 2 ` and ` 3 ` on three lines.
- A comma's move to the next print zone, past the width, breaks the line: `"abc", "de"` is `abc`, then `de`. `"a"; Tab(4); "b"` stays within it. The whole rule is at the end of this page.
- A trailing `;` carries the column into the next `Print #`: `"abc";` then `"de"` is `abcde`.
- **`Write #` is not wrapped:** `Write #1, "abcdefghij", 123` is one line at width 5.

In the file dumps, `<CRLF>` stands for the line break.

```
Width #1, 5 err 0
Width #1, 0 err 0
Width #1, 255 err 0
Width #1, 256 err 5
Width #1, -1 err 5
Width #1, 3.6 err 0
Width #1, a String 4 err 0
Width #9, 5, not open err 52
file err 0 [abcdefghijkl<CRLF>ab<CRLF>cdefg<CRLF> 12345678 <CRLF>abc<CRLF>de<CRLF>"abcdefghij",123<CRLF>abcdefghijkl<CRLF>abcdefgh<CRLF>abcdefgh<CRLF>]
Width #2, 5 on a Binary file err 0
Width #3, 5 on an Input file err 0
width: done
```

```
file err 0 [abcd<CRLF>ef<CRLF> 1 <CRLF> 2 <CRLF> 3 <CRLF>abcde<CRLF>abcde<CRLF>f<CRLF>a  b<CRLF>abcdefg<CRLF>h<CRLF>abcd<CRLF>abc<CRLF>ab<CRLF>cde<CRLF>abcdef<CRLF>]
width2: done
```

The second probe, whose file is the dump above:

```vb
Sub Main()
    Dim v As Variant, b As Byte, s As String, f As String, f2 As String
    On Error Resume Next
    f = App.Path & "\w.txt"
    Open f For Output As #1
    Width #1, 5
    Print #1, "ab"; "cd"; "ef"
    Print #1, 1; 2; 3
    Print #1, "abc";
    Print #1, "de"
    Print #1, "abcde"; "f"
    Print #1, "a"; Tab(4); "b"
    Print #1, "abcdefg"; "h"
    Width #1, 3.6
    Print #1, "ab"; "cd"
    Width #1, 3.4
    Print #1, "ab"; "c"
    Width #1, 4.5
    Print #1, "ab"; "cde"
    Width #1, 5.5
    Print #1, "abc"; "def"
    Close #1
    Err.Clear: s = Dump(f): L "file err " & Err.Number & " [" & s & "]"
    L "width2: done"
End Sub
```

### `Tab`, `Spc` and commas past the width (2026-12-30)

499 rows, native and p-code alike: `Tab(n)` and `Spc(n)` with n up to 300 behind texts of several lengths, commas and `Tab` without a number at 15 widths, and 400 random chains of all of them with and without a last `;`. A script with the rule below gets every row. `c` is how many characters stand in the line, `w` the width.

| Item | |
|---|---|
| `Tab(n)` | n below 1 is 1, and **n is taken modulo w:** `((n - 1) Mod w) + 1`. If the line is past that column, a new line first; then spaces up to it |
| `Spc(n)` | **n is taken modulo w.** If c + n is beyond w, a new line, and in it only `n - (w - c)` spaces, those that didn't fit |
| a comma, or `Tab` without a number | from c = 0 always 14 spaces, also where w is below 14. Otherwise to the next zone if its 14 characters fit whole, that is up to `zone + 14 <= w`, else a new line without spaces |
| a text | a new line first if it doesn't fit and c isn't 0 |

In the dumps a dot is a space and `/` a line's end:

| Three characters before, width 5 | |
|---|---|
| `Tab(n); "x"`, n = 1, 2, 4, 5, 6, 13, 27, 124, 300 | `aaa/x` `aaa/.x` `aaax` `aaa.x` `aaa/x` `aaa/..x` `aaa/.x` `aaax` `aaa.x` |
| `Spc(n); "x"`, n = 0, 1, 2, 4, 5, 7, 13, 124 | `aaax` `aaa.x` `aaa../x` `aaa/..x` `aaax` `aaa../x` `aaa/.x` `aaa/..x` |

**Where the line is longer than w already,** after a long text or after 14 spaces at a small width, a comma, a `Tab` without a number and the statement's end first start a new line and then do their own work. **A comma or the end straight behind a text belongs to the text,** and doesn't. At width 5:

| Statement | |
|---|---|
| `"abcdef", "x"` | `abcdef/x/` |
| `"abcdef"; Tab; "x"` | `abcdef/............../x/` |
| `Tab` alone | `..............//` |

(discriminating: at width 20 `"abc", "x"` breaks the line, though the next zone begins at 14 and `x` would fit; at 28 it doesn't.)

A file has zones and widths of its own: after `Width #1, 0` nothing of this applies.
