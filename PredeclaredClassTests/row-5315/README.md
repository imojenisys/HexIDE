# Row 5315: PredeclaredClassTests.Raising_Initialize_unpublishes_without_Terminate_and_can_retry

- **Test:** `HexIDE.Runtime.Tests.PredeclaredClassTests.Raising_Initialize_unpublishes_without_Terminate_and_can_retry(recover: False)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Class1.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
