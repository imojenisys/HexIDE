# Row 10075: SelectCaseMatchingTests.A_numeric_intrinsic_is_typed_or_a_Variant_as_VB6_returns_it

- **Test:** `HexIDE.Runtime.Tests.SelectCaseMatchingTests.A_numeric_intrinsic_is_typed_or_a_Variant_as_VB6_returns_it(expression: "Sgn(v5)", bound: "1.4", multiplier: "7000", expected: "Else err 0; *7000: err 0 Integer")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 18 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
