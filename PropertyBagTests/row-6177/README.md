# Row 6177: PropertyBagTests.Font_Contents_and_read_back_match_measured_rows

- **Test:** `HexIDE.Runtime.Tests.PropertyBagTests.Font_Contents_and_read_back_match_measured_rows(setup: "", stream: "0101000000008038010000", name: "MS Sans Serif", size: 8.25, weight: 400, charset: 0, flags: 0)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
