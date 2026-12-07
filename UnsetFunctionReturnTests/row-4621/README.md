# Row 4621: UnsetFunctionReturnTests.Unset_alias_function_returns_scalar_zero

- **Test:** `HexIDE.Runtime.Tests.UnsetFunctionReturnTests.Unset_alias_function_returns_scalar_zero(type: "stdole.OLE_COLOR")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: UnsetFunctionReturnTests.cs: // VB6 SP6, native and p-code agreeing: https://github.com/hexide-io/HexIDE/issues/4622.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
