## The arguments of a call on an object that's Nothing (2026-12-31, `/make`, native and p-code, SP6)

**The question.** `o.P Fn()` with `o` holding Nothing is error 91. Does `Fn` run before that?

**Yes. The arguments come first, and 91 only when the call is made.** `o` is `As Cx`, a class of the project, whose members take a `Long`:

| Statement | Error | |
|---|---|---|
| `o.P Fn()`, `r = o.F(Fn())`, `o.FL = Fn()` | 91 | **`Fn` ran** |
| `c.Add Fn()`, `r = c.Item(Fn())`, `c As Collection` | 91 | `Fn` ran |
| `l.P Fn()`, `l As Object` | 91 | `Fn` ran |
| **`o.P "ts"`, `o.P (s)`, `o.R (s)`, `r = o.F("ts")`** | **13** | the text can't be a `Long` |
| `o.Q(1) = "ts"`, `o.Q("ts") = 1`, `o.FL = "ts"` | **13** | an index and a value as well |
| `o.P 5 \ z` with z 0; `o.P 70000 * 70000` | 11; 6 | |
| `o.P 1` | 91 | |
| `l.P "ts"`; `c.Remove "ts"` | 91 | nothing to convert to: late-bound, or a Variant parameter |

**In HexIDE** 91 comes first, and `Fn` doesn't run, except with `o.FL = Fn()`.
