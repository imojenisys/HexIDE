# Row 5126: FontObjectTests.Fresh_StdFont_assignments_match_measured_rows

- **Test:** `HexIDE.Runtime.Tests.FontObjectTests.Fresh_StdFont_assignments_match_measured_rows(assignment: "Name = \"ms sans serif\"", expected: "0|MS Sans Serif|8.25|400|0|False|False|False|False")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: FontObjectTests.cs:284: // VB6 SP6 native/p-code, oracle PR #4943:
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
