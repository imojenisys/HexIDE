# Row 5401: PredeclaredClassTests.Raising_Initialize_unpublishes_without_Terminate_and_can_retry

- **Test:** `HexIDE.Runtime.Tests.PredeclaredClassTests.Raising_Initialize_unpublishes_without_Terminate_and_can_retry(recover: True)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: PredeclaredClassTests.cs: // Measured in #2555 on VB6 SP6, native and p-code agreeing.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Class1.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
