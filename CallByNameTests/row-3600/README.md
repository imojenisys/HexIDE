# Row 3600: CallByNameTests.Collection_MeasuredMembers

- **Test:** `HexIDE.Runtime.Tests.CallByNameTests.Collection_MeasuredMembers(setup: "Fill", statements: "v = CallByName(k, \"Item\", VbMethod)", expected: "err 450")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: CallByNameTests.cs:91: // Measured on vb6.exe SP6, native and p-code: hexide-io/HexIDE#4688 (oracle PR #4690).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `C1.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
