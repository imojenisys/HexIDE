## The order in which the parts of an expression are evaluated (2026-12-25, `/make`, native and p-code, SP6)

**The question.** `F(1) - F(2)` calls two Functions. Which is called first? It matters when they change something: a stack's `Pop`, a reader's "next token", `Rnd`.

**The answer: from left to right, but not where a Single, Double or Date takes part.** There the call on the right comes first.

| `Pop` takes the top of a stack that holds 20, 5, 3 | VB6 | from left to right |
|---|---|---|
| **`Pop() - Pop()`, Pop As Double** | **5 - 3 = 2** | 3 - 5 = -2 |
| `Pop() / Pop()`, `Pop() ^ Pop()`, As Double | 1.67, 125 | 0.6, 243 |
| `Pop() - Pop()`, Pop As Long, Currency or Variant | -2 | -2 |

**The probe.** VB6 SP6 `/make`, each EXE run on the Win10 guest on 2026-12-25 (hexide-gen found it in a maze program, hexide-vb6 measured it). Functions of every type note their number when called. Below, `D1` is a call that returns a Double, `L1` a Long, `S1` a String.

**The rule. A call that comes up while a floating-point value is already waiting is made beforehand. Calls made beforehand run in the text's order, and then the rest, in the text's order too.**

| Expression | Order | Why |
|---|---|---|
| `D1 + D2` | 2 1 | `D2` would come up while `D1`'s value waits |
| `D1 + D2 + D3`, `D1 + (D2 + D3)` | 2 3 1 | the same goes for `D3`; only the first call has nothing before it |
| `D1 < D2 And D3 < D4` | 2 4 1 3 | after the first comparison nothing waits, so `D3` stays in its place |
| `D1 & D2 * D3` | 3 1 2 | text that waits doesn't count |
| `L1 * L2 + L3 * L4` | 1 2 3 4 | no floating point |
| `L1 + D2`, `D1 + L2` | 2 1 | `L1` waits as a Double |
| `F(D1, D2) + D3` | 1 3 2 | see the arguments below |

- (discriminating: `D1 < D2 And D3 < D4` is 2 4 1 3; rules out "from right to left", and "the more complex side first")
- **How far it was tested:** the rule was written down first and then tried on random expressions with two to seven calls. It was right for 1,499 of 1,500, where "from left to right" is right for 344. The one left is `(((F1 & L2) & (I3 = F4)) / ((S5 And 3) ^ (I6 \ xS)))`, 4 6 1 2 3 5. (no rule fits)

**Which operations are done in floating point.** The type of each side decides:

| Operator | In floating point |
|---|---|
| `/` and `^` | always, but for a Variant |
| `+ - *` and comparisons | when a side is a Single, Double or Date; when one is a String and the other a number |
| `-` and `*` of two Strings | yes. `+` and comparisons of two Strings aren't |
| a String compared with a Boolean | no |
| `& \ Mod And Or Xor Eqv Imp Like` | never, whatever the sides are |
| **any operator with a Variant** | **never** |
| Currency: `+` and `-` | only with a Date |
| Currency: `*` | Double, Single, Date and String, either way round; and `Byte * Currency` and `Integer * Currency`, but not `Currency * Byte`, `Currency * Integer` or Long |
| Currency: comparisons | when it's on the right of a Byte, Integer, Long, Single, Double or Date; on the left only with a Date |

**In native code a Currency counts as floating point too,** so `C1 + C2` is 2 1 there. That's the main difference between the two builds. The table is p-code's.

**What counts as a call.** Your own Functions, a class's Property Get and Function, an `As Object` call, `Rnd`, and most built-in functions. A call made beforehand takes its arguments along, as an expression of its own:

| `D1 + f(D2 + D3)` | Order |
|---|---|
| your own Function, `Sqr`, `Sin`, `Cos`, `Tan`, `Atn`, `Exp`, `Log`, `Val`, `Asc`, `Space$` | 3 2 1 |
| `Abs`, `Int`, `Fix`, `Sgn`, `CDbl`, `CLng`, `CStr`, parentheses, `-`, `Not` and an array's index are no calls | 2 3 1 |
| `RGB(, 0, 0)`, `DateSerial(, 1, 1)`, `Round`, `Format$`, a class's Function | 2 3 1 |

**Arguments** are evaluated from left to right when each is a single call: a Sub's or Function's, ByVal and ByRef, of six types, a ParamArray's, and those of `RGB`, `Array`, `IIf`, `DateSerial`, `InStr` and `Replace`. Named ones follow the text, `y:=D1, x:=D2`. Inside a sum, `L1 + F(L2, L3)` is 2 1 3: all arguments but the last are made beforehand, even with no floating point about.
Tried on 1,500 random expressions with functions of two arguments, this was right for 1,480; in the 20 left, a sum in the last argument went from left to right.

**Assignments and statements,** the same for calls of six types:

| | Order |
|---|---|
| `a(F1) = F2`, `a` an array of Variants or Strings | **2 1:** the value first |
| `a(F1, F2) = F3`, `a` an array of Longs | **3 1 2** |
| `a(F1, F2) = F3`, `a` an array of Doubles | **2 1 3** |
| `a(F1) = F2`, an array in a Variant; an array in a Type; `t(F1).x = F2`; `obj.P(F1) = F2`, early and late bound | 1 2 |
| `Mid$(s, F1, F2) = F3`; `ReDim z(F1 To F2, F3)`; `For`; `Select Case`; `Print #`; `Write #` | 1 2 3 |
| `r = a(F1, F2) + a(F3, F4)`, Doubles | 4 3 1 2 |

**A variable that the call itself changes.** `x` is 3, and `F()` sets it to 7 and returns 1:

| `x + F()`, p-code | |
|---|---|
| Byte, Integer, Long, Currency | 4: the old value |
| **Single, Double, Variant** | **8: the new one** |
| `x + x + F()` | Long 7, Double 15, Variant 7 |
| `x / F()`, any type | 7: the new one |
| `x & F()` | the old one, but the new one for a Variant |

In native code Byte, Integer, Long and Currency take the new value as well. With `x` a String and `F()` a String, `x & F()` gave "11": the old text's memory had gone to the result. That's a fault of VB6 and nothing to follow.

**`Rnd`,** after `Rnd -1: Randomize 7`, which gives 0.019, 0.949, 0.138:

| | VB6 |
|---|---|
| `Int(Rnd * 100) - Int(Rnd * 100)` | 94 - 1 = **93** |
| `Int(Rnd * 100) * 1000 + Int(Rnd * 100)` | **94001** |
| `CInt(Rnd * 100) * 10 + CInt(Rnd * 100)` | 2, then 95: 115 |
| `Int(Rnd * 100) & " " & Int(Rnd * 100)` | "1 94" |
| `RGB(Rnd * 255, Rnd * 255, Rnd * 255)`, `F(Rnd, Rnd)`, `Array(Rnd, Rnd)` | in the text's order |

### A total behind the call that changes it (2026-12-31, #8271, `/make`, native and p-code, SP6)

**The question.** `r = s.Issue(35) & " " & Format$(s.CostOfSales, "Currency")` sells 35 pieces and shows the total. Is this sale in it? One of fifty everyday programs printed £405.25 in VB6 and £512.00 in HexIDE.

**The answer: no. VB6 reads `CostOfSales` before `Issue` runs,** because it's an argument with another one after it. `Format$(s.CostOfSales)` without a format is read after it.

**The probe:** 1,172 rows. `s.Take(5)` adds 5 to a total of 100, and a later part of the same text shows the total, as a Property Get, a method, a Function, a public field or a variable. Each part noted when it ran.

| `s.Take(5) & " " & …`, the total being a Property Get, a method or a Function | Shows |
|---|---|
| `Format$(x, "0.00")`, `Format(x, "0.00")`, `Left$(x, 3)`, `Right$(x, 2)`, `Mid$(x, 1)`, `Round(x, 2)`, `FormatNumber(x, 2)`, `FormatPercent(x, 0)`, `IIf(True, x, 0)`, `Replace(x, "0", "o")`, `String$(x, "*")`, `DateAdd("d", x, #1/1/2000#)` | **100, the old total** |
| a Function or a method of your own with two arguments, `ByVal` or `ByRef` | **100** |
| the same with the total inside an expression: `Format$(x * 2, "0.00")`, `Right$("    " & x, 5)`, `Right$(Space$(6) & Format$(x, "0.00"), 6)` | **the old total** |
| `x`, `(x)`, `x + 1`, `Format$(x)`, `Round(x)`, `FormatNumber(x)`, `FormatCurrency(x)`, `CStr(x)`, `Str$(x)`, `Trim$(x)`, `Val(x)`, `Abs(x)`, `Int(x)`, `Hex$(x)` | 105, the new one |
| `DateSerial(2000, 1, x)`, `Choose(1, x, 0)`, `InStr(x, "0")` | 105 |
| a Function with one argument, or with a second that's left out | 105 |

- **A public field behaves like the Property Get, a variable of a module doesn't:** `Format$(mTotal, "0.00")` shows 105.
- (discriminating: `Format$(x, "0.00")` 100 and `Format$(x)` 105 in the same place; rules out "built-in functions first" and "from left to right")
- **`InStr(x, "0")` doesn't fit:** the total stands before another argument there, and is read after `Take`. (no rule fits)
- **With several such parts all totals come first:** `s.Take(5) & " " & Format$(x, "0.00") & " " & s.Take(7) & " " & Format$(x, "0.00")` shows 100.00 twice.

**The same text can show the old total in a caption and the new one in a message.** What counts is whether the text is itself an argument with another one after it. 15 ways of showing the total, each in 33 places:

| The text stands | Shows |
|---|---|
| in `r = …`, `r = r & …`, `x.Caption = …`, `a(1) = …`, `If … = "x"`, `Select Case`, `With s`, a Function's result, code in the class itself, `UCase$(…)`, `Len(…)` | **the old total** |
| in `Msg text, 64, "Title"`, `Msg text`, `If Ask(text, 4) = 0`: a Sub and a Function with `MsgBox`'s arguments, the later ones optional | the new one, also where they're left out |
| in `c.Add text`, `c.Add text, "k"`, `Left$(text, 20)`, `IIf(True, text, 0)`, `Print #1, text` | the new one |

- `+` in place of `&` is the same where every part is a text.
- (discriminating: `UCase$(text)` old and `Left$(text, 20)` new; rules out "inside a call" as the reason)
- **Not measured:** `MsgBox` itself, only procedures with its arguments.

**Two places have rules of their own:**

| | |
|---|---|
| `Array(s.Take(5), F(x))`, alone or in `Join`, a `ParamArray`, and `Choose(2, s.Take(5), F(x))` | **with one argument too:** `Format$(x)` shows 100, and in `Array` `Round(x)`, `FormatNumber(x)` and a method `s.Fm1(x)`. `CStr(x)` and a Function of the module don't |
| `Sub TwoR(a, b)` with `TwoR s.Take(5), Format$(x, "0.00")` | 105: a statement's own arguments go in order |

**Late-bound,** `o.Take(5) & " " & …`: the same, but `o.Fmt(o.Cost, 2)` shows 105.

**Native code** gives another value in 7 of the 1,172 rows, all of them with one argument: `Take(5) & " " & Format$(Tot())`, both Functions of the module, shows 100, and so do `FormatNumber`, `FormatCurrency` and a method with one argument there, and late-bound `Format$(o.Cost)`, `CStr(o.Cost)` and a Function with one argument.

## The order once more: 54 statements, and `IIf` behind a text (2026-12-31, #8861, `/make`, native and p-code, SP6)

**The question.** Do ordinary statements with calls of eight types follow the rule above, `IIf` among them? And what does `Ms & Ch()` give when `Ch` changes `Ms`?

**All 54 follow it in p-code,** also these two, which look odd without it:

| Statement | Order | |
|---|---|---|
| `S1() & S2() & IIf(True, V1(), V2())` | V1 S1 S2 V2 | all arguments but the last are made beforehand |
| `"" & S1() & S2() & IIf(L1(), V1(), "")` | L1 V1 S1 S2 | the last one is a constant, so both calls are |

Native code had another order in 5 of them, `L1() + L2()` and `L1() * L2()` among them.

**A String that a call in the same statement changes,** with `Ms` "a" and a `Ch()` that sets it to "b" and gives "|": `"x" & Ms & Ch()` has the old text, `"x" & Ms & IIf(True, Ch(), "")` the new one, as `Ch` is called beforehand there. `Ms & Ch()` is "||", the fault described above.

**In HexIDE** (2026-12-31, the tree for the release of 11 January) these calls all run from left to right. That's #8861.
