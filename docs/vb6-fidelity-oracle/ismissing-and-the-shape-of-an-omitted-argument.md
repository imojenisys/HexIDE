## `IsMissing`, and the shape of an omitted argument (2026-09-01)

`IsMissing` only means anything inside a procedure that has an `Optional` parameter, so this needed a probe
with its own procedures rather than the expression harness. No modal is involved, so it still ran headless
through `/make`.

| call | `IsMissing` | value |
|---|---|---|
| `Probe(1)` where `Optional v` | **True** | |
| `Probe(1, 2)` where `Optional v` | False | 2 |
| `Probe(1)` where `Optional v = 5` | **False** | 5 |
| `Probe(1)` where `Optional n As Integer` | **False** | 0 |
| `Probe(1, , 3)` where `Optional b, Optional c` | b **True**, c False | |
| `Probe(1)` where `a` is required | False | |

**An omitted argument is a Variant of subtype `vbError`** — `TypeName` = **`"Error"`**, `VarType` = **10**,
`IsEmpty` = False, `IsNull` = False, `IsError` = **True**. It is emphatically *not* `Empty`, and treating
it as Empty is what makes `IsMissing` impossible to express — the two are separate subtypes and VB6 tests
them separately.

**Two guesses the measurements overturned**, both of which would have shipped wrong:

- An `Optional n As Integer` is never missing. There is nowhere in an `Integer` to put a
  `vbError` Variant, so an omitted `Optional n As Integer` simply gets `0`.
- An `Optional` with a **default** is never missing either — the default supplies it, so `IsMissing` is
  False and the value is the default.

So `IsMissing` is True for an `Optional` Variant, untyped or explicitly `As Variant`, without a default,
left out by the caller (or left blank in the middle of the list — the blank-argument row ties this to #135,
where a blank argument keeps its position).

**Correction from [#866](https://github.com/hexide-io/HexIDE/issues/866):** the original account generalised
from `As Integer` to every declared type. The issue records these probes on vb6.exe, native and in the IDE;
`F` returns `IsMissing(o) & "|" & TypeName(o) & "|" & VarType(o)`:

| Declaration | Call | Result |
|---|---|---|
| `Optional o As Variant` | `F()` | `True\|Error\|10` |
| `Optional o As Variant` | `F(Empty)` | `False\|Empty\|0` |
| `Optional o` | `F()` | `True\|Error\|10` |
| `Optional o As Variant = 5` | `F()` | `False\|Integer\|2` |
| `Optional o As Integer` | `F()` | `False\|Integer\|2` |

An explicit Variant can hold Missing; its `As Variant` clause does not supply Empty. A default still supplies
its value instead.

**Measured but not implemented:** using a missing value in a string concatenation raises **Error 13, Type
mismatch**. Recorded so the next person does not have to re-derive it; HexIDE currently lets such a value
flow rather than raising.

## An omitted argument declared as an object type (2026-12-23, #8198, `/make`, native and p-code, SP6)

**The question.** The table above has an omitted `As Variant` and an omitted scalar. What is an omitted `Optional p As Object`, or `As` a class?

**The probe.** One `Sub` for each type and use, called with nothing, under `On Error Resume Next`. 103 rows, and native code and p-code agreed on all
of them.

**`Object`, `Collection`, a class of the project's, `Form`, `Control`, `TextBox` and `StdFont` all gave this:**

| Use | VB6 |
|---|---|
| `p Is Nothing` | True |
| `IsMissing(p)` | **False** |
| `TypeName(p)`, `VarType(p)` | "Nothing", 9 |
| `IsObject(p)`, `IsEmpty(p)` | True, False |
| `Set q = p`, into `q As Object`, and `Set v = p`, into a Variant | no error, and each is Nothing |
| `v = p` | **91** |
| `r = p.Name` | **91** (a Collection has no `Name`, so it wasn't asked) |
| `Take(p)`, with `ByVal a As Object` | `a` is Nothing |
| `TakeV(p)`, with `a As Variant` | `a` is Nothing, and `IsMissing(a)` is False |

**An omitted `As Variant` in the same uses:**

| Use | VB6 |
|---|---|
| `p Is Nothing` | **424** |
| `IsMissing(p)`, `TypeName(p)`, `VarType(p)` | True, "Error", 10 |
| `Set q = p`, into `q As Object` | 424 |
| `Set v = p`, into a Variant | **13** |
| `v = p` | no error, and `v` is the same Error value |
| `r = p.Name` | 424 |
| `Take(p)`, with `ByVal a As Object` | 424 |
| `TakeV(p)`, with `a As Variant` | `IsMissing(a)` is True |

**What the rows show:** only a Variant can be missing. An object parameter that's left out is an ordinary object variable holding Nothing, as
a scalar one is its type's zero. `(discriminating: `IsMissing(p)`; rules out every omitted argument being missing)`

**When does what it's set to go?** `If p Is Nothing Then Set p = New Thing` is the usual next line. Eleven parameters were tried: `As Object`,
`As` the class, `As Variant` and with no type, ByRef and ByVal, one with a default of 5, and three given `Nothing`. The class logs its
`Class_Terminate`. All eleven logged the same:

| Step | When the object goes |
|---|---|
| `Set p = New Noisy`, then the end of the Sub | as the Sub returns, before the caller's next statement |
| a second `Set p = New Noisy` | the first one goes at that statement |
| `Set keep = p`, then the end of the Sub | not until `Set keep = Nothing` |
| `Err.Raise 5` after the Set, trapped by the caller | as the Sub is left, before the caller's next statement |
| `Set F = p` in a Function | not until the caller lets the result go |

**It holds to its declared type.** `Baz` is another class of the project's. ByRef and ByVal, left out and given `Nothing`, all gave the same:

| Parameter | `Set p = New Baz` | `For Each p In c`, over a 5 | Over a `Bar` |
|---|---|---|---|
| `As Bar`, a class of the project's | 13, and `p` stays Nothing | 424 in the first pass, then Nothing | runs, then Nothing |
| `As Collection` | 13, and `p` stays Nothing | 424 in the first pass, then Nothing | 13 in the first pass, then Nothing |
| `As Form`, `As TextBox` | 13, and `p` stays Nothing | – | – |
| `As Control`, `As StdFont` | not run with a `Baz`: a Collection is 13, and `p` stays Nothing | – | – |
| `As Object` | fine | 424 in the first pass, then Nothing | runs, then Nothing |
| `As Variant` | fine | runs, then Empty | runs, then Empty |

The loops ran with the argument left out, ByRef, under `On Error Resume Next`.

**A library's Enum, or its name for a number, isn't an object type.** An omitted `Optional p As VbCompareMethod`, `VbMsgBoxResult`,
`VBRUN.AlignConstants`, `OLE_COLOR` or `stdole.OLE_HANDLE` is the Long 0, and `IsMissing` of it is False.

**The project's own name comes first, unless the library is named.** The probe's project is `Proj4`. It has a class called
`VbMsgBoxResult`, a form called `VbCompareMethod`, an Enum called `Colours`, and a reference to the Scripting library. Each was left out:

| `Optional p As` | `TypeName(p)`, `IsMissing(p)`, `IsObject(p)` |
|---|---|
| `VbMsgBoxResult`, `Proj4.VbMsgBoxResult` | Nothing, False, True |
| `VbCompareMethod`, `Proj4.VbCompareMethod` | Nothing, False, True |
| `VBA.VbMsgBoxResult`, `VBA.VbCompareMethod` | Long, False, False |
| `Colours`, `Proj4.Colours` | Long, False, False |

**Handed on to `Sub Resize(a)`, which runs `ReDim a(3)`:** with `Optional p As Object`, left out or given `Nothing`, that's 13, and `p`
is still Nothing afterwards. With `Optional p As Variant` it works both ways, and `p` is a `Variant()`.
