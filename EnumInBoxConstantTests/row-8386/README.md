# Row 8386: EnumInBoxConstantTests.Project_qualifier_hides_library

- **Test:** `HexIDE.Runtime.Tests.EnumInBoxConstantTests.Project_qualifier_hides_library(expression: "VBRUN.vbRed", module: "Module2", source: "Public Enum VBRUN\nOther = 3\nEnd Enum\n", error: "Name conflicts with existing module, project, or o"···)`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** refused to build it on 30 November, as native code and as p-code; `vb6.exe.txt` has its message.
- **How RDCore ran it:** this folder through the debug adapter, `launch` with module `Module1` and entry point `HexDumpMain`.
- **Files:** `Module1.bas`, `Module2.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
