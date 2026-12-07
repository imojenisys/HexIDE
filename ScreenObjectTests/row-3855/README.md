# Row 3855: ScreenObjectTests.A_write_through_an_Object_to_a_member_a_program_cannot_write_is_refused_by_name

- **Test:** `HexIDE.Runtime.Tests.ScreenObjectTests.A_write_through_an_Object_to_a_member_a_program_cannot_write_is_refused_by_name(statement: "s.Height = 100", expected: "382 'Height' property cannot be set at run time")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
