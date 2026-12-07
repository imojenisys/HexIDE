# Row 373: OverflowEdgeTests.Zero_over_zero_with_a_Decimal_operand_is_Division_by_zero

- **Test:** `HexIDE.Runtime.Tests.OverflowEdgeTests.Zero_over_zero_with_a_Decimal_operand_is_Division_by_zero(statement: "vd = CDec(0): z = 0: v = vd / z")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
