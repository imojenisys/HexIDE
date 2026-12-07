# Row 6322: TypeCharacterReadTests.A_character_its_type_does_not_match_is_a_compile_error

- **Test:** `HexIDE.Runtime.Tests.TypeCharacterReadTests.A_character_its_type_does_not_match_is_a_compile_error(code: "Const K = 5\nDebug.Print K$\n")`
- **What differs:** HexIDE refuses it before running, as vb6.exe does; RDCore ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: TypeCharacterReadTests.cs: /// A name nothing declares is declared by the read, with the character's type. Every expectation was measured on vb6.exe,
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
