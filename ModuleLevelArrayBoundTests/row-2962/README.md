# Row 2962: ModuleLevelArrayBoundTests.A_qualified_constant_has_VB6s_type

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.A_qualified_constant_has_VB6s_type(declaration: "Const C = Project1.Module2.Cols.colMax", typeName: "Long")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ModuleLevelArrayBoundTests.cs: /// measured with <c>vb6.exe /make</c>; the probes are in docs/vb6-fidelity-oracle/subscripts-bounds-and-a-method-called-from-class_initialize.md, "What a modul
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
