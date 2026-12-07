# Row 6147: ErrorFidelityTests.RaiseNumber_MeasuredPositiveCases

- **Test:** `HexIDE.Runtime.Tests.ErrorFidelityTests.RaiseNumber_MeasuredPositiveCases(input: "&H7FFFFFFF", expected: 5)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ErrorFidelityTests.cs: /// exceptions (OverflowException, ArgumentOutOfRangeException, ArgumentException) where VB6 raises a TRAPPABLE error
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
