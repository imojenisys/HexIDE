# Row 9355: AssignmentTypeCharacterTests.A_counter_character_VB6_refuses_is_its_compile_error

- **Test:** `HexIDE.Runtime.Tests.AssignmentTypeCharacterTests.A_counter_character_VB6_refuses_is_its_compile_error(declaration: "Dim i As Integer", loop: "For i = 1 To 2: Next i&", message: "*Type-declaration character does not match declare"···)`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- vb6.exe's build renamed this program's `Sub Main`, since the probe harness has its own.
