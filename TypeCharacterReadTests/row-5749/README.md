# Row 5749: TypeCharacterReadTests.A_variable_passed_through_its_character_is_the_variable

- **Test:** `HexIDE.Runtime.Tests.TypeCharacterReadTests.A_variable_passed_through_its_character_is_the_variable`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: TypeCharacterReadTests.cs: /// A name nothing declares is declared by the read, with the character's type. Every expectation was measured on vb6.exe,
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
- A probe was tried, but it couldn't reproduce the test's setup (fonts, locale, project constants or the like), so the cited measurement stands.
