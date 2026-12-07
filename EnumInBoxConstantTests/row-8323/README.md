# Row 8323: EnumInBoxConstantTests.Existing_constant_expression_refusals

- **Test:** `HexIDE.Runtime.Tests.EnumInBoxConstantTests.Existing_constant_expression_refusals(before: "", after: "", other: "Public vbRed As Long\n", expression: "vbRed + 0")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: EnumInBoxConstantTests.cs: // Measured with vb6.exe SP6 /make, native and p-code, 2026-11-18: #4594's body and supervisor comment.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
