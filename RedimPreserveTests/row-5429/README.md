# Row 5429: RedimPreserveTests.Preserve_keeps_the_elements_in_range_and_changes_only_the_last_upper_bound

- **Test:** `HexIDE.Runtime.Tests.RedimPreserveTests.Preserve_keeps_the_elements_in_range_and_changes_only_the_last_upper_bound`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
