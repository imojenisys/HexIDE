# Row 8208: LetIntoObject4675Tests.Variable_keeps_held_object

- **Test:** `HexIDE.Runtime.Tests.LetIntoObject4675Tests.Variable_keeps_held_object(row: "v9", type: "IFoo", held: "D1i", error: "438")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `D0.cls`, `D1.cls`, `N0.cls`, `IFoo.cls`, `D1i.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
