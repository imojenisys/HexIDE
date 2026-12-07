# Row 9513: ResumeNextIntoABlockTests.A_String_or_Boolean_For_counter_is_a_compile_error

- **Test:** `HexIDE.Runtime.Tests.ResumeNextIntoABlockTests.A_String_or_Boolean_For_counter_is_a_compile_error(type: "Boolean", preset: "True", limit: "Boom()")`
- **What differs:** RDCore ran it until our run's 120-second limit, since the loop never ends; HexIDE refuses it before running, as the test's vb6.exe measurement does.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ResumeNextIntoABlockTests.cs:586: // #984, oracle resume-next-into-a-block.md, "A String or Boolean counter, and a Variant one".
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
