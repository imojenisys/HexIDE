# Row 3878: ScreenObjectTests.A_write_through_an_Object_to_a_member_a_program_cannot_write_is_refused_by_name

- **Test:** `HexIDE.Runtime.Tests.ScreenObjectTests.A_write_through_an_Object_to_a_member_a_program_cannot_write_is_refused_by_name(statement: "Set s.ActiveForm = Nothing", expected: "382 'ActiveForm' property cannot be set at run tim"···)`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ScreenObjectTests.cs: /// The global <c>Screen</c> object (#2431). Every expectation was measured on vb6.exe, native and p-code agreeing, on a 1024 by
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
