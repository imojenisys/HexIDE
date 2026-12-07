# Row 268: VbaQualifiedLenTests.Qualified_length_of_a_module_type_is_a_compile_error

- **Test:** `HexIDE.Runtime.Tests.VbaQualifiedLenTests.Qualified_length_of_a_module_type_is_a_compile_error(expression: "VBA.Strings.Len(u1)")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: VbaQualifiedLenTests.cs: // Measured with vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/4933.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
