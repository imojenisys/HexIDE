# Row 1573: DeclarationTypeCharacterTests.A_character_VB6_refuses_on_a_declaration_is_its_compile_error

- **Test:** `HexIDE.Runtime.Tests.DeclarationTypeCharacterTests.A_character_VB6_refuses_on_a_declaration_is_its_compile_error(code: "Sub Main()\n    Dim x% As Integer\nEnd Sub\nMain\n", message: "*Expected: end of statement*")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: DeclarationTypeCharacterTests.cs: /// vb6.exe, native and p-code, in docs/vb6-fidelity-oracle/a-declaration-written-with-a-type-character.md.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
