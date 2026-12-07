# Row 6676: ProcedureConstOrderTests.A_declaration_cannot_read_a_later_local_Const

- **Test:** `HexIDE.Runtime.Tests.ProcedureConstOrderTests.A_declaration_cannot_read_a_later_local_Const(prefix: "Option Explicit\n", body: "Dim a(N) As Long\nConst N = 3", error: "Variable not defined")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 18 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
