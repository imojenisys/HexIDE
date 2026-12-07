# Row 8482: ByRefElementTests.An_array_one_of_whose_elements_is_passed_ByRef_is_locked_until_the_call_returns

- **Test:** `HexIDE.Runtime.Tests.ByRefElementTests.An_array_one_of_whose_elements_is_passed_ByRef_is_locked_until_the_call_returns`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
