# Row 8391: EnumInBoxConstantTests.Project_qualifier_hides_library

- **Test:** `HexIDE.Runtime.Tests.EnumInBoxConstantTests.Project_qualifier_hides_library(expression: "VbCompareMethod.vbDatabaseCompare", module: "VbCompareMethod", source: "", error: "Method or data member not found")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: EnumInBoxConstantTests.cs:179: // VB6 SP6 native/p-code measurements, 2026-11-18: #4762's supervisor comment (oracle PR #4818).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `VbCompareMethod.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
