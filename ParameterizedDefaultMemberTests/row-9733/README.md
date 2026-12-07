# Row 9733: ParameterizedDefaultMemberTests.Object_returning_default_assignments

- **Test:** `HexIDE.Runtime.Tests.ParameterizedDefaultMemberTests.Object_returning_default_assignments(kind: "LetOnly", binding: "LetOnly", statement: "c(1) = 5", expected: "Let 1 5|err 0")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ParameterizedDefaultMemberTests.cs: // vb6.exe SP6, native and p-code: #4606's supervisor comment (2026-11-18), and
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `LetOnly.cls`, `Thing.cls`, `ThingG.cls`, `ThingN.cls`, `ThingA.cls`, `ThingF.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
