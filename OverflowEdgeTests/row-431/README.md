# Row 431: OverflowEdgeTests.Zero_over_zero_with_a_Decimal_operand_is_Division_by_zero

- **Test:** `HexIDE.Runtime.Tests.OverflowEdgeTests.Zero_over_zero_with_a_Decimal_operand_is_Division_by_zero(statement: "vd = CDec(0): c = 0: v = vd / c")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: OverflowEdgeTests.cs: /// The overflow edges of #234, each cell as vb6.exe gave it under <c>On Error Resume Next</c>: the result's TypeName, its
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
