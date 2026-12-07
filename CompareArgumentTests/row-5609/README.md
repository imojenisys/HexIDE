# Row 5609: CompareArgumentTests.Compare_is_checked_at_the_measured_point

- **Test:** `HexIDE.Runtime.Tests.CompareArgumentTests.Compare_is_checked_at_the_measured_point(expression: "StrComp(\"\", \"a\", 3000)", expected: "-1", error: 0)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: CompareArgumentTests.cs: // #881 and #4151: vb6.exe SP6, native and p-code agreeing (issue measurements).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
