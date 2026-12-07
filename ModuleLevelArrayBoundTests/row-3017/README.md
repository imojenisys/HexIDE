# Row 3017: ModuleLevelArrayBoundTests.Circular_dependencies_are_checked_per_module

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.Circular_dependencies_are_checked_per_module(primary: "Public Const A = 1\nPublic Const C = B + 1", other: "Public Const B = A + 1")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
