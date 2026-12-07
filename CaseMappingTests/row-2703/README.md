# Row 2703: CaseMappingTests.UCase_and_LCase_map_a_character_only_where_its_case_comes_back

- **Test:** `HexIDE.Runtime.Tests.CaseMappingTests.UCase_and_LCase_map_a_character_only_where_its_case_comes_back`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
