# Row 8278: EnumInBoxConstantTests.Enum_library_compile_errors

- **Test:** `HexIDE.Runtime.Tests.EnumInBoxConstantTests.Enum_library_compile_errors(expression: "VBRUN.VbCompareMethod.vbBinaryCompare", expected: "Method or data member not found")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: EnumInBoxConstantTests.cs:74: // SP6 native/p-code measurements: https://github.com/hexide-io/HexIDE/issues/4745
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
