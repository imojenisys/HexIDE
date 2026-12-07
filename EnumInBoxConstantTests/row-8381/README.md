# Row 8381: EnumInBoxConstantTests.Measured_values

- **Test:** `HexIDE.Runtime.Tests.EnumInBoxConstantTests.Measured_values(expression: "VbCompareMethod.vbDatabaseCompare", expected: 2)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: EnumInBoxConstantTests.cs: // Measured with vb6.exe SP6 /make, native and p-code, 2026-11-18: #4594's body and supervisor comment.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
