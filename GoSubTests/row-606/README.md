# Row 606: GoSubTests.MeasuredLeftoverFault

- **Test:** `HexIDE.Runtime.Tests.GoSubTests.MeasuredLeftoverFault(row: "Q4", body: "    Dim k As Long\r\n    On Error Resume Next\r\n "···, expected: ["after the raise 5", "after Resume Next 20", "caller 20"])`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: GoSubTests.cs: // Error descriptions 5/94: docs/vb6-fidelity-oracle/strcomp-strconv-environ-switch-and-error.md (Error catalogue).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
