# Row 993: LsetUdtTests.Pointer_field_on_either_side_raises_13

- **Test:** `HexIDE.Runtime.Tests.LsetUdtTests.Pointer_field_on_either_side_raises_13(field: "v As Variant", target: False)`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on this program. Another program of the same test method was probed, and vb6.exe refused to build it; this program is decided from that one.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
