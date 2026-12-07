# Row 9875: ParameterizedDefaultMemberTests.Already_measured_reads_remain_regression_guards

- **Test:** `HexIDE.Runtime.Tests.ParameterizedDefaultMemberTests.Already_measured_reads_remain_regression_guards(kind: "CV", binding: "Object", statement: "x = e.Value(1)", expected: "err 451")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `CV.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
