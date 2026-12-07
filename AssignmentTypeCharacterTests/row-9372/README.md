# Row 9372: AssignmentTypeCharacterTests.A_counter_character_VB6_refuses_is_its_compile_error

- **Test:** `HexIDE.Runtime.Tests.AssignmentTypeCharacterTests.A_counter_character_VB6_refuses_is_its_compile_error(declaration: "Dim v As Variant", loop: "For v = 1 To 2: Next v%", message: "*Type-declaration character does not match declare"···)`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: AssignmentTypeCharacterTests.cs: // Measured in the oracle's 2026-10-11 type-character assignment probes (#739).
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
