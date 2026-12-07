# Row 2976: ModuleLevelArrayBoundTests.A_qualified_name_VB6_refuses_is_its_compile_error

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.A_qualified_name_VB6_refuses_is_its_compile_error(declarations: "Enum Sizes\n    eMin\n    eMax = 4\nEnd Enum\nCons"···, error: "Circular dependencies between modules")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** refused to build it on 30 November, as native code and as p-code; `vb6.exe.txt` has its message.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
