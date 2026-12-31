## In which order a statement runs the functions in it (2026-12-31, `/make`, native and p-code, SP6)

**The question.** `F() + G()` with two functions that change something: which runs first?

**The probe:** 62 statements with functions of each type, each adding its name to a text.

**From the left to the right in 42 of the 54 that have no variable,** for all functions that give a String, a Variant or whole numbers: `&`, `+`, `-`, `*`, `\`, `Mod`, comparisons, `And`, `Like`, arguments, and an argument before the function it's for.

**The others, in p-code:**

| Statement | Order |
|---|---|
| Long and Double, Currency and Double, Long and Date: `L() + D()`, `L() < D()`, `D() / L()`, `T() + L()` | **the right one first** |
| `L1() ^ L2()` | the right one first. With a Variant among them, from the left |
| **`S1() & S2() & IIf(c, V1(), V2())`** | `V1`, `S1`, `S2`, `V2`: the second argument of `IIf` before all that stands left of it |
| `"" & S1() & S2() & IIf(L1(), V1(), "")` | `L1`, `V1`, `S1`, `S2` |

**Native code gave another order in 5 of the 62,** among them `L1() + L2()` and `L1() * L2()`. So these orders come from how each compiler lays out its code, and they aren't a rule of the language.

**A variable that a function in the same statement changes:**

| `Ms = "a"`, and `Ch()` sets it to "b" and gives "\|" | |
|---|---|
| `Ms & Ch()` | **"\|\|"**: neither the old value nor the new one |
| `"x" & Ms & Ch()` | "xa\|", the old one |
| `"x" & Ms & "y" & IIf(True, Ch(), "")` | "xby\|", the new one |
| `Ch() & Ms` | "\|b", the new one |

The first row looks like VB6 reading a text after it was freed. It isn't a rule to copy.

**In HexIDE** they always run from the left to the right, and `Ms & Ch()` is "a\|". That's on purpose, and it's what VB6 does in most rows.
