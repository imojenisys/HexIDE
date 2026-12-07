# Row 3742: RedimDeclarationTests.Measured_compile_errors_surface_during_execution

- **Test:** `HexIDE.Runtime.Tests.RedimDeclarationTests.Measured_compile_errors_surface_during_execution(options: "Option Explicit", body: "ReDim Preserve q(2)", message: "*Variable not defined*")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: RedimDeclarationTests.cs: // Measured in VB6 SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/1495.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
