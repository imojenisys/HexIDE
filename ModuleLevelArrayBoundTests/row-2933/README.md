# Row 2933: ModuleLevelArrayBoundTests.A_bound_of_constants_sizes_the_array

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.A_bound_of_constants_sizes_the_array(declarations: "Dim d(Abs(Int(-2.5)) + Len(\"ab\")) As Long", upper: 5)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
