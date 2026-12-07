# Row 1184: LetIntoObjectTests.Measured_Let_into_a_class_default

- **Test:** `HexIDE.Runtime.Tests.LetIntoObjectTests.Measured_Let_into_a_class_default(code: "Private Function GetO() As Object\nSet GetO = New "···, expected: "Let 27\nDc")`
- **What differs:** RDCore stopped with an error or refused it; HexIDE's interpreter ran it.
- **vb6.exe:** ran on 30 November, as native code and as p-code, and both printed `vb6.exe.txt`.
- **Run with RDCore:** this folder as a project, `launch` with module `Module1` and entry point `HexDumpMain` (or `rdc run` with that entry point).
- **Files:** `Module1.bas`, `Dc.cls`, `Dg.cls`, `Df.cls`, `Dfn.cls`, `Dl.cls`, `Dt.cls`, `Holder.cls`; `hexide-v0.8.0.txt` is what HexIDE's interpreter printed; `rdcore-v0.2.9-compiled.txt` and `rdcore-v0.2.9-interpreter.txt` are RDCore v0.2.9's two engines.
