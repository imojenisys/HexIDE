# Row 5110: SelectCaseMatchingTests.A_round_two_review_row_reads_as_VB6_reads_it

- **Test:** `HexIDE.Runtime.Tests.SelectCaseMatchingTests.A_round_two_review_row_reads_as_VB6_reads_it(declarations: "Dim a(1) As Integer, va", setup: "a(0) = 5\n    va = a", selector: "va(0)", test: "Is < 5.4", expected: "case | 0")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
