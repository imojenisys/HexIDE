# Row 2422: ModuleLevelArrayBoundTests.A_module_Const_that_is_not_a_constant_expression_is_VB6s_compile_error

- **Test:** `HexIDE.Runtime.Tests.ModuleLevelArrayBoundTests.A_module_Const_that_is_not_a_constant_expression_is_VB6s_compile_error(code: "Const A = B + 1\nConst B = 2\nDebug.Print A")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** refused to build it on 30 November, as native code and as p-code; `vb6.exe.txt` has its message.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
