# Row 5810: ObjPtrTests.Result_is_a_Long

- **Test:** `HexIDE.Runtime.Tests.ObjPtrTests.Result_is_a_Long(operand: "c")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ObjPtrTests.cs: // Relations measured with vb6.exe SP6, native and p-code: #2622, with measuring PRs #2624 and #2628.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
