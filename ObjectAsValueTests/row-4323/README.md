# Row 4323: ObjectAsValueTests.A_class_with_no_default_member_raises_438_here_too

- **Test:** `HexIDE.Runtime.Tests.ObjectAsValueTests.A_class_with_no_default_member_raises_438_here_too(use: "Dim m(1 To 3, 5 To 9)\nc = UBound(m, o)")`
- **What differs:** Both ran, and printed different output.
- **vb6.exe:** not run on vb6.exe. HexIDE's test gives these lines as a vb6.exe measurement, cited as: ObjectAsValueTests.cs: /// A class instance used where a value is wanted (#174). Measured on vb6.exe, native and in the IDE, with
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Widget.cls`, `Plain.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
