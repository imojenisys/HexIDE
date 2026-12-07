# Row 2564: ModuleLevelArrayBoundTests.A_module_Const_naming_its_own_module_is_VB6s_circular_dependency

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.A_module_Const_naming_its_own_module_is_VB6s_circular_dependency(code: "Const A = 2\nConst A2 = Module1.A + 1")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
